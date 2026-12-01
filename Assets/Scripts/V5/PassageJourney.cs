using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class PassageJourney : MonoBehaviour, IProgressBoundary, ISentenceOutputState<PassageJourney.LampMotionState>
    {
        [System.Serializable]
        public struct LampMotionState { public DriftingLight.State[] lamps; }
        public LampMotionState CaptureState() => new LampMotionState {
            lamps = lamps.ConvertAll(lamp => lamp.CaptureMotion()).ToArray()
        };
        public bool TryRestoreState(LampMotionState state)
        {
            if (state.lamps == null) return false;
            var saved = new Dictionary<int, DriftingLight.State>();
            foreach (var record in state.lamps)
                if (!record.Valid || !saved.TryAdd(record.slot, record)) return false;
            foreach (var lamp in lamps)
                if (saved.TryGetValue(lamp.SlotIndex, out var record)) lamp.RestoreMotion(record);
            return true;
        }

        public WorldEntry entry;
        public Material whitePath,blackSurround,roomMaterial,lampMaterial;
        [Tooltip("Distance into a walking passage over which its floor meets the lighting of an open room.")]
        [Min(0)] public float doorwayFloorBlendLength=1.6f;
        public Shader floorPortalShader;
        public UnityEngine.Rendering.Volume glowVolume;
        [Min(8)] public float pathLength=26;
        [Min(0)] public float platformDockGap=.8f;
        [Min(.1f)] public float platformSpeed=2.2f;
        [Min(.2f)] public float sensorRange=3.5f, sensorLiftSeconds=1.15f;
        public PassagePlatform Platform {get;private set;}
        public Vector3 roomSize=new Vector3(16,8,18);
        [Range(2,24)] public int lampCount=14;
        public float ChargePowerRequired { get; private set; }
        const int ReferenceLampCount=10;
        float LampOutputScale => Mathf.Min(1,(float)ReferenceLampCount/lampCount);
        RoomLightGathering gathering;
        [Tooltip("Shared indoor lighting rule: lamp output from lamp size, room fill from total light. Empty uses Resources/V5/RoomLightStyle.")]
        public RoomLightStyle lightStyle;
        public RoomLightStyle LightStyle=>lightStyle?lightStyle:lightStyle=RoomLightStyle.Default;
        public RoomLightBalance FarRoomFill {get;private set;}
        [Range(0,2)] public float emissionStrength=.35f;
        [Min(.1f)] public float lightFadeDuration=1.5f,doorDuration=1.65f;
        [Range(1,85)] public float openAngle=85f;
        public float doorCollectionDistance=>pathLength*(2f/3f);
        [Range(0,.1f)] public float fogDensity=.018f;
        [Range(0,.05f)] public float corridorFogDensity=.012f;
        [Header("Corridor art trials")]
        public bool pureWhiteCorridor=true;
        public bool ViewBeyondChamber {get;private set;}
        public float CorridorBlend {get;private set;}
        public bool collideLamps=true;
        public ObservableBehaviour movementObservation;
        public FloorImpactSurface floorSurface;
        public FloorDirectedMotion floorMotion;
        internal SentenceStateOutput FarLightOutput, WhiteDoorOutput;
        public SentenceMotionOutput FarRoomMotionOutput {get;internal set;}
        public SentenceMotionOutput WhiteDoorMotionOutput {get;internal set;}
        public bool LampsMoving=>!LampsLit || (FarRoomMotionOutput?.ControlsLamps==true
            ? FarRoomMotionOutput?.HasMotion(SentenceMotion.Light)==true
            : DemonstrationLampMoving(FarRoomMotionOutput,true));
        // Shared by the drifting room and the corridor stars: learning only the verb
        // does not transfer the preset motion to player-owned sentences.
        public bool DemonstrationLampMoving(SentenceMotionOutput motion,bool isOn,int lampSlot=-1,LightSpace space=LightSpace.FarRoom)
        {
            bool approachingWithMove=space==LightSpace.FarRoom && motion?.Introduced!=true &&
                entry && entry.board && entry.board.State!=null && entry.board.State.Knows("move");
            bool demonstration=entry&&entry.board&&entry.board.State!=null&&movementObservation&&
                movementObservation.DemonstratesMotion(entry.board.Catalog,SentenceMotion.Light);
            return motion!=null&&motion.DemonstrationMoving(isOn,demonstration,approachingWithMove,lampSlot);
        }
        [Tooltip("Prototype choice, not a final design restriction.")]
        public bool allowCorridorClosure=true;
        public bool BeyondChamber {get;private set;}
        public bool InSecondRoom {get;private set;}
        public MoveTutorialRoom Tutorial {get;private set;}
        public float GarageStart => Tutorial ? Tutorial.ExitZ + pathLength : pathLength;
        public float GarageExit => GarageStart + RailChargeRoom.Depth;
        // Both walking corridors have the same clear length between wall faces.
        float ApproachOrigin => GarageExit + RoomWallThickness*.5f + chamberBoundary;
        public float RoomStart => ApproachOrigin + pathLength;
        public RailChargeRoom RailRoom {get;private set;}
        public PassageEntranceDoor GarageDoor {get;private set;}
        public PassageEntranceDoor GarageExitDoor {get;private set;}
        public bool InRailRoom {get;private set;}
        public bool InApproach {get;private set;}
        public bool InTutorial {get;private set;}
        public bool InReturnPath {get;private set;}
        public bool InCorridor=>BeyondChamber&&!InSecondRoom&&!InTutorial&&!InRailRoom;
        public CorridorStars ReturnStars=>secondStars;
        public CorridorStars ApproachStars {get;private set;}
        Collider firstPathFloor,approachFloor;
        public CorridorStars ActiveStars=>InApproach?ApproachStars:InReturnPath?secondStars:Stars;
        [SerializeField] CorridorStars firstStars, secondStars;
        public float DoorwayLighting {get;private set;}
        public float RoomBloom {get;private set;}
        public bool DoorOpen {get;private set;}
        HingeState hinge = new HingeState {cycleOpening = true};
        public float DoorProgress
        {
            get => hinge.progress;
            private set { if (hinge.progress == value) return; hinge.progress = value; BoundaryChanged?.Invoke(); }
        }
        public float BoundaryProgress => DoorProgress;
        public bool AllowsConnection => DoorProgress > 0;
        public event System.Action BoundaryChanged;
        public bool LightsOn {get;private set;}
        public bool LampsLit=>Brightness>0;
        public float Brightness {get;private set;}
        public PassageEntranceDoor EntranceDoor {get;private set;}
        public bool LightTransitionEnabled {get;private set;}
        public bool DoorTransitionEnabled {get;private set;}
        public Transform Root {get;private set;}
        public WhiteAscent Ascent {get;private set;}
        public ChargeDoor EndingDoor {get;private set;}
        public Transform Door {get;private set;}
        public IReadOnlyList<DriftingLight> Lamps=>lamps;
        readonly List<DriftingLight> lamps=new List<DriftingLight>();
        Material lampInk;
        Material doorEdge,corridorMaterial,returnEdge,returnMaterial,approachMaterial,approachEdge,doorFilaments;
        WallPassage passage;
        public CorridorStars Stars => firstStars;
        public float CorridorBrightness=>ActiveStars?ActiveStars.Brightness:1;
        public bool CorridorOn=>!ActiveStars||ActiveStars.On;
        public bool CorridorLightTransitionEnabled=>ActiveStars&&ActiveStars.TransitionEnabled;
        public bool CorridorLightChanging=>(firstStars&&firstStars.Changing)||(secondStars&&secondStars.Changing)||(ApproachStars&&ApproachStars.Changing);
        readonly List<Collider> rails=new List<Collider>();
        public bool IsRail(Collider collider)=>rails.Contains(collider);
        internal float WhiteDoorZ => pathLength;
        Transform doorHinge;
        Collider[] doorColliders;
        CharacterController doorPlayer;
        bool ignoringDoorPlayer;

        internal BoxCollider WhiteDoorCollider { get; private set; }

        Color emission;
        Color initialBackground;
        UnityEngine.Rendering.Universal.UniversalAdditionalCameraData cameraData;
        bool initialPostProcessing;
        float pathWidth;
        public float PathWidth=>pathWidth;
        internal const float RoomWallThickness=.30f;
        float chamberBoundary;
        public void Build(Transform entrance,float width,float openingHeight,float wallThickness=.4f,Material openingEdgeMaterial=null)
        {
            Root=new GameObject("Passage and dark room - runtime").transform;Root.SetParent(transform,false);
            Root.SetPositionAndRotation(entrance.position,entrance.rotation);pathWidth=width;
            chamberBoundary=-wallThickness*.5f;
            passage=entrance.GetComponentInParent<WallPassage>();
            initialBackground=entry.player.view.GetComponent<Camera>().backgroundColor;
            cameraData=entry.player.view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            initialPostProcessing=cameraData&&cameraData.renderPostProcessing;
            // The sill supplies the walking surface across the full wall thickness.
            float pathStart=wallThickness*.5f;
            corridorMaterial=new Material(whitePath);
            if(openingEdgeMaterial)doorEdge=new Material(openingEdgeMaterial);
            EndingDoor=Instantiate(Resources.Load<GameObject>("V5/IntroEnding"),Root,false).GetComponent<ChargeDoor>();
            EndingDoor.width=width;
            EndingDoor.height=openingHeight;
            float halfWall=RoomWallThickness*.5f;
            firstPathFloor=BuildPath(pathStart, pathLength-halfWall, openingHeight, corridorMaterial, doorEdge,endsAtHinge:true);
            passage.BindStairBlend(corridorMaterial,wallThickness);
            lampInk=new Material(lampMaterial);emission=lampInk.GetColor("_EmissionColor");
            lampInk.EnableKeyword("_EMISSION");
            lampInk.SetFloat("_EnvironmentReflections",0);lampInk.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            lampInk.SetFloat("_SpecularHighlights",0);lampInk.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            Tutorial = gameObject.AddComponent<MoveTutorialRoom>();
            Tutorial.Build(this, openingHeight,lampInk);
            returnMaterial=new Material(whitePath);
            if(openingEdgeMaterial)returnEdge=new Material(openingEdgeMaterial);
            BuildPath(Tutorial.ExitZ+halfWall, GarageStart+RailChargeRoom.TrackDepth, openingHeight, returnMaterial, returnEdge, true);
            RailRoom=gameObject.AddComponent<RailChargeRoom>();
            RailRoom.Build(this,openingHeight);
            Platform.SetRoomSurface(RailRoom.Surface,returnMaterial);
            approachMaterial=new Material(whitePath);
            if(openingEdgeMaterial) approachEdge=new Material(openingEdgeMaterial);
            approachFloor=BuildPath(GarageExit+halfWall, RoomStart-halfWall, openingHeight,
                approachMaterial,approachEdge,name:"Approach walkway");
            float doorWidth=width,doorHeight=openingHeight;
            float wallDepth=Tutorial.EntranceWall.transform.localScale.z;
            var handledDoor=HandledDoor.Build(Root,new Vector3(0,0,WhiteDoorZ),doorWidth,doorHeight,
                wallDepth,Tutorial.ShellMaterial);
            Door=handledDoor.Leaf;
            doorHinge=handledDoor.Pivot;
            WhiteDoorCollider=Door.GetComponent<BoxCollider>();
            var lockTemplate=Resources.Load<ProgressLock>("V5/WhiteDoorProgressLock");
            if(lockTemplate){var gate=Instantiate(lockTemplate,Door,false);gate.BindBoundary(this);}
            doorColliders = doorHinge.GetComponentsInChildren<Collider>();
            doorPlayer = entry.player.GetComponent<CharacterController>();
            if(openingEdgeMaterial)
            {
                doorFilaments=new Material(doorEdge);
                doorFilaments.SetFloat("_Visibility",0);
                // Keep only narrow flowing outlines, outside the stationary white leaf.
                AddOpenFrame(doorFilaments,WhiteDoorZ,doorHeight,wallDepth,WallPassage.FilamentWidth*.5f);
            }
            float roomStart=RoomStart-halfWall;
            var nearWall=RoomBlock("Door wall",new Vector3(0,roomSize.y*.5f,RoomStart),
                new Vector3(roomSize.x,roomSize.y,RoomWallThickness),Vector3.forward);
            FitDoorWall(nearWall,doorWidth,doorHeight,Vector3.forward,EndingDoor.PocketBorder);
            RoomBlock("Room floor",new Vector3(0,-.15f,(roomStart+RoomStart+roomSize.z)*.5f),new Vector3(roomSize.x,.3f,RoomStart+roomSize.z-roomStart),Vector3.up);
            if(floorSurface)floorSurface.Build(Root.Find("Room floor").GetComponent<Renderer>());
            RoomBlock("Room ceiling",new Vector3(0,roomSize.y+.15f,RoomStart+roomSize.z*.5f),new Vector3(roomSize.x,.3f,roomSize.z),Vector3.down);
            EndingDoor.Build(this);
            Ascent=EndingDoor.GetComponentInChildren<WhiteAscent>();Ascent.Build(this,EndingDoor);
            float farZ=RoomStart+roomSize.z,opening=EndingDoor.MouthWidth,top=EndingDoor.MouthHeight;
            var farWall=RoomBlock("Room far wall",new Vector3(0,roomSize.y*.5f,farZ),
                new Vector3(roomSize.x,roomSize.y,RoomWallThickness),Vector3.back);
            FitDoorWall(farWall,opening,top,Vector3.back,EndingDoor.PocketBorder);
            foreach(float side in new[]{-1f,1f})RoomBlock("Room side wall",new Vector3(side*roomSize.x*.5f,roomSize.y*.5f,RoomStart+roomSize.z*.5f),new Vector3(RoomWallThickness,roomSize.y,roomSize.z),Vector3.left*side);
            if(floorSurface)floorSurface.BuildWalls();
            EndingDoor.BindFloor(Root.Find("Room floor").GetComponent<Renderer>());
            FarRoomFill=RoomLightBalance.Create(Root,"Far room light balance",new Vector3(0,roomSize.y*.5f,RoomStart+roomSize.z*.5f),roomSize,LightStyle);
            gathering=GetComponent<RoomLightGathering>();
            if (!gathering) gathering=gameObject.AddComponent<RoomLightGathering>();
            gathering.journey=this;
            var template=LampPrefabs.Default.driftingCube;
            var lampTemplate=template.GetComponent<LampBody>();
            var tipDown=Quaternion.FromToRotation(Vector3.one.normalized,Vector3.down);
            for(int i=0;i<lampCount;i++)
            {
                float scale=lampTemplate.SampleDiameter();
                var position=new Vector3(Random.Range(-roomSize.x*.4f,roomSize.x*.4f),Random.Range(1,roomSize.y-1),RoomStart+Random.Range(1,roomSize.z-4));
                // The interpolated rigidbody must start at this pose before Awake freezes rotation.
                var motion=Instantiate(template,Root.TransformPoint(position),tipDown,Root);
                var lamp=motion.GetComponent<LampBody>();
                lamp.Place("Drifting light "+i, position, scale, lampInk);
                lamp.glow.range=LightStyle.LampRange(LightStyle.LampIntensity(scale)*LampOutputScale);
                motion.Initialize(this,gathering,i,lamp);
                lamps.Add(motion);
                ChargePowerRequired += motion.ChargePower * ReferenceLampCount / lampCount;
            }
            if(!collideLamps)for(int a=0;a<lamps.Count;a++)for(int b=a+1;b<lamps.Count;b++)Physics.IgnoreCollision(lamps[a].GetComponent<SphereCollider>(),lamps[b].GetComponent<SphereCollider>());
            RefreshCollisionExclusions();
            if(movementObservation)
            {
                movementObservation.members=lamps.ConvertAll(l=>l.GetComponent<SphereCollider>()).ToArray();
                movementObservation.Available=false;
            }
            ApproachStars=Instantiate(firstStars,Root,false);
            ApproachStars.name="Approach corridor stars";
            firstStars.Bind(this, 0, openingHeight, wallThickness, corridorMaterial, doorEdge,LightSpace.FirstPath);
            ApproachStars.Bind(this,ApproachOrigin,openingHeight,wallThickness,approachMaterial,approachEdge,LightSpace.ApproachPath);
            secondStars.Bind(this, Tutorial.ExitZ, openingHeight, RoomWallThickness, returnMaterial, returnEdge,LightSpace.ReturnPath);
            GarageDoor=PassageEntranceDoor.Build(this,"Rail entrance lift",GarageStart,"RailRoomProgressLock",receivesPlatform:true);
            GarageExitDoor=PassageEntranceDoor.Build(this,"Rail exit lift",GarageExit,"ApproachPathProgressLock",RailRoom);
            EntranceDoor=PassageEntranceDoor.Build(this,"Room 3 entrance lift",RoomStart,"RoomEntranceProgressLock");
            BoundaryChanged+=UpdateFirstFloorBlend;
            GarageExitDoor.BoundaryChanged+=UpdateApproachFloorBlend;
            EntranceDoor.BoundaryChanged+=UpdateApproachFloorBlend;
            UpdateFirstFloorBlend();
            UpdateApproachFloorBlend();
            AddOpenFrame(returnEdge,GarageStart,openingHeight);
            AddOpenFrame(approachEdge,GarageExit,openingHeight);
            AddOpenFrame(approachEdge,RoomStart,openingHeight);
            ApplyLight();
            SentenceSceneBindings.BindIntro(entry);
        }
        internal float FirstPathLight=>corridorMaterial ? corridorMaterial.GetFloat("_CorridorLight") : 1;
        void UpdateFirstFloorBlend()=>SetFloorBlend(corridorMaterial,firstPathFloor,0,DoorProgress,
            Mathf.Max(RoomWallThickness,-2*chamberBoundary));
        void UpdateApproachFloorBlend()=>SetFloorBlend(approachMaterial,approachFloor,GarageExitDoor.BoundaryProgress,EntranceDoor.BoundaryProgress);

        void SetFloorBlend(Material material,Collider floor,float startOpen,float endOpen,float sampleDepth=RoomWallThickness)
        {
            material.SetVector("_PassageFloorBlend",new Vector4(startOpen*doorwayFloorBlendLength,
                endOpen*doorwayFloorBlendLength,floor.transform.localScale.z,sampleDepth));
        }

        // Follow the two wall faces around the jambs and lintel. The rails pass through the open bottom.
        void AddOpenFrame(Material edge,float wallZ,float height,float wallDepth=RoomWallThickness,float sideInset=0)
        {
            if(!edge)return;
            float faceOffset=wallDepth*.5f+.01f;
            foreach(float z in new[]{wallZ-faceOffset,wallZ+faceOffset})
                WallPassage.AddOpenFrameFace(Root,edge,z,pathWidth,height,sideInset);
        }

        Collider BuildPath(float pathStart,float roomStart,float h,Material pathMaterial,Material edge,bool movingFloor=false,string name="White path",bool endsAtHinge=false)
        {
            float centre=(pathStart+roomStart)*.5f, length=roomStart-pathStart;
            const float deckSideClearance=.005f, railSurfaceOffset=.003f;
            float surfaceWidth=movingFloor ? pathWidth-2*deckSideClearance : pathWidth;
            float inset=Mathf.Min(length*.5f,surfaceWidth*.5f+platformDockGap);
            const float thickness=.30f;
            float pathY=(movingFloor ? .5f : -.5f)*thickness;
            var path=Block(movingFloor?"Rail platform":name,new Vector3(0,pathY,movingFloor?pathStart+inset:centre),
                new Vector3(surfaceWidth,thickness,movingFloor?surfaceWidth:length),pathMaterial);
            if(movingFloor)
            {
                Platform=path.gameObject.AddComponent<PassagePlatform>();
                float stopInset=Mathf.Min(length*.5f,pathWidth*.5f);
                Platform.Bind(this,pathStart+stopInset,roomStart-stopInset);
            }
            var pathSurface=new MaterialPropertyBlock();pathSurface.SetFloat("_FrontWhite",0);
            if(!movingFloor)pathSurface.SetFloat("_PlayableFloor",1);
            if(endsAtHinge)pathSurface.SetVector("_HandledDoorFloor",new Vector4(.5f,0,0,0));
            pathSurface.SetColor("_ShadeColor",new Color(.42f,.42f,.42f,1));
            pathSurface.SetFloat("_CorridorPureWhite",pureWhiteCorridor?1:0);path.SetPropertyBlock(pathSurface);
            var enclosure=Instantiate(Resources.Load<PassageEnclosure>("V5/PassageEnclosure"),Root,false);
            enclosure.Fit(centre,length,pathWidth,movingFloor,blackSurround,rails);
            var floor=path.GetComponent<Collider>();
            if(!edge)return floor;
            if(movingFloor)
            {
                AddOpenFrame(edge,Tutorial.ExitZ,h);
                var lip=WallPassage.CreateFilament(Root,edge,"Rail sill edge",
                    new Vector3(0,railSurfaceOffset,pathStart),pathWidth);
                lip.transform.localRotation=Quaternion.Euler(90,90,0);
            }
            // Lift the rail ink off both the bank and the passing deck to avoid coplanar fragments.
            foreach(float edgeHeight in movingFloor ? new[]{railSurfaceOffset,thickness+railSurfaceOffset} : new[]{.012f})
            {
                foreach(float x in new[]{-pathWidth*.5f,pathWidth*.5f})
                {
                    var line=WallPassage.CreateFilament(Root,edge,"Path edge",new Vector3(x,edgeHeight,(pathStart+roomStart)*.5f),roomStart-pathStart);
                    line.transform.localRotation=Quaternion.Euler(90,0,0);
                }
                if(movingFloor)
                {
                    var end=WallPassage.CreateFilament(Root,edge,"Rail end edge",new Vector3(0,edgeHeight,roomStart),pathWidth);
                    end.transform.localRotation=Quaternion.Euler(90,90,0);
                }
            }
            return floor;
        }
        void FixedUpdate()
        {
            if (!Root || !Root.gameObject.activeInHierarchy || !gathering) return;
            var output = FarRoomMotionOutput;
            bool drift = output?.HasMotion(SentenceMotion.Light) == true;
            bool toFloor = floorMotion && floorMotion.Active;
            var gather = gathering.Motion;
            bool free = LampsMoving;
            // A lamp that falls through the floor can remove itself during this step.
            for (int i = lamps.Count - 1; i >= 0; i--)
                if (lamps[i].isActiveAndEnabled) lamps[i].Step(drift, free, toFloor, gather);
        }

        public void RemoveLamp(DriftingLight lamp)
        {
            lamps.Remove(lamp);
            if(movementObservation)movementObservation.members=lamps.ConvertAll(l=>l.GetComponent<SphereCollider>()).ToArray();
        }
        public void RefreshCollisionExclusions()
        {
            var player=entry.player.GetComponent<CharacterController>();
            foreach(var lamp in lamps)Physics.IgnoreCollision(lamp.GetComponent<SphereCollider>(),player,true);
            if (ignoringDoorPlayer) SetDoorPlayerCollision(true);
        }
        internal Renderer Block(string name,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(Root,false);go.transform.localPosition=position;go.transform.localScale=size;
            var r=go.GetComponent<Renderer>();r.sharedMaterial=material;return r;
        }
        readonly List<Mesh> doorWallMeshes=new List<Mesh>();
        internal void FitDoorWall(Renderer wall,float width,float height,Vector3 inward,float frameBorder=0,bool lined=false)
        {
            doorWallMeshes.Add(OpeningWallMesh.Fit(wall,width,height,inward==Vector3.forward,frameBorder,lined));
        }
        internal Renderer RoomBlock(string name,Vector3 p,Vector3 size,Vector3 inward)
        {
            var surface=Block(name,p,size,roomMaterial);
            surface.gameObject.layer=29;
            var properties=new MaterialPropertyBlock();
            properties.SetVector("_RoomShellInward",inward);
            surface.SetPropertyBlock(properties);
            return surface;
        }
        public void OpenDoor()=>SetDoor(true);
        public void SetDoor(bool value){DoorOpen=value;DoorTransitionEnabled=true;}
        public void HoldDoor()=>DoorTransitionEnabled=false;
        WhiteDoorState whiteDoor;
        // The white door between corridor and tutorial room, as commanded by on/off door.
        public ISwitchableDoor WhiteDoor => whiteDoor ??= new WhiteDoorState(this);
        // The hinge borders these two spaces. Opening it also unlocks the rail corridor beyond the tutorial.
        public LightSpace WhiteDoorSpaces => LightSpace.FirstPath | LightSpace.SphereRoom;
        sealed class WhiteDoorState : ISwitchableDoor, ISentenceOutputState<HingeState>
        {
            readonly PassageJourney journey;
            public HingeState CaptureState() => journey.hinge;
            public bool TryRestoreState(HingeState state)
            {
                if (!journey.doorHinge || !journey.doorPlayer || !(state.progress >= 0 && state.progress <= 1)) return false;
                if (state.progress < journey.DoorProgress && journey.PlayerBlocksSwing(journey.SwingAngle(state.progress))) return false;
                journey.hinge.cycleOpening = state.cycleOpening;
                journey.ApplyDoorProgress(state.progress);
                Physics.SyncTransforms();
                if (journey.ignoringDoorPlayer && !journey.DoorOverlapsPlayer()) journey.SetDoorPlayerCollision(false);
                return true;
            }
            public WhiteDoorState(PassageJourney owner) { journey=owner; }
            public bool WouldChange(bool open) => open ? journey.DoorProgress<.999f : journey.DoorProgress>.001f;
            public void SetOpen(bool open) => journey.SetDoor(open);
            public void Hold() => journey.HoldDoor();
            public void Release() => journey.HoldDoor();
        }
        // Motion-sentence targets per space; each object keeps its own motion presentation.
        MotionTarget whiteDoorMotion, corridorMotion, farRoomMotion;
        public ISentenceMovable WhiteDoorMotion => whiteDoorMotion ??= new MotionTarget(s => s==SentenceMotion.Door && CanCycleDoor);
        public ISentenceMovable CorridorMotion => corridorMotion ??= new MotionTarget(s => s==SentenceMotion.Light && CorridorBrightness>0);
        public ISentenceMovable FarRoomMotion => farRoomMotion ??= new MotionTarget(FarRoomCanMove);
        bool FarRoomCanMove(SentenceMotion s)
        {
            if (s == SentenceMotion.Light) return Brightness>0 && Lamps.Count>0;
            if (s == SentenceMotion.LightToDoor || s == SentenceMotion.LightToLight)
                return TryGetComponent<RoomLightGathering>(out var gathering) && gathering.CanMove(s);
            return s == SentenceMotion.LightToFloor && Brightness>0 && floorMotion &&
                System.Linq.Enumerable.Any(Lamps, lamp => !floorMotion.IsArrived(lamp));
        }
        sealed class MotionTarget : ISentenceMovable
        {
            readonly System.Func<SentenceMotion,bool> canMove;
            public MotionTarget(System.Func<SentenceMotion,bool> test) { canMove=test; }
            public bool CanMove(SentenceMotion motion) => canMove(motion);
        }
        // "light light" targets per space; the lamps read SentenceRuntime.LampMultiplier themselves.
        BrightenTarget corridorGlow, farRoomGlow;
        public IBrightenableLight CorridorGlow => corridorGlow ??= new BrightenTarget(() => CorridorBrightness>0);
        public IBrightenableLight FarRoomGlow => farRoomGlow ??= new BrightenTarget(() => Brightness>0);
        sealed class BrightenTarget : IBrightenableLight
        {
            readonly System.Func<bool> lit;
            public BrightenTarget(System.Func<bool> test) { lit=test; }
            public bool Lit => lit();
        }
        [System.Flags]
        public enum LightSpace { Chamber=1, FirstPath=2, SphereRoom=4, ReturnPath=8, FarRoom=16, All=Chamber|FirstPath|SphereRoom|ReturnPath|FarRoom|Ascent|RailRoom|ApproachPath, Outdoor=32, Gallery=64, Garden=128, Vitruvian=256, Ascent=512, ChapterLesson=1024, RailRoom=2048, ApproachPath=4096 }

        public LightSpace PlayerSpace {
            get {
                var outdoor=entry.outdoor;
                if(outdoor && outdoor.InLesson)return LightSpace.ChapterLesson;
                if(outdoor && outdoor.InChapter)return outdoor.CurrentRoom.Space;
                if(outdoor && outdoor.IsOutside)return LightSpace.Outdoor;
                if(!BeyondChamber || entry.portableClosure && entry.portableClosure.Isolated)return LightSpace.Chamber;
                if(EndingDoor && Root && EndingDoor.OnStairSide(Root.InverseTransformPoint(entry.player.transform.position)))return LightSpace.Ascent;
                if(InSecondRoom)return LightSpace.FarRoom;
                if(InTutorial)return LightSpace.SphereRoom;
                if(InRailRoom)return LightSpace.RailRoom;
                if(InApproach)return LightSpace.ApproachPath;
                return InReturnPath?LightSpace.ReturnPath:LightSpace.FirstPath;
            }
        }

        public LightSpace ChapterSpaces=>entry.outdoor && entry.outdoor.InLesson?LightSpace.ChapterLesson:
            entry.outdoor && entry.outdoor.IsOutside?LightSpace.Outdoor:
            entry.outdoor && entry.outdoor.InChapter?LightSpace.Gallery|LightSpace.Garden|LightSpace.Vitruvian:LightSpace.All;
        public SentenceScopePool ScopePool { get; } = new SentenceScopePool();
        public SentenceSpaceSet SentenceRegion()
        {
            var catalog = SentenceSpaceCatalog.Default;
            var chapter = catalog.FromLegacy(ChapterSpaces);
            return ScopePool.Resolve(chapter, catalog.FromLegacy(PlayerSpace), MembraneDoor.Region(entry.player.transform.position, chapter));
        }
        public LightSpace SentenceScope()=>SentenceSpaceCatalog.Default.ToLegacy(SentenceRegion());
        public LightSpace ConnectedLights()=>SentenceScope();

        // Switchable light sources by space, in a fixed order. A new light source joins here.
        public IEnumerable<ISwitchableLight> Lights(LightSpace scope)
        {
            if ((scope & LightSpace.Chamber)!=0 && entry.chamberLight) yield return entry.chamberLight;
            if ((scope & LightSpace.FirstPath)!=0 && firstStars) yield return firstStars;
            if ((scope & LightSpace.SphereRoom)!=0 && Tutorial) yield return Tutorial;
            if ((scope & LightSpace.ReturnPath)!=0 && secondStars) yield return secondStars;
            if ((scope & LightSpace.ApproachPath)!=0 && ApproachStars) yield return ApproachStars;
            if ((scope & LightSpace.RailRoom)!=0 && RailRoom) yield return RailRoom;
            if ((scope & LightSpace.FarRoom)!=0) yield return FarRoom;
            if ((scope & LightSpace.Ascent)!=0 && Ascent && Ascent.Stars)yield return Ascent.Stars;
        }
        FarRoomLights farRoom;
        public ISwitchableLight FarRoom => farRoom ??= new FarRoomLights(this);
        sealed class FarRoomLights : ISwitchableLight, ISentenceOutputState<EmissionState>
        {
            readonly PassageJourney journey;
            public EmissionState CaptureState() => new EmissionState(journey.Brightness);
            public bool TryRestoreState(EmissionState state)
            {
                if (!state.Valid || !journey.lampInk) return false;
                journey.Brightness = state.brightness;
                journey.ApplyLight();
                return true;
            }
            public FarRoomLights(PassageJourney owner) { journey=owner; }
            public bool WouldChange(bool on) => Mathf.Abs(journey.Brightness-(on?1:0))>.001f;
            public bool Settling(bool on) => journey.Brightness!=(on?1:0);
            public void SetOn(bool on)
            {
                journey.LightsOn=on;
                journey.LightTransitionEnabled=true;
            }
            public void Hold() { journey.LightTransitionEnabled=false; }
        }

        public bool LightWouldChange(LightSpace scope,bool on)
        {
            foreach (var light in Lights(scope)) if (light.Settling(on)) return true;
            return false;
        }

        public void SetLights(bool value)=>SetLights(value,ConnectedLights());
        public void SetLights(bool value,LightSpace scope)
        {
            foreach (var light in Lights(scope)) light.SetOn(value);
        }
        public void HoldLights()
        {
            foreach (var light in Lights(LightSpace.All & ~LightSpace.Chamber)) light.Hold();
        }
        internal LightSpace FloorSpace(Collider target)
        {
            if(!target)return 0;
            if(Platform && target==Platform.Deck)return PassagePlatform.ControlSpaces;
            if(target==firstPathFloor)return LightSpace.FirstPath;
            if(target==approachFloor)return LightSpace.ApproachPath;
            if(RailRoom && RailRoom.IsFloor(target))return LightSpace.RailRoom;
            if(Tutorial && Tutorial.IsFloor(target))return LightSpace.SphereRoom;
            if(floorSurface && floorSurface.Owns(target))return LightSpace.FarRoom;
            if(passage && passage.IsStep(target))return LightSpace.Chamber;
            if(EndingDoor && EndingDoor.IsDoorwayFloor(target) || Ascent && Ascent.IsFloor(target))return LightSpace.Ascent;
            return 0;
        }
        public string WordAt(Collider target,float distance)
        {
            if(target.GetComponentInParent<PassageEntranceDoor>() && distance<=doorCollectionDistance)
                return "door";
            if(EndingDoor && target.transform.IsChildOf(EndingDoor.transform) && distance<=doorCollectionDistance && EndingDoor.Owns(target))return "door";
            if(RailRoom && RailRoom.IsLit(target))return "light";
            if(InTutorial&&Tutorial.IsLit(target))return "light";
            if(target.transform.IsChildOf(doorHinge.parent)&&distance<=doorCollectionDistance)
                return "door";
            if(Platform && target==Platform.Deck && distance<=7)return "floor";
            if(entry.board.State.Knows("floor") && FloorSpace(target)!=0)return "floor";
            if(InSecondRoom&&LampsLit&&target.GetComponent<DriftingLight>())return "light";
            return null;
        }
        void Update()
        {
            if(!Root)return;
            if(!entry.portableClosure||!entry.portableClosure.Isolated)
            {
                var p=Root.InverseTransformPoint(entry.player.transform.position);
                BeyondChamber=p.z>chamberBoundary&&(p.z<RoomStart+roomSize.z+1 || EndingDoor && EndingDoor.OnStairSide(p))&&Mathf.Abs(p.x)<(p.z>=pathLength&&p.z<=Tutorial.ExitZ?Tutorial.HalfWidth:roomSize.x*.5f)+1;
                InSecondRoom=BeyondChamber&&p.z>=RoomStart;
                InRailRoom=BeyondChamber&&p.z>=GarageStart&&p.z<GarageExit;
                InApproach=BeyondChamber&&p.z>=GarageExit&&p.z<RoomStart;
                if(InSecondRoom)FarRoomMotionOutput?.Introduce(entry.board.State.Knows("move"));
                InTutorial=BeyondChamber&&p.z>pathLength+.15f&&p.z<Tutorial.ExitZ;
                InReturnPath=InCorridor&&!InApproach&&p.z>=Tutorial.ExitZ;
            }

            float viewZ=Root.InverseTransformPoint(entry.player.view.position).z;
            ViewBeyondChamber=BeyondChamber&&viewZ>chamberBoundary;
            CorridorBlend=ViewBeyondChamber?Mathf.SmoothStep(0,1,Mathf.InverseLerp(chamberBoundary,chamberBoundary+2,viewZ)):0;
            float viewDepth=viewZ-RoomStart;
            // The far room is visible along the whole second corridor, so its glow and fog build up over that walk.
            DoorwayLighting=BeyondChamber?Mathf.SmoothStep(0,1,Mathf.InverseLerp(GarageExit-RoomStart,2,viewDepth)):0;
            if(InApproach)DoorwayLighting*=EntranceDoor?Mathf.SmoothStep(0,1,EntranceDoor.Progress):0;
            UpdateDoorSwing();
            if(LightTransitionEnabled)Brightness=RoomLighting.AdvanceLevel(Brightness,LightsOn?1:0,Time.unscaledDeltaTime/Mathf.Max(.01f,lightFadeDuration),FarLightOutput?.FinishFraction??0);ApplyLight();
            if(movementObservation)movementObservation.Available=InSecondRoom&&!entry.sentenceRuntime.MotionFrozen&&LampsMoving&&(!entry.portableClosure||!entry.portableClosure.Isolated);
            float sphereRoomBloom = InTutorial ? 1 : 0;
            if (InCorridor)
                sphereRoomBloom=InReturnPath ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(Tutorial.ExitZ+2,Tutorial.ExitZ,viewZ))
                    : InApproach ? 0 : DoorProgress; // seen through the open door, the sphere room keeps its in-room glow
            // Keep the spheres' halos visible while limiting overlap through the open entrance.
            RoomBloom=Mathf.MoveTowards(RoomBloom,InRailRoom ? 1 : Mathf.Max(.8f*sphereRoomBloom,DoorwayLighting),Time.unscaledDeltaTime/.8f);
            if(glowVolume){
                float niche=InSecondRoom && EndingDoor?EndingDoor.NicheBloomWeight(entry.player.view):1;
                if(InRailRoom)niche=Mathf.Min(GarageDoor.BloomWeight(entry.player.view),GarageExitDoor.BloomWeight(entry.player.view));
                glowVolume.weight=Mathf.MoveTowards(glowVolume.weight,entry.portableClosure&&entry.portableClosure.Isolated?0:RoomBloom*niche,Time.unscaledDeltaTime/.8f);
            }
            entry.player.view.GetComponent<Camera>().backgroundColor=ViewBeyondChamber?Color.black:initialBackground;
            if(cameraData)cameraData.renderPostProcessing=initialPostProcessing;
        }
        float SwingAngle(float progress)=>openAngle*Mathf.SmoothStep(0,1,progress);
        public bool CanCycleDoor => Door && (!entry.outdoor || !entry.outdoor.IsOutside && !entry.outdoor.InChapter)
            && (!entry.portableClosure || !entry.portableClosure.Isolated);

        void UpdateDoorSwing()
        {
            bool cycling = !DoorTransitionEnabled && CanCycleDoor && WhiteDoorMotionOutput?.HasMotion(SentenceMotion.Door) == true;
            if (cycling && Time.deltaTime>0) DoorOpen = hinge.CycleTarget();
            float target = DoorOpen ? 1 : 0;
            float next = DoorTransitionEnabled || cycling
                ? SentenceStateOutput.Advance(DoorProgress,target,Time.deltaTime/Mathf.Max(.01f,doorDuration),WhiteDoorOutput)
                : DoorProgress;
            bool opening = next > DoorProgress;
            if(opening)Tutorial.MotionOutput?.Introduce(entry.board.State.Knows("move"));
            if (opening || next < DoorProgress && !PlayerBlocksSwing(SwingAngle(next)))
                ApplyDoorProgress(next);
            if (DoorProgress == target) DoorTransitionEnabled = false;
            if (!opening && ignoringDoorPlayer && !DoorOverlapsPlayer()) SetDoorPlayerCollision(false);
        }

        void ApplyDoorProgress(float next)
        {
            if (next == DoorProgress) return;
            if (next > DoorProgress && !ignoringDoorPlayer) SetDoorPlayerCollision(true);
            doorHinge.localRotation = Quaternion.Euler(0, SwingAngle(next), 0);
            if (doorFilaments) doorFilaments.SetFloat("_Visibility",Mathf.SmoothStep(0,1,next));
            DoorProgress = next;
        }

        void SetDoorPlayerCollision(bool ignore)
        {
            foreach (var part in doorColliders) Physics.IgnoreCollision(part, doorPlayer, ignore);
            ignoringDoorPlayer = ignore;
        }

        bool DoorOverlapsPlayer()
        {
            foreach (var part in doorColliders)
                if (Physics.ComputePenetration(part, part.transform.position, part.transform.rotation,
                    doorPlayer, doorPlayer.transform.position, doorPlayer.transform.rotation, out _, out _)) return true;
            return false;
        }

        bool PlayerBlocksSwing(float nextAngle)
        {
            var motor=entry.player.GetComponent<CharacterController>();
            Vector3 centre=doorHinge.parent.InverseTransformPoint(motor.bounds.center)-doorHinge.localPosition;
            if(Mathf.Abs(centre.y-Door.localPosition.y)>(motor.height+Door.localScale.y)*.5f)return false;
            float padding=motor.radius+.16f;
            float halfDepth=Door.localScale.z*.5f;
            float minX=Door.localPosition.x-Door.localScale.x*.5f, maxX=minX+Door.localScale.x;
            if(Mathf.Abs(centre.z)<padding && centre.x>=minX-padding && centre.x<=maxX+padding)return true;
            float currentAngle=SwingAngle(DoorProgress);
            float midAngle=(currentAngle+nextAngle)*.5f;
            float bearing=Mathf.Atan2(-centre.z,centre.x)*Mathf.Rad2Deg;
            float angle=Mathf.Clamp(midAngle+Mathf.DeltaAngle(midAngle,bearing),Mathf.Min(currentAngle,nextAngle),Mathf.Max(currentAngle,nextAngle));
            Vector3 local=Quaternion.Euler(0,-angle,0)*centre;
            float x=Mathf.Clamp(local.x,minX,maxX);
            float z=Mathf.Clamp(local.z,-halfDepth,halfDepth);
            if (new Vector2(local.x-x,local.z-z).sqrMagnitude<padding*padding) return true;

            // Handles project beyond the slab. Check both at the proposed closing angle.
            var turn = Quaternion.AngleAxis(nextAngle-currentAngle,doorHinge.up);
            foreach (var part in doorColliders)
            {
                if (!(part is SphereCollider)) continue;
                var knob = part.transform;
                var nextPosition = doorHinge.position + turn * (knob.position - doorHinge.position);
                if (Physics.ComputePenetration(part,nextPosition,turn * knob.rotation,
                    motor,motor.transform.position,motor.transform.rotation,out _,out _)) return true;
            }
            return false;
        }
        void ApplyLight()
        {
            if(!lampInk)return;
            float amount=Mathf.SmoothStep(0,1,Brightness);
            float boosted=amount*(entry.sentenceRuntime?entry.sentenceRuntime.LampBoost(LightSpace.FarRoom):1);
            lampInk.SetColor("_BaseColor",Color.Lerp(new Color(.12f,.12f,.12f),Color.white,amount));
            lampInk.SetColor("_EmissionColor",emission*(boosted*emissionStrength));
            foreach(var l in lamps)l.glow.intensity=LightStyle.LampIntensity(l.transform.localScale.x)*boosted*LampOutputScale;
        }
        public Vector3 ConstrainMovement(Vector3 position,Vector3 motion)
        {
            if(!Root||!InCorridor||InReturnPath)return motion;
            var p=Root.InverseTransformPoint(position);var delta=Root.InverseTransformDirection(motion);
            // Restrict horizontal travel to the path, retaining vertical motion for the entry jump.
            var desired=p+delta;desired.x=Mathf.Clamp(desired.x,-pathWidth*.5f+.3f,pathWidth*.5f-.3f);
            return Root.TransformVector(desired-p);
        }
        void OnDestroy(){foreach(var mesh in doorWallMeshes)Destroy(mesh);if(doorFilaments)Destroy(doorFilaments);if(approachMaterial)Destroy(approachMaterial);if(approachEdge)Destroy(approachEdge);if(returnMaterial)Destroy(returnMaterial);if(returnEdge)Destroy(returnEdge);if(corridorMaterial)Destroy(corridorMaterial);if(lampInk)Destroy(lampInk);if(doorEdge)Destroy(doorEdge);}
    }
}
