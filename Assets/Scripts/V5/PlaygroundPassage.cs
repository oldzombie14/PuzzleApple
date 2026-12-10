using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PuzzleApple.V5
{
    public sealed class PlaygroundPassage : MonoBehaviour
    {
        public WorldEntry entry;
        internal SceneTransition Transitions { get; private set; }
        public bool Transitioning => Transitions && Transitions.Busy;
        void Awake() => Transitions = gameObject.AddComponent<SceneTransition>();
        public Playground.PlaygroundWorld World {get;private set;}
        public bool IsOutside=>outside;
        bool outside,galleryPrefetched,visitedGallery;
        Coroutine lessonPreparation;
        readonly AdditiveRoom<ChapterLesson> lessonRoom = new AdditiveRoom<ChapterLesson>("ChapterII_Lesson");
        readonly AdditiveRoom<ChapterRoom> galleryRoom = new AdditiveRoom<ChapterRoom>("ChapterII");
        readonly AdditiveRoom<ChapterRoom> gardenRoom = new AdditiveRoom<ChapterRoom>("ChapterII_Garden");
        readonly AdditiveRoom<ChapterRoom> vitruvianRoom = new AdditiveRoom<ChapterRoom>("ChapterII_Vitruvian");
        public ChapterLesson Lesson => lessonRoom.Room;
        public ChapterRoom Chapter => galleryRoom.Room;
        public ChapterRoom Garden => gardenRoom.Room;
        internal GardenField Field { get; private set; }
        public ChapterRoom Vitruvian => vitruvianRoom.Room;
        public bool InLesson { get; private set; }
        public bool InChapter { get; private set; }
        CameraClearFlags beforeLessonClear;
        Color beforeLessonBackground;
        public ChapterRoom CurrentRoom {
            get {
                if(!InChapter)return Chapter;
                var gate=MembraneDoor.At(entry.player.transform.position,PassageJourney.LightSpace.Gallery|PassageJourney.LightSpace.Garden|PassageJourney.LightSpace.Vitruvian);
                return gate && gate.room?gate.room:Chapter;
            }
        }
        Transform chapterFrame;
        Vector3 previousFeet;
        bool tracking;
        CameraClearFlags indoorClearFlags;
        float indoorFarClip;
        public int TransitionCount {get;private set;}
        readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();
        readonly Dictionary<Behaviour,bool> disabled=new Dictionary<Behaviour,bool>();
        readonly AdditiveRoom<Playground.PlaygroundWorld> playgroundRoom = new AdditiveRoom<Playground.PlaygroundWorld>("Playground");
        Scene playgroundScene => playgroundRoom.Scene;
        GameObject preparedRoot;
        Playground.PlaygroundWorld preparedWorld;
        bool preparing;
        public bool Prepared=>preparedRoot;
        public float PreparationMilliseconds {get;private set;}
        public float ActivationMilliseconds {get;private set;}
        IEnumerator Start(){yield return Prepare();}
        internal IEnumerator Prepare()
        {
            if(preparing){while(preparing)yield return null;yield break;}
            if(preparedRoot)yield break;
            preparing=true;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            yield return playgroundRoom.Load();
            preparedWorld=playgroundRoom.Room;
            if(!preparedWorld){preparing=false;yield break;}
            preparedRoot=preparedWorld.gameObject;
            preparedWorld.PrepareResources();
            PreparationMilliseconds=(float)timer.Elapsed.TotalMilliseconds;preparing=false;
        }
        Playground.AppliedSurfaceLight previewSurface;
        void LateUpdate()
        {
            Playground.AppliedSurfaceLight next=null;
            var mouse=UnityEngine.InputSystem.Mouse.current;
            if(mouse!=null && entry.board.DraggedWorldWord=="light" && Playground.PlayerLightUse.Remaining>0 &&
                CanDropAt(mouse.position.ReadValue())){
                var surface=LightTargetAt(mouse.position.ReadValue());
                if(surface && !surface.Region)next=surface;
            }
            if(next!=previewSurface){
                if(previewSurface)previewSurface.Preview(false);
                if(next)next.Preview(true);
                previewSurface=next;
            }
        }
        void Update()
        {
            if(!Transitioning && IsOutside && lessonPreparation==null)
                lessonPreparation=StartCoroutine(PrepareLesson());
            if(InLesson)
            {
                if(!Transitioning && !galleryPrefetched)
                {
                    galleryPrefetched=true;
                    StartCoroutine(PrefetchGallery());
                }
                CheckFrames();
                return;
            }
            if(IsOutside||InChapter)CheckFrames();
        }
        public void ResetCrossing()=>tracking=false;
        void CheckFrames()
        {
            Vector3 feet=entry.player.transform.position;
            bool ready=entry.room.Opened&&!entry.player.CinematicLocked&&!Transitioning&&!entry.Busy&&!entry.ConfirmingExit&&!entry.chamberLight.Collecting&&!entry.board.Panel.IsOpen;
            if(ready&&tracking)
            {
                if((InChapter || InLesson) && ReachedMirror(feet)){
                    var destination=InChapter ? EnterLesson(Quaternion.identity) : visitedGallery ? EnterChapter() : ReturnToPlayground();
                    StartCoroutine(Transitions.Run(entry,Color.black,.2f,.62f,destination));
                }
                else if(IsOutside&&Crossed(chapterFrame,feet,1.28f,3.65f))
                    StartCoroutine(CrossThreshold(chapterFrame,true));
                else if(IsOutside&&World.doors.appearance.PassageEnabled&&Crossed(World.door.transform,feet,2.07f,5.92f))
                    StartCoroutine(CrossThreshold(World.door.transform,false));
            }
            previousFeet=entry.player.transform.position;
            tracking=ready;
        }
        bool ReachedMirror(Vector3 feet)
        {
            var step=Vector3.ProjectOnPlane(feet-previousFeet,Vector3.up);
            if(step.sqrMagnitude<.000001f)return false;
            var eyeOffset=entry.player.view.position-feet;
            var controller=entry.player.GetComponent<CharacterController>();
            // The physical mirror surround stops the capsule slightly in front of the glass.
            var ray=new Ray(previousFeet+eyeOffset,step.normalized);
            float range=step.magnitude+controller.radius+controller.skinWidth+.16f;
            if(InLesson)return Lesson.ReachedPortal(ray,range);
            return Chapter.mirror.Raycast(ray,out _,range) || Chapter.mirrors && Chapter.mirrors.CrossesCopy(ray,range);
        }
        bool Crossed(Transform frame,Vector3 feet,float halfWidth,float height)
        {
            if(!frame)return false;
            var a=frame.InverseTransformPoint(previousFeet+Vector3.up);
            var b=frame.InverseTransformPoint(feet+Vector3.up);
            if((a.z<0)==(b.z<0)||Mathf.Abs(a.z-b.z)<.0001f)return false;
            var at=Vector3.Lerp(a,b,a.z/(a.z-b.z));
            return Mathf.Abs(at.x)<halfWidth&&at.y>0&&at.y<height;
        }
        IEnumerator CrossThreshold(Transform frame,bool toChapter)
        {
            var from=frame.InverseTransformPoint(previousFeet).z<0?frame.forward:-frame.forward;
            var incoming=Quaternion.Inverse(Quaternion.LookRotation(from,Vector3.up))*entry.player.view.rotation;
            if(toChapter)World.Audio.Play(null);
            return Transitions.Run(entry,Color.black,toChapter?.75f:.2f,toChapter?.9f:.62f,
                toChapter?EnterLesson(incoming):ReturnIndoors());
        }

        void ResetChapterWorkspace()
        {
            ReclaimPlacedInstances();
            entry.board.State.ClearForChapterTransition();
        }
        void ReclaimPlacedInstances()
        {
            entry.board.CancelDrag();
            if(Lesson)Lesson.ReclaimPlacedReflections();
            Playground.PlayerInstance.ReclaimForTransition();
        }

        IEnumerator PrepareLesson()
        {
            yield return lessonRoom.Load();
            if(Lesson)yield return Lesson.PrepareScenery(entry);
        }

        internal IEnumerator EnterLesson(Quaternion incoming)
        {
            if(lessonPreparation==null)lessonPreparation=StartCoroutine(PrepareLesson());
            yield return lessonPreparation;
            if(!Lesson){entry.PlayAreaMusic();yield break;}
            lessonRoom.SetActive(true);
            yield return Lesson.Prepare(this);
            if(InChapter){
                ReclaimPlacedInstances();
                SetChapterActive(false);
                InChapter=false;
            }else ResetChapterWorkspace();
            outside=false;
            tracking=false;
            playgroundRoom.SetActive(false);
            entry.room.GetComponent<FoldingInterior>().enabled=false;
            SceneManager.SetActiveScene(lessonRoom.Scene);
            var camera=entry.player.view.GetComponent<Camera>();
            beforeLessonClear=camera.clearFlags;beforeLessonBackground=camera.backgroundColor;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            InLesson=true;
            Lesson.Enter();
            entry.player.view.rotation=entry.player.transform.rotation*incoming;
            entry.player.AdoptCurrentView();
            entry.sentenceRuntime.ChangeSpace();
        }

        internal void FinishLesson(bool reachedGallery)
        {
            if(InLesson && !Transitioning && !entry.Busy)
                StartCoroutine(Transitions.Run(entry,reachedGallery?Color.white:Color.black,.65f,.65f,
                    reachedGallery?EnterChapter(fromLift:true):RespawnInLesson()));
        }

        IEnumerator RespawnInLesson()
        {
            Lesson.Respawn();
            yield break;
        }

        IEnumerator PrefetchGallery()
        {
            yield return galleryRoom.Load();
            yield return gardenRoom.Load();
            yield return vitruvianRoom.Load();
        }

        IEnumerator EnterChapter(bool fromLift=false)
        {
            yield return PrefetchGallery();
            if(!Chapter || !Garden || !Vitruvian){Lesson.Respawn();yield break;}
            if(fromLift) ResetChapterWorkspace();
            else ReclaimPlacedInstances();
            SetChapterActive(true);
            if(!Chapter.Entry)
            {
                // Start the authored mirror in its closed pose before opening the box.
                yield return null;
                Vitruvian.Bind(entry);
                yield return null;
                Chapter.Bind(entry);
                yield return null;
                Field = Garden.GetComponent<GardenField>();
                Field.Bind(Garden, Chapter, entry);
                Garden.Bind(entry);
            }
            lessonRoom.SetActive(false);
            InLesson=false;
            InChapter=true;
            visitedGallery=true;
            tracking=false;
            Chapter.box.SetFullyOpen();
            SceneManager.SetActiveScene(galleryRoom.Scene);
            var camera=entry.player.view.GetComponent<Camera>();
            camera.clearFlags=beforeLessonClear;camera.backgroundColor=beforeLessonBackground;
            entry.player.Teleport(Chapter.arrival.position,Chapter.arrival.rotation);
            entry.sentenceRuntime.ChangeSpace();
        }
        void SetChapterActive(bool active)
        {
            galleryRoom.SetActive(active);
            gardenRoom.SetActive(active);
            vitruvianRoom.SetActive(active);
        }
        IEnumerator ReturnToPlayground()
        {
            ResetChapterWorkspace();
            entry.board.State.ResetAcquisition(Lesson.mirrorLesson.acquisitionId);
            InLesson=false;
            outside=true;
            tracking=false;
            lessonRoom.SetActive(false);
            entry.room.GetComponent<FoldingInterior>().enabled=true;
            SceneManager.SetActiveScene(playgroundScene);
            playgroundRoom.SetActive(true);
            var camera=entry.player.view.GetComponent<Camera>();
            camera.clearFlags=beforeLessonClear;
            camera.backgroundColor=beforeLessonBackground;
            World.environment.ApplyCurrentLighting();
            entry.player.Teleport(chapterFrame.position-chapterFrame.forward*1.8f,Quaternion.LookRotation(-chapterFrame.forward));
            entry.PlayAreaMusic();
            entry.sentenceRuntime.ChangeSpace();
            yield return lessonRoom.Unload();
            lessonPreparation=null;
        }
        IEnumerator ReturnIndoors()
        {
            ResetChapterWorkspace();
            outside=false;
            playgroundRoom.SetActive(false);
            SceneManager.SetActiveScene(entry.gameObject.scene);
            foreach(var pair in hidden)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;
            foreach(var pair in disabled)if(pair.Key)pair.Key.enabled=pair.Value;
            hidden.Clear();disabled.Clear();
            entry.journey.enabled=true;
            if(entry.chamberLight.observer)entry.chamberLight.observer.enabled=true;
            var camera=entry.player.view.GetComponent<Camera>();
            camera.clearFlags=indoorClearFlags;camera.farClipPlane=indoorFarClip;
            var charge=entry.journey.EndingDoor;
            entry.player.Teleport(charge.RoomLanding,charge.transform.rotation*Quaternion.Euler(0,180,0));
            entry.PlayAreaMusic();
            entry.sentenceRuntime.ChangeSpace();
            entry.player.view.rotation=entry.player.transform.rotation;
            tracking=false;
            yield break;
        }
        public void ArriveFromAscent()
        {
            TransitionCount++;
            ResetChapterWorkspace();
            ActivatePlayground();
            var exit=World.exit;
            var point=exit.position+exit.forward*3;
            point.y=World.ground.bounds.max.y+.12f;
            entry.player.Teleport(point,Quaternion.LookRotation(exit.forward)*Quaternion.Euler(0,40,0));
            tracking=false;
        }
        void ActivatePlayground()
        {
            var player=entry.player;
            var activation=System.Diagnostics.Stopwatch.StartNew();
            playgroundRoom.SetActive(true);Physics.SyncTransforms();World=preparedWorld;outside=true;
            // The original rooms and progress stay alive; only their presentation stops.
            foreach(var r in entry.gameObject.scene.GetRootGameObjects())
            {
                foreach(var renderer in r.GetComponentsInChildren<MeshRenderer>(true))
                    if(!renderer.transform.IsChildOf(player.transform)&&!renderer.transform.IsChildOf(entry.room.transform))
                    {hidden[renderer]=renderer.forceRenderingOff;renderer.forceRenderingOff=true;}
                foreach(var b in r.GetComponentsInChildren<Behaviour>(true))
                    if(b is RoomLightBalance||b is RoomLighting||b is UnityEngine.Rendering.Volume&&!b.GetComponentInParent<IlluminationEffects>()&&!b.GetComponent<WhiteAscent>()||b is Light)
                    {disabled[b]=b.enabled;b.enabled=false;}
            }
            entry.journey.enabled=false;entry.journey.movementObservation.Available=false;
            if(entry.chamberLight.observer)entry.chamberLight.observer.enabled=false;
            SceneManager.SetActiveScene(playgroundScene);
            var camera=player.view.GetComponent<Camera>();
            indoorClearFlags=camera.clearFlags;indoorFarClip=camera.farClipPlane;
            if(!World.Active)
            {
                World.Bind(entry);
                chapterFrame=World.chapterFrame;
            }
            else
            {
                camera.clearFlags=CameraClearFlags.Skybox;camera.farClipPlane=1500;
            }
            entry.PlayAreaMusic();
            entry.sentenceRuntime.ChangeSpace();
            if(!GetComponent<InstanceRecovery>())gameObject.AddComponent<InstanceRecovery>().passage=this;
            World.environment.ApplyCurrentLighting();
            ActivationMilliseconds=(float)activation.Elapsed.TotalMilliseconds;
        }
        public Playground.OpeningLightField DropField=>InLesson?Lesson.Field:InChapter?CurrentRoom.Field:IsOutside?World.field:null;
        Playground.AppliedSurfaceLight DropFloorTarget=>InLesson?Lesson.FloorTarget:InChapter?CurrentRoom.FloorTarget:IsOutside?World.FloorTarget:null;
        public WorldDropRegion DropRegion{
            get{
                if(InLesson)return Lesson.InStarfield?null:Lesson.Region;
                var space=entry.journey.PlayerSpace;
                if(space==PassageJourney.LightSpace.Playground && World)return World.GetComponent<WorldDropRegion>();
                if(space==PassageJourney.LightSpace.Vitruvian && Vitruvian)return Vitruvian.GetComponent<WorldDropRegion>();
                if(space==PassageJourney.LightSpace.Garden && Garden)return Garden.GetComponent<WorldDropRegion>();
                if(space==PassageJourney.LightSpace.Gallery && Chapter)return Chapter.GetComponent<WorldDropRegion>();
                return null;
            }
        }
        internal bool CanUseLightDrawer=>entry.LightUnderstood && !Transitioning && !entry.Busy && !entry.ConfirmingExit &&
            (IsOutside || InLesson || InChapter) && !(IsOutside && entry.portableClosure && entry.portableClosure.Isolated) &&
            DropRegion && DropRegion.Accepts("light") && DropField;
        bool CanDropAt(Vector2 screen)
        {
            var panel=entry.board.Panel;
            return CanUseLightDrawer && panel.IsOpen && !panel.InputBlocked &&
                screen.x>=0 && screen.x<=Screen.width && screen.y>=0 && screen.y<=Screen.height &&
                !RectTransformUtility.RectangleContainsScreenPoint(panel.ContentRoot,screen);
        }
        internal event System.Action OutdoorSurfaceLit, OutdoorShapePlaced;
        internal Playground.AppliedSurfaceLight LightTargetAt(Vector2 screen)
        {
            var ray=entry.player.view.GetComponent<Camera>().ScreenPointToRay(screen);
            float range=entry.chamberLight.collectionDistance;
            bool hitSolid=Physics.Raycast(ray,out var hit,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(IsOutside){
                var rim=World.PictureRimAt(ray,hitSolid ? hit.distance : range);
                if(rim)return rim;
            }
            if(!hitSolid)return null;
            if(hit.collider==DropField.ground)return DropFloorTarget;
            return IsOutside && hit.transform.IsChildOf(World.transform)
                ? hit.collider.GetComponentInParent<Playground.AppliedSurfaceLight>() : null;
        }
        public bool TryDropShape(InstanceShape shape,Vector2 screen)
        {
            if(!CanDropAt(screen))return false;
            var camera=entry.player.view.GetComponent<Camera>();
            var field=DropField;
            if(World.TryPlaceLamp(camera.ScreenPointToRay(screen),GeometryUtility.CalculateFrustumPlanes(camera),shape,DropRegion,field,field.ground)){
                if(IsOutside)OutdoorShapePlaced?.Invoke();
                return true;
            }
            ShowDropFailure(screen);return false;
        }
        void ShowDropFailure(Vector2 screen)
        {
            entry.board.Panel.ShowUnavailablePlacement(screen);
        }
        public bool TryWorldDrop(Cognition.CognitionBoard board,string word,Vector2 screen)
        {
            if(board!=entry.board || word!="light" || !board.State.Knows(word) || !CanDropAt(screen))return false;
            if(InChapter && CurrentRoom.puzzle){
                var ray=entry.player.view.GetComponent<Camera>().ScreenPointToRay(screen);
                if(CurrentRoom.puzzle.DropOnBall(ray))return true;
            }
            var surface=LightTargetAt(screen);
            if(surface && surface.Apply(DropRegion)){
                if(IsOutside)OutdoorSurfaceLit?.Invoke();
                return true;
            }
            ShowDropFailure(screen);return false;
        }
        void OnDestroy()
        {
            foreach(var pair in hidden)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;
            foreach(var pair in disabled)if(pair.Key)pair.Key.enabled=pair.Value;
            lessonRoom.Release();
            vitruvianRoom.Release();
            gardenRoom.Release();
            galleryRoom.Release();
            playgroundRoom.Release();
        }
    }
}
