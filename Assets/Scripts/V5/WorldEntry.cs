using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using PuzzleApple.V5.Cognition;
using PuzzleApple.V5.Playground;

namespace PuzzleApple.V5
{
    internal enum ChapterStart { ChapterI, Playground, ChapterII }

    public sealed class WorldEntry : MonoBehaviour
    {
        public WorldProgress Progress { get; } = new WorldProgress();
        public SentenceEntityRegistry Entities { get; } = new SentenceEntityRegistry();
        public FirstPersonController player;
        public CognitionBoard board;
        public FoldingRoom room;
        public Button enterButton, exitButton, confirmButton, cancelButton;
        public Image blackBackground;
        [SerializeField] ShaderVariantCollection openingLighting;
        public GameObject dialog;
        public SentenceFeedback feedback;
        public ChamberLight chamberLight;
        public PassageJourney journey;
        public PortableClosure portableClosure;
        public SentenceRuntime sentenceRuntime;
        [FormerlySerializedAs("outdoor")] public PlaygroundPassage playground;
        [FormerlySerializedAs("endExhibitionAtGallery")]
        [Tooltip("临时展出封进度页。登上充能门外的星空平台时显示。关闭后可继续乘板。")]
        [SerializeField] bool endExhibitionAtPlatform = true;
        [FormerlySerializedAs("introMusic")] public MusicTrack chapterOneMusic;
        public SessionAudio MusicPlayer { get; private set; }
        bool boxAllowsMusic;
        static ChapterStart requestedStart;
        [Min(0)] public float blackFadeDuration = .8f;
        [Min(0)] public float closedPauseDuration = .65f, dialogFadeDuration = .5f;
        public bool Entered { get; private set; }
        public bool LightUnderstood { get; private set; }
        public event System.Action LightUnderstandingGained;
        internal event System.Action WorldOpenCommandStarted;
        internal void UnderstandLight()
        {
            if(LightUnderstood)return;
            LightUnderstood=true;
            board.State.TryAcquireWord("chapterOne.altar.light",board.Catalog.Word("light"));
            LightUnderstandingGained?.Invoke();
        }
        public bool Busy { get; private set; }
        const float OpeningReticleFloorProgress = .25f;
        internal bool OpeningReticleVisible => openingBox && openingBox.FloorFinishProgress >= OpeningReticleFloorProgress;
        public bool ConfirmingExit => dialog.activeSelf;
        public bool Exiting { get; private set; }
        public bool DialogReady { get; private set; }
        bool wasPanelOpen;
        Coroutine worldRoutine;
        FoldingRoom closingBox,openingBox;
        int worldGroup=-1;
        public bool RunningWorldCommand(int id)=>worldGroup==id;
        string worldRule;
        CanvasGroup foldCaption;
        [Min(.1f)] public float worldLevelDuration=1.2f;
        bool leveling,previousCameraLock;


