using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    // Shared presentation timeline. The director resolves the shot just before entry.
    public sealed class SentencePresentation : MonoBehaviour
    {
        [Serializable] public sealed class Timing
        {
            [Min(0)] public float enter=1.3f,hold=1.4f,exit=.65f;
            [Range(0,.2f)] public float letterbox=.09f;
        }
        public SentenceRuntime runtime;
        public SentencePresentationSettings settings;
        public bool enabledShots=true;
        public bool Playing {get;private set;}
        public bool CanInterrupt {get;private set;}
        public int PlayCount {get;private set;}
        public string LastRule {get;private set;}
        int revision;
        bool previousBlocked,previousLock;
        RectTransform top,bottom;
        Coroutine barsExit;
        Timing current;
        CanvasGroup caption;
        WorldEntry Entry=>runtime.entry;
        readonly Timing defaultTiming=new Timing();
        Timing ShotTiming => settings && settings.timing!=null ? settings.timing : defaultTiming;
        public bool HasShot(Cognition.CognitionState.Group group)=>enabledShots&&group!=null;
        void Update()
        {
            if(Playing&&CanInterrupt&&Keyboard.current!=null&&Keyboard.current.tabKey.wasPressedThisFrame)InterruptForEditing();
        }
        public bool InterruptForEditing()
        {
            if(!Playing||!CanInterrupt)return false;
            Cancel();Entry.board.Panel.SetOpen(true);return true;
        }
        public void Cancel()
        {
            revision++;
            SentenceCaption.Clear(ref caption);
            if(!Playing)return;
            Playing=false;CanInterrupt=false;RetractBars();
            if(!runtime||!Entry||!Entry.player||!Entry.board)return;
            Entry.player.AdoptCurrentView();Entry.player.CinematicLocked=previousLock;
            Entry.board.Panel.InputBlocked=previousBlocked;
            Entry.player.RestoreGameplayCursor();
            Entry.player.SuppressInteractionThisFrame();
        }
        public IEnumerator Play(string rule,Action apply,Cognition.CognitionState.Group sentence=null,Cognition.CognitionState.Group affected=null)
        {
            current=ShotTiming;
            int token=++revision;
            Playing=true;CanInterrupt=false;PlayCount++;LastRule=rule;
            previousBlocked=Entry.board.Panel.InputBlocked;previousLock=Entry.player.CinematicLocked;
            Entry.board.CancelDrag();Entry.board.Panel.InputBlocked=true;Entry.player.CinematicLocked=true;
            float lead=Entry.feedback?Entry.feedback.duration+.2f:1;
            for(float t=0;t<lead&&token==revision;t+=ObservationTime.DeltaTime)
                yield return null;
            if(token!=revision)yield break;
            var group=affected??sentence;
            if(group!=null && runtime.Response(group,starting:true)!=SentenceResponse.Local){
                Cancel();apply();yield break;
            }
            Entry.board.Panel.SetOpen(false);Cursor.lockState=CursorLockMode.None;Cursor.visible=false;
            caption=SentenceCaption.Show(transform,sentence);
            var view=Entry.player.view;
            Vector3 start = view.eulerAngles;
            var shot = ResolveShot(group);
            Vector3 goal = shot.Angles(view);
            bool turns = goal != start;
            for(float t=0;t<current.enter&&token==revision;t+=ObservationTime.DeltaTime)
            {
                float u=Mathf.SmoothStep(0,1,t/Mathf.Max(.001f,current.enter));
                if (turns) view.rotation = Quaternion.Euler(Mathf.LerpAngle(start.x,goal.x,u),
                    Mathf.LerpAngle(start.y,goal.y,u),start.z);
                Bars(u);yield return null;
            }
            if(token!=revision)yield break;
            if (turns) view.rotation = Quaternion.Euler(goal);
            Bars(1);
            apply();
            if(token!=revision)yield break;
            CanInterrupt=true;
            for(float t=0;t<current.hold&&token==revision;t+=ObservationTime.DeltaTime)
            {
                FadeCaption(t);
                yield return null;
            }
            if(token!=revision)yield break;
            RetractBars();
            for(float t=0;t<current.exit&&token==revision;t+=ObservationTime.DeltaTime)
            {
                FadeCaption(current.hold+t);
                yield return null;
            }
            if(token==revision)Cancel();
        }
        void FadeCaption(float elapsed)
        {
            if(caption)caption.alpha=1-Mathf.SmoothStep(0,1,elapsed/Mathf.Max(.001f,current.hold+current.exit));
        }
        public SentenceCameraShot ResolveShot(Cognition.CognitionState.Group group)
        {
            if (group == null) return default;
            var targets = runtime.PresentationTargets(group, Entry.journey.PlayerSpace, runtime.EffectScope(group));
            return SentenceCameraDirector.Resolve(settings, group.Rule, targets);
        }

        public Vector3? FocusTarget(Cognition.CognitionState.Group group) => ResolveShot(group).point;

        void Bars(float amount)=>SetBarsHeight(current==null?0:current.letterbox*amount);
        internal void RetractBars()
        {
            if(!bottom || bottom.anchorMax.y<=0 || barsExit!=null)return;
            float duration=ShotTiming.exit;
            if(duration<=0 || !isActiveAndEnabled){SetBarsHeight(0);return;}
            barsExit=StartCoroutine(SlideBarsOut(bottom.anchorMax.y,duration));
        }
        IEnumerator SlideBarsOut(float height,float duration)
        {
            for(float t=0;t<duration;t+=ObservationTime.DeltaTime)
            {
                DrawBars(Mathf.SmoothStep(height,0,t/duration));
                yield return null;
            }
            DrawBars(0);
            barsExit=null;
        }
        internal void SetBarsHeight(float height)
        {
            if(barsExit!=null){StopCoroutine(barsExit);barsExit=null;}
            DrawBars(height);
        }
        void DrawBars(float height)
        {
            if(!top)
            {
                var canvas=new GameObject("V5 sentence letterbox",typeof(RectTransform),typeof(Canvas));canvas.transform.SetParent(transform,false);
                var c=canvas.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=40;
                var rect=canvas.GetComponent<RectTransform>();
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                top=Bar(canvas.transform,"Top");bottom=Bar(canvas.transform,"Bottom");
            }

            top.anchorMin=new Vector2(0,1-height);top.anchorMax=Vector2.one;
            bottom.anchorMin=Vector2.zero;bottom.anchorMax=new Vector2(1,height);
            top.offsetMin=top.offsetMax=bottom.offsetMin=bottom.offsetMax=Vector2.zero;
            top.gameObject.SetActive(height>0);bottom.gameObject.SetActive(height>0);
        }
        static RectTransform Bar(Transform parent,string name)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var image=go.GetComponent<Image>();image.color=Color.black;image.raycastTarget=false;return image.rectTransform;
        }
        void OnDisable()
        {
            if(runtime&&runtime.entry)Cancel();
            if(top)SetBarsHeight(0);
        }
    }
}
