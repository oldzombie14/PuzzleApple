using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PuzzleApple.V5
{
    public sealed class PlaygroundPassage : MonoBehaviour
    {
        public WorldEntry entry;
        public bool automaticTransition=true;
        [Min(.1f)] public float exitSpeed=4.5f;
        bool crossingPortal;
        internal SceneTransition Transitions { get; private set; }
        public bool Transitioning => crossingPortal || Transitions && Transitions.Busy;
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
        public float LastExitSpeed {get;private set;}
        public Vector3 LastExitVelocity {get;private set;}
        readonly Dictionary<Renderer,bool> hidden=new Dictionary<Renderer,bool>();
        readonly Dictionary<Behaviour,bool> disabled=new Dictionary<Behaviour,bool>();
        readonly AdditiveRoom<Playground.PlaygroundWorld> playgroundRoom = new AdditiveRoom<Playground.PlaygroundWorld>("Playground");
        Scene playgroundScene => playgroundRoom.Scene;
        public const float TransferDepth=-.45f;
        const float WindowDepth=TransferDepth;
        Transform shaft;
        Renderer window;
        Camera windowCamera;
        RenderTexture windowTexture;
        Material windowMaterial;
        readonly Plane[] viewPlanes=new Plane[6];
        readonly List<Behaviour> previewDisabled=new List<Behaviour>();
        public int TransferredLamps {get;private set;}
        GameObject preparedRoot;
        Playground.PlaygroundWorld preparedWorld;
        bool preparing,warmed;
        public bool Prepared=>preparedRoot;
        public bool RenderingWarmed=>warmed;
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
        void StartWindow()
        {
            if(windowCamera||!preparedWorld)return;
            // Keep playground physics live without letting its weather, music or lights own the indoor scene.
            foreach(var behaviour in preparedRoot.GetComponentsInChildren<Behaviour>(true))
            {
                if(!behaviour.enabled||behaviour is Playground.OpeningLight||behaviour is Playground.OpeningLightField)continue;
                previewDisabled.Add(behaviour);behaviour.enabled=false;
            }
            preparedWorld.field.observer=entry.player.transform;
            playgroundRoom.SetActive(true);
            Physics.SyncTransforms();
            var go=new GameObject("Playground view through floor",typeof(Camera));
            SceneManager.MoveGameObjectToScene(go,playgroundScene);
            windowCamera=go.GetComponent<Camera>();windowCamera.enabled=false;
            windowCamera.clearFlags=CameraClearFlags.Skybox;windowCamera.farClipPlane=1500;
            var playerCamera=entry.player.view.GetComponent<Camera>();
            windowTexture=new RenderTexture(Mathf.Max(1,playerCamera.pixelWidth),Mathf.Max(1,playerCamera.pixelHeight),24,RenderTextureFormat.ARGB32){name="Floor opening playground view"};
            windowTexture.Create();windowCamera.targetTexture=windowTexture;
            windowMaterial=new Material(entry.journey.floorPortalShader);
            windowMaterial.SetTexture("_BaseMap",windowTexture);
            window.sharedMaterial=windowMaterial;
            RenderWindow();
        }
        Vector3 OutletCentre()
        {
            var floor=entry.journey.floorSurface;
            var centre=preparedWorld.exit.position;
            centre.y=Mathf.Max(centre.y,preparedWorld.ground.bounds.max.y+floor.HoleWidth*.5f+entry.player.view.localPosition.y+.15f);
            return centre;
        }
        // Looking down through the floor corresponds to looking forward out of the door.
        Quaternion PortalRotation=>preparedWorld.exit.rotation*Quaternion.Euler(-90,0,0)*Quaternion.Inverse(entry.journey.Root.rotation);
        Vector3 ThroughPortal(Vector3 point)
        {
            var j=entry.journey;
            var centre=j.Root.TransformPoint(new Vector3(0,WindowDepth,j.floorSurface.HoleCentreZ));
            return OutletCentre()+PortalRotation*(point-centre);
        }
        Quaternion OutletView(Transform eye)
        {
            var forward=PortalRotation*eye.forward;
            if(Vector3.Cross(Vector3.up,forward).sqrMagnitude<.000001f)
                forward=(forward+preparedWorld.exit.forward*.001f).normalized;
            return Quaternion.LookRotation(forward,Vector3.up);
        }
        void RenderWindow()
        {
            var eye=entry.player.view;
            var source=eye.GetComponent<Camera>();
            var outlet=preparedWorld.exit;
            windowCamera.transform.SetPositionAndRotation(ThroughPortal(eye.position),OutletView(eye));
            windowCamera.nearClipPlane=source.nearClipPlane;
            windowCamera.fieldOfView=source.fieldOfView;
            windowCamera.aspect=source.aspect;
            windowCamera.ResetProjectionMatrix();
            // Clip the world behind the exit, keeping the same screen rays as the player.
            var view=windowCamera.worldToCameraMatrix;
            var normal=view.MultiplyVector(outlet.forward);
            var point=view.MultiplyPoint(OutletCentre());
            float depth=Vector3.Dot(point,normal);
            if(depth>source.nearClipPlane)
                windowCamera.projectionMatrix=windowCamera.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,point)));
            float approach=Mathf.InverseLerp(1.3f,.5f,depth)*Mathf.InverseLerp(.08f,.45f,depth);
            windowMaterial.SetFloat("_Shimmer",approach*Mathf.Clamp01(-entry.player.VerticalVelocity/6));
            var previous=SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(playgroundScene);
                preparedWorld.sun.enabled=true;
                RenderSettings.sun=preparedWorld.sun;
                preparedWorld.environment.ApplyCurrentLighting();
                windowCamera.Render();warmed=true;
            }
            finally{preparedWorld.sun.enabled=false;SceneManager.SetActiveScene(previous);}
        }
        void LateUpdate()
        {
            if(IsOutside && World && World.FloorTarget){
                var mouse=UnityEngine.InputSystem.Mouse.current;
                bool preview=mouse!=null && entry.board.DraggedWorldWord=="light" && Playground.PlayerLightUse.Remaining>0 &&
                    !World.FloorTarget.Region && CanDropOutdoors(mouse.position.ReadValue()) && HitsGround(mouse.position.ReadValue());
                World.FloorTarget.Preview(preview);
            }
            if(!windowCamera||!window||InChapter||InLesson||IsOutside)return;
            var j=entry.journey;
            if(!j.InSecondRoom||entry.portableClosure&&entry.portableClosure.Isolated)return;
            var feet=j.Root.InverseTransformPoint(entry.player.transform.position);
            var eye=j.Root.InverseTransformPoint(entry.player.view.position);
            if(automaticTransition&&!Transitioning&&!entry.Busy&&!entry.ConfirmingExit&&eye.y<=WindowDepth+entry.player.view.GetComponent<Camera>().nearClipPlane&&j.floorSurface.FitsOpening(feet,0))
            {
                Travel();
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(entry.player.view.GetComponent<Camera>(),viewPlanes);
            if(!GeometryUtility.TestPlanesAABB(viewPlanes,window.bounds))return;
            RenderWindow();
        }
        public bool TransferLamp(DriftingLight source,Vector3 local,float fallingSpeed)
        {
            if(!preparedWorld||!preparedRoot.activeSelf)return false;
            var outlet=preparedWorld.exit;var floor=entry.journey.floorSurface;
            Vector3 position=OutletCentre()+outlet.right*local.x+outlet.up*(local.z-floor.HoleCentreZ)+outlet.forward*.25f;
            var lamp=preparedWorld.field.Spawn(position,source.transform.lossyScale.x);
            if(!lamp)return false;
            lamp.GetComponent<Playground.LightMotion>().Launch(outlet.forward*Mathf.Clamp(fallingSpeed,9.1f,22)+Vector3.up*3,preparedWorld.ground);
            TransferredLamps++;return true;
        }
        void ReleaseWindow()
        {
            if(windowCamera){windowCamera.targetTexture=null;Destroy(windowCamera.gameObject);}
            if(window)window.gameObject.SetActive(false);
            if(windowTexture){windowTexture.Release();Destroy(windowTexture);}
            if(windowMaterial)Destroy(windowMaterial);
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
            if(IsOutside||InChapter)
            {
                CheckFrames();
                return;
            }
            if(Transitioning||!entry||!entry.journey||!entry.journey.floorSurface)return;
            var j=entry.journey;
            if(!j.floorSurface.HoleOpen&&j.floorSurface.HoleProgress<=0)return;
            if(!shaft)BuildTunnel();
            if(!windowCamera&&preparedWorld)StartWindow();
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
            if(Picker)Picker.Close();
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
                    reachedGallery?EnterChapter():RespawnInLesson()));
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

        IEnumerator EnterChapter()
        {
            yield return PrefetchGallery();
            if(!Chapter || !Garden || !Vitruvian){Lesson.Respawn();yield break;}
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
                Field.BindPlacedLights(entry);
            }
            ReclaimPlacedInstances();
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
            yield break;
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
            if(window && entry.journey.floorMotion.openHoleWhenGrounded){window.gameObject.SetActive(true);StartWindow();}
            entry.PlayAreaMusic();
            entry.sentenceRuntime.ChangeSpace();
            entry.player.view.rotation=entry.player.transform.rotation;
            tracking=false;
            yield break;
        }
        void BuildTunnel()
        {
            var j=entry.journey;float width=j.floorSurface.HoleWidth;
            shaft=new GameObject("Downward passage").transform;shaft.SetParent(j.Root,false);
            // Keep the capsule inside the shaft until its eye crosses the portal.
            float liningHeight=-WindowDepth+entry.player.GetComponent<CharacterController>().height;
            shaft.localPosition=new Vector3(0,0,j.floorSurface.HoleCentreZ);
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name="View through floor opening";
            quad.transform.SetParent(shaft,false);
            quad.transform.localPosition=new Vector3(0,WindowDepth,0);
            quad.transform.localRotation=Quaternion.Euler(90,0,0);
            quad.transform.localScale=new Vector3(width,width,1);
            var collider=quad.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            window=quad.GetComponent<Renderer>();window.sharedMaterial=j.blackSurround;
            window.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var lining=new MaterialPropertyBlock();
            lining.SetFloat("_SurfaceMode",0);
            lining.SetFloat("_EdgeWidth",0);
            lining.SetFloat("_LiningShade",.8f);
            foreach(float side in new[]{-1f,1f})foreach(bool x in new[]{false,true})
            {
                var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Passage lining";wall.transform.SetParent(shaft,false);
                wall.transform.localPosition=Vector3.down*(liningHeight*.5f)+(x?Vector3.right:Vector3.forward)*side*(width*.5f+.1f);
                wall.transform.localScale=x?new Vector3(.2f,liningHeight,width+.4f):new Vector3(width,liningHeight,.2f);
                var renderer=wall.GetComponent<Renderer>();
                renderer.sharedMaterial=j.floorSurface.floorMaterial;
                renderer.SetPropertyBlock(lining);
            }
            j.floorSurface.OpeningResized+=ResizeShaft;
            ResizeShaft(j.floorSurface.OpenWidth);
        }
        void ResizeShaft(float width)
        {
            float scale=width/entry.journey.floorSurface.HoleWidth;
            shaft.localScale=new Vector3(scale,1,scale);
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
            entry.player.AdoptCurrentView();entry.player.Launch(Vector3.zero);tracking=false;
        }
        void ActivatePlayground()
        {
            ReleaseWindow();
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
            foreach(var behaviour in previewDisabled)if(behaviour)behaviour.enabled=true;
            previewDisabled.Clear();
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
        void Travel()
        {
            crossingPortal=true;TransitionCount++;entry.sentenceRuntime.presentation.Cancel();
            var player=entry.player;var panel=entry.board.Panel;
            bool oldBlocked=panel.InputBlocked,oldMove=player.MovementLocked,oldCinematic=player.CinematicLocked;
            var motor=player.GetComponent<CharacterController>();
            var incoming=motor.velocity;
            incoming.y=player.VerticalVelocity;
            entry.board.CancelDrag();panel.SetOpen(false);panel.InputBlocked=true;player.CinematicLocked=true;player.MovementLocked=true;
            try
            {
                ResetChapterWorkspace();
                var eyePosition=ThroughPortal(player.view.position);
                var rotation=OutletView(player.view);
                var exit=preparedWorld.exit;
                var velocity=PortalRotation*incoming;
                LastExitSpeed=Mathf.Clamp(Vector3.Dot(velocity,exit.forward),0,exitSpeed);
                velocity=Vector3.ProjectOnPlane(velocity,exit.forward)+exit.forward*LastExitSpeed;
                LastExitVelocity=velocity;
                ActivatePlayground();
                player.Teleport(eyePosition-Vector3.up*player.view.localPosition.y,exit.rotation);
                player.view.rotation=rotation;player.AdoptCurrentView();
                player.Launch(velocity);
                tracking=false;
            }
            finally
            {
                player.CinematicLocked=oldCinematic;player.MovementLocked=oldMove;
                panel.InputBlocked=oldBlocked;player.SetPanelOpen(false);player.SuppressInteractionThisFrame();crossingPortal=false;
            }
        }
        public Playground.OpeningLightField DropField => InLesson ? Lesson.Field :
            InChapter && CurrentRoom == Garden ? Field.Lamps :
            InChapter && CurrentRoom == Vitruvian ? Vitruvian.puzzle.field : IsOutside ? World.field : null;
        public ShapePicker Picker {get;private set;}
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
        bool CanDropOutdoors(Vector2 screen)
        {
            var panel=entry.board.Panel;
            return IsOutside && World && World.Active && entry.LightUnderstood && !Transitioning && !entry.Busy && !entry.ConfirmingExit &&
                !(entry.portableClosure && entry.portableClosure.Isolated) && DropRegion && DropRegion.Accepts("light") &&
                panel.IsOpen && !panel.InputBlocked && screen.x>=0 && screen.x<=Screen.width && screen.y>=0 && screen.y<=Screen.height &&
                !RectTransformUtility.RectangleContainsScreenPoint(panel.ContentRoot,screen);
        }
        internal event System.Action OutdoorGroundLit, OutdoorShapePlacedOnGround;
        internal bool HitsGround(Vector2 screen)
        {
            var ray=entry.player.view.GetComponent<Camera>().ScreenPointToRay(screen);
            return Physics.Raycast(ray,out var hit,entry.chamberLight.collectionDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                hit.collider==World.ground;
        }
        public bool TryDropShape(InstanceShape shape,Vector2 screen)
        {
            if(!CanDropOutdoors(screen))return false;
            var camera=entry.player.view.GetComponent<Camera>();
            // Test the original target before the new lamp can intercept this ray.
            bool onGround=OutdoorShapePlacedOnGround!=null && HitsGround(screen);
            if(World.TrySpawnInView(camera.ScreenPointToRay(screen),GeometryUtility.CalculateFrustumPlanes(camera),shape,DropRegion)){
                if(onGround)OutdoorShapePlacedOnGround?.Invoke();
                return true;
            }
            ShowDropFailure(screen);return false;
        }
        void ShowDropFailure(Vector2 screen)
        {
            if(!Picker)Picker=entry.board.Panel.gameObject.AddComponent<ShapePicker>();
            Picker.Failed(entry.board.Panel,screen);
        }
        public bool TryWorldDrop(Cognition.CognitionBoard board,string word,Vector2 screen)
        {
            if(IsOutside){
                if(board!=entry.board || word!="light" || !CanDropOutdoors(screen))return false;
                if(HitsGround(screen) && World.FloorTarget.Apply(DropRegion)){
                    OutdoorGroundLit?.Invoke();
                    return true;
                }
                ShowDropFailure(screen);return false;
            }
            var region=DropRegion;
            if(!region || !region.Accepts(word) || Transitioning||board!=entry.board||!board.Panel.IsOpen||board.Panel.InputBlocked||!board.State.Knows(word))return false;
            if(screen.x<0||screen.y<0||screen.x>Screen.width||screen.y>Screen.height)return false;
            if(RectTransformUtility.RectangleContainsScreenPoint(board.Panel.ContentRoot,screen))return false;
            if(!Picker)Picker=entry.board.Panel.gameObject.AddComponent<ShapePicker>();
            var camera=entry.player.view.GetComponent<Camera>();
            var ray=camera.ScreenPointToRay(screen);var frustum=GeometryUtility.CalculateFrustumPlanes(camera);
            if(InChapter && CurrentRoom==Vitruvian && word=="light" && Vitruvian.puzzle.DropOnBall(ray))return true;
            if(word=="light" && !entry.LightUnderstood)return false;
            Picker.Show(board.Panel,screen,region.shapes,shape=>{
                if(DropRegion!=region || !region.Accepts(word))return;
                if(InLesson){
                    if(!World.TryPlaceLamp(ray,frustum,shape,region,Lesson.Field,Lesson.Ground))Picker.Failed(screen);
                    return;
                }
                if(InChapter && DropField){
                    if(!World.TryPlaceLamp(ray,frustum,shape,region,DropField,CurrentRoom.floor))Picker.Failed(screen);
                    return;
                }
                Debug.Log("World drop: Chapter II placement is not implemented.");
            });
            return true;
        }
        void OnDestroy()
        {
            if(shaft&&entry&&entry.journey&&entry.journey.floorSurface)entry.journey.floorSurface.OpeningResized-=ResizeShaft;
            ReleaseWindow();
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
