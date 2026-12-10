using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PuzzleApple.V5
{
    // One helper per game session. Discovery, GATT requests and fades run outside the Unity player.
    internal sealed class PlaybulbConnection : MonoBehaviour
    {
        LightStateEffect commands;
        Process helper;

        internal void Connect(LightStateEffect source, bool? initialLight, float fadeSeconds)
        {
            commands = source;
            commands.CommandApplied += Send;
            string initial = initialLight.HasValue ? (initialLight.Value ? "on" : "off") : "none";
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = Path.Combine(Application.streamingAssetsPath, "Playbulb", "Playbulb.exe"),
                    Arguments = $"game {initial} {Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * 1000))}",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                helper = new Process { StartInfo = info };
                helper.OutputDataReceived += ReportStatus;
                helper.Start();
                helper.BeginOutputReadLine();
            }
            catch (Exception error)
            {
                Debug.LogWarning("PLAYBULB: " + error.Message);
                Disconnect();
            }
        }

        static void ReportStatus(object sender, DataReceivedEventArgs message)
        {
            if (!string.IsNullOrEmpty(message.Data)) Debug.Log("PLAYBULB: " + message.Data);
        }

        void Send(bool on)
        {
            try { helper.StandardInput.WriteLine(on ? "on" : "off"); }
            catch (Exception error)
            {
                Debug.LogWarning("PLAYBULB: " + error.Message);
                Disconnect();
            }
        }

        void OnDisable() => Disconnect();

        void Disconnect()
        {
            if (commands != null) commands.CommandApplied -= Send;
            commands = null;
            if (helper == null) return;
            helper.OutputDataReceived -= ReportStatus;
            try { helper.StandardInput.Close(); }
            catch (InvalidOperationException) { /* Process failed to start. */ }
            finally { helper.Dispose(); helper = null; }
        }
    }
}