        void Start()
        {
            MusicPlayer = gameObject.AddComponent<SessionAudio>();
            foreach (var option in new[] { exitButton, confirmButton, cancelButton })
            {
                option.interactable = true;
                var palette = option.colors;
                palette.normalColor = new Color(.65f, .65f, .65f);
                palette.highlightedColor = palette.selectedColor = Color.white;
                option.colors = palette;
            }
            dialog.SetActive(false);
            enterButton.gameObject.SetActive(false);
            exitButton.onClick.AddListener(RequestExit);
            confirmButton.onClick.AddListener(ConfirmExit);
            cancelButton.onClick.AddListener(CancelExit);
            if(!sentenceRuntime)sentenceRuntime=GetComponent<SentenceRuntime>();
            if(!sentenceRuntime)sentenceRuntime=gameObject.AddComponent<SentenceRuntime>();
            sentenceRuntime.Initialize(this);
            if(!playground)playground=GetComponent<PlaygroundPassage>();
            if(!playground)playground=gameObject.AddComponent<PlaygroundPassage>();
            playground.entry=this;
            board.State.Changed+=OnSentences;
            board.State.AttemptBlocked+=OnAttemptBlocked;
            gameObject.AddComponent<ChapterDrawer>();
            EnterWorld();
        }
        void OnDestroy()
        {
            if(!board || board.State==null)return;
            board.State.Changed-=OnSentences;
            board.State.AttemptBlocked-=OnAttemptBlocked;
        }
        void OnAttemptBlocked(int groupId){
            feedback.Play(groupId,sentenceRuntime.UnexecutedResponse(board.State.Find(groupId)));
            board.DelayRetryPrompt(groupId,feedback.duration*1.2f);
        }
        void OnSentences(CognitionChange change)=>sentenceRuntime.Refresh(change);
        void Update()
        {
            if(Entered) exitButton.gameObject.SetActive(board.Panel.IsOpen && !Busy && !ConfirmingExit);
        }
        void LateUpdate()
        {
            // Resolve after player input so cancelling restores the same cursor state as OFF.
            if (ConfirmingExit && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CancelExit();
        }
        public void EnterWorld()
        {
            if(Entered || Busy)return;
            foreach(var id in new[]{"positive","negative","world"}) board.State.TryAcquireWord("entry."+id,board.Catalog.Word(id));
            player.enabled=true;
            var destination = requestedStart;
            ResetChapterRequest();
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            var bulb = gameObject.AddComponent<PlaybulbConnection>();
            bool? initialLight = destination == ChapterStart.ChapterI && chamberLight ? chamberLight.TargetOn : (bool?)null;
            bulb.Connect(sentenceRuntime.LightCommands, initialLight, chamberLight ? chamberLight.fadeDuration : 1.2f);
#endif
            if (destination != ChapterStart.ChapterI)
            {
                Entered=true;
                board.Panel.InputBlocked=false;
                StartCoroutine(playground.Transitions.Run(this, Color.black, 0, blackFadeDuration, StartAtDestination(destination)));
            }
            else
            {
                StartCoroutine(RevealWorld());
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetChapterRequest() => requestedStart = ChapterStart.ChapterI;

        internal bool TryEndExhibitionAtPlatform()
        {
            if (!endExhibitionAtPlatform || Busy || !playground.InLesson) return false;
            sentenceRuntime.presentation.Cancel();
            board.CancelDrag();
            board.Panel.SetOpen(false);
            Busy = true;
            board.Panel.InputBlocked = true;
            player.MovementLocked = player.CinematicLocked = true;
            Cursor.lockState = CursorLockMode.None;
            ExhibitionEndPage.Show(blackBackground.transform.parent, () => RestartAtChapter(ChapterStart.ChapterI));
            return true;
        }

        internal void RestartAtChapter(ChapterStart destination)
        {
            // Reload the session owner even when the active scene is an additive room.
            var load = SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
            if (load == null) return;
            requestedStart = destination;
            Busy = true;
            board.CancelDrag();
            board.Panel.InputBlocked = true;
            player.CinematicLocked = true;
            blackBackground.color = Color.black;
            blackBackground.raycastTarget = true;
            blackBackground.transform.SetAsLastSibling();
            blackBackground.gameObject.SetActive(true);
        }

        IEnumerator StartAtDestination(ChapterStart destination)
        {
            room.SetFullyOpen();
            yield return journey.Ascent.ArrivePlayground();
            if (!playground.IsOutside) yield break;
            UnderstandLight();
            boxAllowsMusic = true;
            if (destination == ChapterStart.Playground)
            {
                foreach (var word in board.Catalog.Words)
                    if (!board.State.Knows(word.Id))
                        board.State.TryAcquireWord("chapter-select." + word.Id, word);
            }
            else
            {
                foreach (var id in new[] { "move", "floor", "door", "mirror" })
                    board.State.TryAcquireWord("chapter-select." + id, board.Catalog.Word(id));
                yield return playground.EnterLesson(Quaternion.identity);
            }
            PlayAreaMusic();
        }
        IEnumerator RevealWorld()
        {
            Busy=true;
            board.Panel.InputBlocked=true;
            board.Panel.SetOpen(true);
            blackBackground.transform.SetAsLastSibling();
            blackBackground.color=Color.black;
            blackBackground.raycastTarget=true;
            blackBackground.gameObject.SetActive(true);
            yield return null;

            // First light-off switches both forward passes out of the soft-shadow variant.
            // Present black before asking the driver to prepare those programs.
            if (openingLighting && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                while (!openingLighting.isWarmedUp)
                {
                    bool finished;
                    try { finished = openingLighting.WarmUpProgressively(1); }
                    catch (System.Exception error)
                    {
                        Debug.LogException(error, this);
                        break;
                    }
                    yield return null;
                    if (finished) break;
                }
            }
            // Keep the last compilation frame's elapsed time out of the fade and tutorial.
            yield return null;
            Entered=true;
            Busy=false;
            board.Panel.InputBlocked=false;
            blackBackground.raycastTarget=false;
            board.Panel.GetComponent<WordLibrary>().TeachFirstDrag();
            if(blackFadeDuration>0)
            {
                for(float t=0;t<blackFadeDuration;t+=Time.unscaledDeltaTime)
                {
                    if(Exiting)yield break;
                    blackBackground.color=new Color(0,0,0,1-Mathf.SmoothStep(0,1,t/blackFadeDuration));
                    yield return null;
                }
            }
            if(!Exiting)blackBackground.gameObject.SetActive(false);
        }
        static CanvasGroup Ink(GameObject target)
        {
            var ink=target.GetComponent<CanvasGroup>();
            return ink ? ink : target.AddComponent<CanvasGroup>();
        }
        public void RequestExit()
        {
            if(Busy || ConfirmingExit || Exiting) return;
            if(Entered) StartCoroutine(CloseWorld(-1));
            else ShowDialog();
        }
        internal bool CanStartWorldCommand(bool open) =>
            Entered && !Busy && !ConfirmingExit && !Exiting && (!open || !CurrentOpeningBox.Opened);
        public void OpenWorld(int groupId)
        {
            if(!Entered || Busy || ConfirmingExit) return;
            if(CurrentOpeningBox.Opened) { if(groupId>=0){feedback.Play(groupId,false);} return; }
            if(groupId>=0) WorldOpenCommandStarted?.Invoke();
            worldGroup=groupId;worldRule="world.on";worldRoutine=StartCoroutine(Open(groupId));
        }
        FoldingRoom CurrentOpeningBox=>playground&&playground.InChapter&&room.Opened?playground.Chapter.box:room;
        internal void PlayAreaMusic()
        {
            MusicTrack track = null;
            if (boxAllowsMusic)
            {
                if (playground.IsOutside) track = playground.World.music;
                else if (!playground.InLesson && !playground.InChapter) track = chapterOneMusic;
            }
            MusicPlayer.Play(track);
        }
        IEnumerator Open(int groupId)
        {
            Busy=true; board.Panel.InputBlocked=true;
            if(groupId>=0) {feedback.Play(groupId,true);yield return new WaitForSecondsRealtime(feedback.duration);}
            board.Panel.SetOpen(false);
            if(groupId>=0)yield return LevelWorldView(groupId);
            if(portableClosure)portableClosure.Restore();
            var opening=CurrentOpeningBox;
            openingBox=opening;
            opening.Open(player.transform);
            boxAllowsMusic = true;
            PlayAreaMusic();
            board.Panel.InputBlocked=false;
            yield return ShowFold(groupId,true,opening);
            if(portableClosure)portableClosure.FinishOpening(opening);
            openingBox=null;
            Busy=false;player.MovementLocked=false;worldGroup=-1; board.Panel.InputBlocked=false;
        }
        public void CloseWorldFromSentence(int groupId)
        {
            if(Entered && !Busy && !ConfirmingExit){worldGroup=groupId;worldRule="world.off";worldRoutine=StartCoroutine(CloseWorld(groupId));}
        }
        public void InterruptRemovedWorldSentence()
        {
            if(worldGroup<0||ConfirmingExit||Exiting)return;
            var group=board.State.Find(worldGroup);
            if(group!=null&&group.Effective&&group.RuleId==worldRule)return;
            if(worldRoutine!=null)StopCoroutine(worldRoutine);
            openingBox=null;
            EndWorldShot();
            (worldRule=="world.on"?CurrentOpeningBox:closingBox?closingBox:room).HoldCurrentPose();worldGroup=-1;Busy=false;
            board.Panel.InputBlocked=false;board.Panel.SetOpen(true);
            // A half-closed portable box still owns the frozen position. Opening it
            // releases the lock; view and editing remain available while paused.
        }
        IEnumerator CloseWorld(int groupId)
        {
            closingBox=room;
            Busy=true; player.MovementLocked=true;
            board.CancelDrag(); board.Panel.InputBlocked=true;
            // Showing exit confirmation is a visible effect even when no fold is needed.
            if(groupId>=0) {feedback.Play(groupId,true);yield return new WaitForSecondsRealtime(feedback.duration);}
            wasPanelOpen=board.Panel.IsOpen; board.Panel.SetOpen(false);
            if(groupId>=0)yield return LevelWorldView(groupId);
            var gallery=playground&&playground.InChapter?playground.Chapter.box:null;
            bool atEntrance=gallery && gallery.Progress>0 && (!portableClosure || !portableClosure.Isolated) && playground.Chapter.FitsArrivalBox(player.GetComponent<CharacterController>());
            if(!atEntrance && portableClosure&&!portableClosure.CanFold)
            {
                yield return FadeWorldShot(true);
                worldGroup=-1;ShowDialog();yield break;
            }
            if(atEntrance){
                closingBox=gallery;
                closingBox.CloseInPlace(player.transform.position);
            }else{
                if(portableClosure)portableClosure.Prepare();
                room.CloseAt(player.transform.position);
            }
            boxAllowsMusic = false;
            MusicPlayer.Play(null, closingBox.RemainingCloseSeconds);
            board.Panel.InputBlocked=false;
            yield return ShowFold(groupId,false,closingBox);
            yield return new WaitForSecondsRealtime(closedPauseDuration);
            worldGroup=-1;
            ShowDialog();
        }
        IEnumerator ShowFold(int groupId,bool opening,FoldingRoom folding)
        {
            if(!folding.Animating&&foldCaption){yield return FadeWorldShot(!opening);yield break;}
            while(folding.Animating)
            {
                if(foldCaption)
                {
                    float remaining=opening?1-folding.Progress:folding.Progress;
                    if(board.Panel.IsOpen)remaining=0;
                    SetWorldShotVisibility(opening?Mathf.SmoothStep(0,1,remaining/.18f):1,Mathf.SmoothStep(0,1,remaining));
                }
                yield return null;
            }
            SetWorldShotVisibility(opening?0:1,0);
            if(opening)EndWorldShot();
        }
        IEnumerator LevelWorldView(int groupId)
        {
            if(!sentenceRuntime.presentation.enabledShots)yield break;
            foldCaption=SentenceCaption.Show(transform,board.State.Find(groupId));
            previousCameraLock=player.CinematicLocked;
            player.CinematicLocked=true;
            leveling=true;
            var view=player.view;
            var start=view.rotation;
            var settings = sentenceRuntime.presentation.settings;
            var profile = settings ? settings.worldLevelView : null;
            var angles = profile ? profile.Angles(view, null, null) : new Vector3(0, view.eulerAngles.y, 0);
            var goal = Quaternion.Euler(angles.x, angles.y, 0);
            for(float t=0;t<worldLevelDuration;t+=Time.unscaledDeltaTime)
            {
                float u=Mathf.SmoothStep(0,1,t/worldLevelDuration);
                view.rotation=Quaternion.Slerp(start,goal,u);
                SetWorldShotVisibility(u);
                yield return null;
            }
            view.rotation=goal;
            SetWorldShotVisibility(1);
            ReleaseWorldCamera();
        }
        void ReleaseWorldCamera()
        {
            if(!leveling)return;
            leveling=false;
            player.AdoptCurrentView();
            player.CinematicLocked=previousCameraLock;
            player.RestoreGameplayCursor();
        }
        void SetWorldShotVisibility(float amount,float? captionAlpha=null)
        {
            if(!foldCaption)return;
            foldCaption.alpha=captionAlpha??amount;
            sentenceRuntime.presentation.SetBarsHeight(.09f*amount);
        }
        IEnumerator FadeWorldShot(bool keepBars=false)
        {
            if(!foldCaption)yield break;
            for(float t=0;t<.4f;t+=Time.unscaledDeltaTime)
            {
                float alpha=1-Mathf.SmoothStep(0,1,t/.4f);
                SetWorldShotVisibility(keepBars?1:alpha,alpha);
                yield return null;
            }
            SetWorldShotVisibility(keepBars?1:0,0);
            if(!keepBars)EndWorldShot();
        }
        void EndWorldShot()
        {
            ReleaseWorldCamera();
            if(foldCaption)sentenceRuntime.presentation.RetractBars();
            SentenceCaption.Clear(ref foldCaption);
        }
        void ShowDialog()
        {
            board.CancelDrag(); board.Panel.InputBlocked=true;
            // Position stays frozen; view remains controlled during folding.
            player.MovementLocked=true;
            player.PointerUIActive=true;
            Cursor.lockState=CursorLockMode.None; Cursor.visible=false;
            Busy=true;DialogReady=false;
            var ink=Ink(dialog);ink.alpha=0;ink.interactable=false;
            dialog.SetActive(true);
            StartCoroutine(FadeDialog(ink));
        }
        IEnumerator FadeDialog(CanvasGroup ink)
        {
            for(float t=0;t<dialogFadeDuration;t+=Time.unscaledDeltaTime)
            {
                ink.alpha=Mathf.SmoothStep(0,1,t/Mathf.Max(.001f,dialogFadeDuration));
                yield return null;
            }
            ink.alpha=1;ink.interactable=true;DialogReady=true;Busy=false;
        }
        public void CancelExit()
        {
            if(!ConfirmingExit || !DialogReady || Exiting)return;
            dialog.SetActive(false);
            EndWorldShot();
            DialogReady=false;
            player.PointerUIActive=false;
            if(Entered)
            {
                player.MovementLocked=false;
                board.Panel.InputBlocked=false; board.Panel.SetOpen(wasPanelOpen);
                Cursor.lockState=wasPanelOpen?CursorLockMode.None:CursorLockMode.Locked;
                Cursor.visible=false; player.SuppressInteractionThisFrame();
            }
        }
        public void ConfirmExit()
        {
            if(ConfirmingExit&&DialogReady&&!Exiting)StartCoroutine(Quit());
        }
        IEnumerator Quit()
        {
            Exiting=true; dialog.SetActive(false); player.CinematicLocked=true;
            blackBackground.raycastTarget=true;
            blackBackground.gameObject.SetActive(true);blackBackground.transform.SetAsLastSibling();
            for(float t=0;t<blackFadeDuration;t+=Time.unscaledDeltaTime)
            {blackBackground.color=new Color(0,0,0,Mathf.SmoothStep(0,1,t/Mathf.Max(.001f,blackFadeDuration)));yield return null;}
            blackBackground.color=Color.black;yield return new WaitForEndOfFrame();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
    }
}



