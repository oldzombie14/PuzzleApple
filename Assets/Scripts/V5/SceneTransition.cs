using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    // Owned by the Chapter I session. Routes supply their destination work and, where needed,
    // their own lead-in animation. Only the transition owns the curtain and input locks.
    public sealed class SceneTransition : MonoBehaviour
    {
        public bool Busy { get; private set; }
        Image curtain;
        Image indicator;
        float coveredSince;
        bool waiting;
        float previewWhite;
        internal void PreviewWhite(WorldEntry entry,float alpha)
        {
            if(Busy || Mathf.Approximately(previewWhite,alpha))return;
            previewWhite=alpha;
            var image=entry.blackBackground;
            image.color=new Color(1,1,1,alpha);
            image.gameObject.SetActive(alpha>0);
        }

        internal IEnumerator Run(WorldEntry entry, Color color, float coverSeconds, float revealSeconds,
            IEnumerator destination, IEnumerator chapterOne = null, Action<float> exposure = null, float holdSeconds = 0)
        {
            if (Busy) yield break;
            Busy = true;
            var player = entry.player;
            var panel = entry.board.Panel;
            entry.sentenceRuntime.presentation.Cancel();
            bool move = player.MovementLocked, look = player.CinematicLocked, input = panel.InputBlocked;
            player.MovementLocked = player.CinematicLocked = panel.InputBlocked = true;
            entry.board.CancelDrag();
            panel.SetOpen(false);
            curtain = entry.blackBackground;
            color.a = color==Color.white ? previewWhite : 0;
            previewWhite=0;
            curtain.color = color;
            curtain.transform.SetAsLastSibling();
            curtain.gameObject.SetActive(true);
            try
            {
                if (chapterOne != null) yield return chapterOne;
                yield return Fade(color, color.a, 1, coverSeconds*(1-color.a), exposure);
                // Present an opaque frame before touching the destination on the main thread.
                yield return null;
                if (holdSeconds > 0) yield return new WaitForSecondsRealtime(holdSeconds);
                coveredSince = Time.unscaledTime;
                waiting = true;
                yield return LoadDestination(destination);
                // Let the new camera, Start callbacks and physics settle behind the same colour.
                yield return null;
                waiting = false;
                if (indicator) indicator.gameObject.SetActive(false);
                yield return Fade(color, 1, 0, revealSeconds, exposure);
            }
            finally
            {
                waiting = Busy = false;
                if (indicator) indicator.gameObject.SetActive(false);
                if (curtain) curtain.gameObject.SetActive(false);
                if (player && panel)
                {
                    player.AdoptCurrentView();
                    player.MovementLocked = move;
                    player.CinematicLocked = look;
                    panel.InputBlocked = input;
                    player.SuppressInteractionThisFrame();
                    player.RestoreGameplayCursor();
                }
                if (entry && entry.playground) entry.playground.ResetCrossing();
            }
        }

        // Unity drives nested iterators separately. Keep their errors inside the
        // transition so a failed load also reaches the reveal and input restoration.
        IEnumerator LoadDestination(IEnumerator destination)
        {
            var stages = new Stack<IEnumerator>();
            stages.Push(destination);
            try
            {
                while (stages.Count > 0)
                {
                    var stage = stages.Peek();
                    bool advanced;
                    try { advanced = stage.MoveNext(); }
                    catch (Exception error)
                    {
                        Debug.LogException(error, this);
                        yield break;
                    }
                    if (!advanced)
                        (stages.Pop() as IDisposable)?.Dispose();
                    else if (stage.Current is IEnumerator nested)
                        stages.Push(nested);
                    else
                        yield return stage.Current;
                }
            }
            finally
            {
                while (stages.Count > 0) (stages.Pop() as IDisposable)?.Dispose();
            }
        }

        IEnumerator Fade(Color color, float from, float to, float seconds, Action<float> exposure)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                color.a = Mathf.SmoothStep(from, to, t / seconds);
                curtain.color = color;
                exposure?.Invoke(color.a);
                yield return null;
            }
            color.a = to;
            curtain.color = color;
            exposure?.Invoke(to);
        }

        void Update()
        {
            // Fast crossings stay plain. Longer loads get a small rotating diamond.
            if (!waiting || Time.unscaledTime - coveredSince < .35f) return;
            if (!indicator)
            {
                indicator = new GameObject("Scene loading", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                indicator.raycastTarget = false;
                var rect = indicator.rectTransform;
                rect.SetParent(curtain.transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
                rect.anchoredPosition = new Vector2(-36, 36);
                rect.sizeDelta = Vector2.one * 9;
            }
            if (!indicator.gameObject.activeSelf) indicator.gameObject.SetActive(true);
            var ink = curtain.color.r > .5f ? Color.black : Color.white;
            ink.a = .36f * Mathf.Clamp01((Time.unscaledTime - coveredSince - .35f) / .15f);
            indicator.color = ink;
            indicator.rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + 90 * (Time.unscaledTime - coveredSince));
        }
    }
}
