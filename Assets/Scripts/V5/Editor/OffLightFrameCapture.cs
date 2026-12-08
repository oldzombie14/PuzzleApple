using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace PuzzleApple.V5.Editor
{
    // Watch both game updates and the world camera. The timer can leave evidence even if the editor stalls.
    [InitializeOnLoad]
    internal static class OffLightFrameCapture
    {
        const int ThresholdMs = 250;
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static WorldEntry world;
        static Camera camera;
        static Capture capture;
        static int lastShot = -1;
        static long nextLookup;

        static OffLightFrameCapture()
        {
            EditorApplication.update += Update;
            EditorApplication.pauseStateChanged += state => {
                if (state != PauseState.Paused) return;
                Finish();
                lastShot = -1;
            };
            EditorApplication.playModeStateChanged += state => {
                if (state != PlayModeStateChange.ExitingPlayMode) return;
                Finish();
                world = null;
                nextLookup = 0;
            };
            AssemblyReloadEvents.beforeAssemblyReload += Finish;
            EditorApplication.quitting += Finish;
            RenderPipelineManager.endCameraRendering += OnCameraRendered;
        }

        static void OnCameraRendered(ScriptableRenderContext context, Camera rendered)
        {
            if (capture != null && rendered == camera) capture.Rendered();
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
            long now = Clock.ElapsedMilliseconds;
            if (!world) {
                Finish();
                if (now < nextLookup) return;
                nextLookup = now + 500;
                if (SceneManager.GetActiveScene().path != "Assets/Scenes/V5/ChapterI.unity") return;
                world = UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
                lastShot = -1;
            }
            if (!world || !world.sentenceRuntime || !world.sentenceRuntime.presentation) return;
            var shot = world.sentenceRuntime.presentation;
            bool playing = shot.Playing && shot.LastRule == "light.off";
            if (capture == null) {
                if (!playing || lastShot == shot.PlayCount) return;
                lastShot = shot.PlayCount;
                camera = world.player.view.GetComponent<Camera>();
                capture = new Capture(shot);
                now = Clock.ElapsedMilliseconds;
            }
            if (capture.Tick(now, world, shot, playing && lastShot == shot.PlayCount)) Finish();
        }

        static void Finish()
        {
            var completed = capture;
            capture = null;
            camera = null;
            completed?.Close();
        }

        sealed class Capture
        {
            readonly string path = Path.Combine(Application.dataPath, "..", "Logs",
                "SentenceExitFreeze-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            readonly bool ownsProfiler, previousEditor, previousCpu;
            readonly Timer timer;
            readonly object gate = new object();
            long lastUpdate, lastRender, endedAt;
            int frame = -1, recoveryFrames;
            readonly int firstProfileFrame;
            int latestProfileFrame, beforeGap;
            bool closed, detected;
            string snapshot;
            RectTransform bar;

            public Capture(SentencePresentation shot)
            {
                previousEditor = ProfilerDriver.profileEditor;
                previousCpu = ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU);
                ownsProfiler = !ProfilerDriver.enabled;
                if (ownsProfiler) {
                    ProfilerDriver.profileEditor = true;
                    ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, true);
                    ProfilerDriver.enabled = true;
                }
                snapshot = $"light.off shot={shot.PlayCount} gameFrame={Time.frameCount}, feedback started";
                firstProfileFrame = ProfilerDriver.lastFrameIndex + 1;
                latestProfileFrame = firstProfileFrame;
                lastUpdate = lastRender = Clock.ElapsedMilliseconds;
                timer = new Timer(_ => CheckGap(Clock.ElapsedMilliseconds), null, 80, 80);
            }

            public void Rendered()
            {
                long now = Clock.ElapsedMilliseconds;
                CheckGap(now);
                Interlocked.Exchange(ref lastRender, now);
            }

            void CheckGap(long now)
            {
                long gameGap = now - Interlocked.Read(ref lastUpdate);
                long renderGap = now - Interlocked.Read(ref lastRender);
                if (Math.Max(gameGap, renderGap) < ThresholdMs) return;
                lock (gate) {
                    if (closed || detected) return;
                    beforeGap = Volatile.Read(ref latestProfileFrame);
                    detected = true;
                    try {
                        File.WriteAllText(path + ".txt", $"{DateTime.Now:O}  Game frame gap {gameGap} ms, world camera gap {renderGap} ms\nLast observation: {Volatile.Read(ref snapshot)}\n");
                    } catch (IOException) { /* The main thread still attempts the native profiler capture. */ }
                }
            }

            public bool Tick(long now, WorldEntry entry, SentencePresentation shot, bool playing)
            {
                if (Time.frameCount != frame) {
                    CheckGap(now);
                    Interlocked.Exchange(ref lastUpdate, now);
                    frame = Time.frameCount;
                    Volatile.Write(ref latestProfileFrame, ProfilerDriver.lastFrameIndex);
                    if (!bar && shot.CanInterrupt) bar = shot.transform.Find("V5 sentence letterbox/Bottom") as RectTransform;
                    if (frame % 8 == 0)
                        Volatile.Write(ref snapshot, $"light.off gameFrame={frame} profilerFrame={ProfilerDriver.lastFrameIndex} playing={playing} applied={shot.CanInterrupt} bar={bar?.anchorMax.y:F4} lamp={entry.chamberLight.Brightness:F3} focused={Application.isFocused}");
                    if (Volatile.Read(ref detected) && ++recoveryFrames >= 5) return true;
                }
                if (playing) return false;
                if (endedAt == 0) endedAt = now;
                return now - endedAt >= 400;
            }

            void AppendProfile()
            {
                int first = Math.Max(ProfilerDriver.firstFrameIndex, Math.Max(firstProfileFrame, beforeGap - 4));
                int last = Math.Min(ProfilerDriver.lastFrameIndex, beforeGap + 10);
                var report = new StringBuilder();
                report.AppendLine($"Profiler frames {first}..{last}. Last completed frame before gap: {beforeGap}");
                int worst = -1;
                float peak = 0;
                for (int i = first; i <= last; i++) {
                    using var view = ProfilerDriver.GetRawFrameDataView(i, 0);
                    if (!view.valid) continue;
                    report.AppendLine($"Frame {i}: {view.frameTimeMs:F2} ms");
                    if (view.frameTimeMs > peak) { peak = view.frameTimeMs; worst = i; }
                }
                if (worst >= 0) {
                    report.AppendLine($"Samples from frame {worst}:");
                    for (int thread = 0; thread < 128; thread++) {
                        using var view = ProfilerDriver.GetRawFrameDataView(worst, thread);
                        if (!view.valid) break;
                        if (thread != 0 && !view.threadName.Contains("Render Thread") && !view.threadName.Contains("GfxDeviceWorker")) continue;
                        report.AppendLine(view.threadName);
                        int dispatch = view.GetMarkerId("PuzzleApple.MotionEffect.Commit");
                        int retire = view.GetMarkerId("PuzzleApple.SentenceRuntime.CompleteCommand");
                        int printed = 0;
                        for (int s = 1; s < view.sampleCount; s++) {
                            float ms = view.GetSampleTimeMs(s);
                            int marker = view.GetSampleMarkerId(s);
                            if (marker != dispatch && marker != retire && (ms < Math.Max(2, peak * .05f) || printed >= 40)) continue;
                            report.AppendLine($"  {view.GetSampleName(s)} {ms:F2} ms");
                            printed++;
                        }
                    }
                }
                File.AppendAllText(path + ".txt", report.ToString());
            }

            public void Close()
            {
                lock (gate) closed = true;
                timer.Dispose();
                try {
                    if (detected) {
                        AppendProfile();
                        Debug.Log($"Off light frame capture: {Path.GetFullPath(path)}.txt");
                    }
                } finally {
                    if (ownsProfiler) {
                        ProfilerDriver.enabled = false;
                        ProfilerDriver.profileEditor = previousEditor;
                        ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU, previousCpu);
                    }
                }
            }
        }
    }
}
