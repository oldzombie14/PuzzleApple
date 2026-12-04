using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using PuzzleApple.V5.Cognition;
using PuzzleApple.V5.Playground;
using LessonMirror = PuzzleApple.V5.Dependencies.PlanarMirror;
using UnityEngine.Rendering;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    public sealed class ChapterLesson : MonoBehaviour, ISwitchableLight, IMirrorSentenceTarget, IProgressBoundary
    {
        [Header("Charge door")]
        [Min(1)] public int threshold = 4;
        [Min(0)] public int lampPoints = 1, createdLampPoints = 1, reflectionPoints = 1, doorPoints = 2, floorPoints = 1;
        [Range(0,1)] public float sensingDepthFraction = .42f;
        [Min(6)] public float chamberSize=8.4f;
        internal float HalfSize=>chamberSize*.5f;
        [Range(0,1)] public float doorDiffuseFill = .85f;
        [Header("Lesson surfaces")]
        public Material panelMaterial, mirrorMaterial, mirrorFrameMaterial, doorSlabMaterial;
        public GameObject mirrorModel;
        public ObservationLesson mirrorLesson;
        public StarLift lift;
        public OpeningLightField Field { get; private set; }
        public WorldDropRegion Region { get; private set; }
        public Collider Ground { get; private set; }
        public bool InStarfield {
            get {
                if(!entry)return false;
                var p=transform.InverseTransformPoint(entry.player.transform.position);
                return p.x>HalfSize+ChargeDoor.WallHalfDepth || p.x< -HalfSize-.1f || Mathf.Abs(p.z)>HalfSize+.1f || p.y<-.3f || p.y>chamberSize;
            }
        }
        public bool DoorLit => entry.sentenceRuntime.HasEffect(CognitionSignal.IlluminateDoor, Spaces);
        public float StarBrightness => lift.Brightness;
        public float LocalBrightness => InStarfield ? StarBrightness : source.Brightness;
        public bool TransferringMirror { get; private set; }
        DoorChargeMeter meter;
        public float Energy => meter ? meter.Supply : 0;
        public float Charge => meter ? meter.Charge : 0;
        public float Openness { get; private set; }
        public float BoundaryProgress => Openness;
        public bool AllowsConnection => Openness > 0;
        public event System.Action BoundaryChanged;
        public const Space LessonSpace = Space.ChapterLesson;
        internal const Space Spaces = LessonSpace | Space.Starfield;
        WorldEntry entry;
        OpeningLight source;
        Transform room, anchor, doorway;
        Renderer twin, leaf;
        BoxCollider mirrorPortal;
        Vector2 mirrorVelocity;
        Mesh wallMesh;
        ChargeDoorAppearance doorAppearance;
        Transform originalMirror, reflectedMirror;
        Material frameFinish, fadingFrame;
        float DoorWidth=>entry.journey.EndingDoor.width;
        float DoorHeight=>entry.journey.EndingDoor.height;
        Renderer reflectedFrame;
        Material ink;
        MaterialPropertyBlock props;
        float mirrorOpacity = 1, doorGlow;
        readonly Dictionary<OpeningLight, Reflection> reflections = new Dictionary<OpeningLight, Reflection>();
        readonly List<OpeningLight> expired = new List<OpeningLight>();
        sealed class Reflection
        {
            public Renderer surface;
            public Light glow;
            public float opacity;
        }
        bool Effect(CognitionSignal signal) => entry.sentenceRuntime.HasEffect(signal, LessonSpace);
        internal IEnumerator PrepareScenery(WorldEntry owner)
        {
            ink = new Material(Resources.Load<Shader>("V5/LessonInk"));
            yield return lift.PrepareStars(owner, ink);
        }

        internal IEnumerator Prepare(PlaygroundPassage passage)
        {
            if (entry) yield break;
            entry = passage.entry;
            props = new MaterialPropertyBlock();
            BuildRoom();
            yield return null;
            BuildLights();
            BindEffects();
            lift.Build(this, passage);
        }

        internal void Enter()
        {
            var landing=transform.InverseTransformPoint(originalMirror.position+originalMirror.forward*.72f);
            landing.y=.08f;
            entry.player.Teleport(transform.TransformPoint(landing),originalMirror.rotation);
            var lighting = FindFirstObjectByType<RoomLighting>(FindObjectsInactive.Include);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = lighting ? lighting.closedAmbient : Color.black;
            RenderSettings.fog = false;
            Physics.SyncTransforms();
        }
        internal static Renderer Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Collider>().enabled = solid;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
        internal static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }
        internal static void Tint(Renderer r, MaterialPropertyBlock block, Color color)
        {
            block.Clear();
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
        }
        void BuildRoom()
        {
            room = Child(transform, "Mirror chamber", Vector3.zero);
            // Match the six inner faces at their exact corners so the standard folding
            // panel shader can identify the creases, including around the cut wall.
            Ground = Block(room,"Box floor",new Vector3(0,-.1f,0),new Vector3(chamberSize,.2f,chamberSize),panelMaterial).GetComponent<Collider>();
            ((BoxCollider)Ground).size=new Vector3(1+.2f/chamberSize,1,1+.2f/chamberSize);
            Block(room,"Ceiling",new Vector3(0,chamberSize+.1f,0),new Vector3(chamberSize,.2f,chamberSize),panelMaterial);
            foreach (int sign in new[]{-1,1})
                Block(room,"Mirror wall",new Vector3(0,HalfSize,sign*(HalfSize+.1f)),new Vector3(chamberSize,chamberSize,.2f),panelMaterial);
            Block(room,"Left wall",new Vector3(-HalfSize-.1f,HalfSize,0),new Vector3(.2f,chamberSize,chamberSize),panelMaterial);
            var wall=Block(room,"Door wall",new Vector3(HalfSize+ChargeDoor.WallHalfDepth,HalfSize,0),
                new Vector3(chamberSize,chamberSize,2*ChargeDoor.WallHalfDepth),panelMaterial);
            wall.transform.localRotation=Quaternion.Euler(0,90,0);
            wallMesh=OpeningWallMesh.Fit(wall,DoorWidth,DoorHeight,false,entry.journey.EndingDoor.PocketBorder);
            var chapterOne = entry.room.GetComponent<FoldingInterior>();
            var folding = room.gameObject.AddComponent<FoldingInterior>();
            folding.darkLevel=chapterOne.darkLevel;folding.coreBrightness=chapterOne.coreBrightness;
            folding.edgeWidthPixels=chapterOne.edgeWidthPixels;folding.closedLightingBlend=chapterOne.closedLightingBlend;
            props.SetFloat("_BlackExterior",1);
            folding.surfaces=room.GetComponentsInChildren<Renderer>().Select(surface=>{
                var p=surface.transform.localPosition;
                Vector3 normal=p.y<0?Vector3.up:p.y>chamberSize?Vector3.down:Mathf.Abs(p.x)>HalfSize?
                    Vector3.left*Mathf.Sign(p.x):Vector3.back*Mathf.Sign(p.z);
                surface.sharedMaterial=chapterOne.surfaces[0].renderer.sharedMaterial;
                surface.SetPropertyBlock(props);
                return new FoldingInterior.Surface{renderer=surface,inwardNormal=surface==wall?Vector3.back:normal,preserveMeshDepth=true};
            }).ToArray();
            folding.Apply();
            var floor=Ground.GetComponent<Renderer>();
            var sill=Block(room,"Door threshold",new Vector3(HalfSize+ChargeDoor.WallHalfDepth-.05f,-.1f,0),new Vector3(2*ChargeDoor.WallHalfDepth-.1f,.2f,DoorWidth),floor.sharedMaterial,false);
            floor.GetPropertyBlock(props);
            props.SetVector("_ContactSeams",Vector4.zero);
            sill.SetPropertyBlock(props);
            void MarkAxis(Vector3 position, Vector3 size, bool onFloor = false)
            {
                var line = Block(room, "Symmetry line", position, size, ink, false);
                props.Clear();
                props.SetFloat("_SymmetrySurface", onFloor ? 2 : 1);
                line.SetPropertyBlock(props);
            }
            // Leave the door opening clear of the wall's symmetry mark.
            float headerBase=DoorHeight+entry.journey.EndingDoor.railGap+ChargeDoor.RailWidth;
            foreach (int sign in new[]{-1, 1})
            {
                float bottom = sign > 0 ? headerBase : 0;
                MarkAxis(new Vector3(sign*(HalfSize-.008f), HalfSize+bottom*.5f, 0),
                    new Vector3(.012f, chamberSize-bottom, MirrorStructure.AxisWidth));
                MarkAxis(new Vector3(0, HalfSize+sign*(HalfSize-.008f), 0),
                    new Vector3(chamberSize, .012f, MirrorStructure.AxisWidth), onFloor: sign < 0);
            }
            frameFinish=new Material(mirrorFrameMaterial);
            frameFinish.EnableKeyword("_EMISSION");
            frameFinish.SetColor("_BaseColor",Color.white);
            frameFinish.SetColor("_EmissionColor",Color.white*.72f);
            fadingFrame=new Material(frameFinish){shader=Resources.Load<Shader>("V5/FoldingMirror")};
            fadingFrame.SetFloat("_PanelOpacity",1);
            fadingFrame.SetFloat("_PreserveMeshDepth",1);
            originalMirror=MakeMirror("Original mirror",1,out _,out _);
            mirrorPortal=originalMirror.GetComponent<BoxCollider>();
            reflectedMirror=MakeMirror("Reflected mirror",-1,out twin,out reflectedFrame);
            doorway=Child(room,"Charge door",new Vector3(HalfSize+ChargeDoor.WallHalfDepth,0,0));
            doorway.localRotation=Quaternion.Euler(0,90,0);
            doorAppearance=new ChargeDoorAppearance(doorway,entry.journey,"Charge door slab",entry.journey.LightStyle.LampIntensity(.25f),doorSlabMaterial);
            leaf=doorAppearance.Slab;
            meter=doorway.gameObject.AddComponent<DoorChargeMeter>();
            meter.fullPoints=threshold;
            DoorPowerSource.Create(leaf,meter,doorPoints,()=>doorGlow);
            DoorPowerSource.Create(Ground,meter,floorPoints,()=>entry.sentenceRuntime.FloorLightLevel(LessonSpace));
            doorAppearance.Draw(0,0,1,false);
            anchor=Child(room,"Lamp gathering point",new Vector3(HalfSize-.85f,1.45f,0));
            RoomLightBalance.Create(room,"Box diffuse fill",new Vector3(0,HalfSize,0),Vector3.one*chamberSize,entry.journey.LightStyle).reflectance=.1f;
        }
        Transform MakeMirror(string label,int side,out Renderer glass,out Renderer frame)
        {
            var mount=Child(room,label,new Vector3(0,1.65f,side*(HalfSize-.1f)));
            var model=Instantiate(mirrorModel,mount,false);
            frame=model.GetComponent<Renderer>();
            glass=model.transform.Find("镜面").GetComponent<Renderer>();
            frame.sharedMaterial=frameFinish;
            glass.sharedMaterial=mirrorMaterial;
            var bounds=frame.localBounds;
            model.transform.localPosition=Vector3.zero;
            float scale=1.65f/frame.bounds.size.x;
            model.transform.localScale*=scale;
            model.transform.localPosition-=mount.InverseTransformPoint(model.transform.TransformPoint(bounds.center));
            if(side>0)mount.localRotation=Quaternion.Euler(0,180,0);
            var hit=mount.gameObject.AddComponent<BoxCollider>();
            hit.size=new Vector3(1.65f,bounds.size.z*model.transform.localScale.z,bounds.size.y*model.transform.localScale.y);
            var filter=glass.GetComponent<MeshFilter>();
            glass.gameObject.AddComponent<LessonMirror>().SetSurface(entry.player.view.GetComponent<Camera>(),
                filter.sharedMesh.bounds.center,Vector3.down);
            return mount;
        }
        void BuildLights()
        {
            Region=gameObject.AddComponent<WorldDropRegion>();
            Region.allowInstantiation=true;
            Field=Child(room,"Chamber lamps",Vector3.zero).gameObject.AddComponent<OpeningLightField>();
            var master=Instantiate(LampPrefabs.Default.cube,Field.transform,false);
            master.Place("Lamp appearance",Vector3.zero,1,entry.journey.lampMaterial);
            master.surface.enabled=false;
            master.glow.enabled=false;
            master.GetComponent<Collider>().enabled=false;
            source=master.gameObject.AddComponent<OpeningLight>();
            Field.stateSource=source;
            Field.ground=Ground;
            Field.observer=entry.player.view;
            Field.indoorStyle=entry.journey.LightStyle;
            Field.LampAdded+=BindLampSupply;
            Field.Spawn(transform.TransformPoint(new Vector3(HalfSize-1.1f,DoorHeight+.45f,DoorWidth*.5f+.45f)),.42f);
        }
        void BindLampSupply(OpeningLight lamp)
        {
            var instance=lamp.GetComponent<PlayerInstance>();
            DoorPowerSource.Create(lamp,meter,instance ? createdLampPoints : lampPoints,
                () => instance && instance.Recovering ? 0f : lamp.Brightness * lamp.RevealAmount,
                door => InRange(lamp.transform.position) ? 1f : 0f);
        }

        void BindEffects()
        {
            var registry=entry.Entities;
            var caps=SentenceCapabilityCatalog.Default;
            var gate=doorway.gameObject.AddComponent<ProgressLock>();
            var spaces=SentenceSpaceCatalog.Default;
            gate.SetRegions(spaces.FromLegacy(Space.Starfield),spaces.FromLegacy(LessonSpace));
            gate.BindBoundary(this);
            SentenceSceneBindings.BindMirrors(entry,originalMirror,this,()=>LessonSpace);
            source.LightOutput=SentenceSceneBindings.BindLight(registry,source,this,()=>LessonSpace,()=>source.Brightness);
            Field.BindSentenceOutput(entry,()=>LessonSpace,source.LightOutput);
            SentenceEntity.Bind(registry,leaf,leaf,()=>Spaces).WithProperty(caps.door)
                .WithProperty(caps.light,()=>doorGlow>0);
            var motion=Field.gameObject.AddComponent<LightSentenceEffects>();
            motion.field=Field;motion.stateSource=source;motion.ground=Ground;motion.observer=entry.player.view;
            motion.gatheringAnchor=anchor;motion.gatheringRadius=new Vector2(.4f,.7f);
            motion.spacing=.5f;
            motion.MotionOutput=SentenceMotionOutput.Bind(registry,motion,()=>LessonSpace,caps.position,
                m=>m==SentenceMotion.Light || m==SentenceMotion.LightToDoor || m==SentenceMotion.LightToFloor || m==SentenceMotion.LightToLight,
                (m,g)=>motion.CanMove(m),apply:o=>motion.Apply(o.HasMotion),emits:()=>Field.AnyEmitting);
        }
        public bool MirrorWouldChange(CognitionSignal signal)=>signal switch
        {
            CognitionSignal.MirrorCopy or CognitionSignal.MirrorMove=>true,
            CognitionSignal.MirrorLight=>Field.ActiveCount>0,
            _=>false
        };
        public bool CollectMirror()
        {
            if(entry.board.State.HasAcquired(mirrorLesson.acquisitionId))return false;
            TransferringMirror=true;
            try { entry.chamberLight.CollectObservation(mirrorLesson,showWord:false); }
            finally { TransferringMirror=false; }
            return true;
        }
        public string WordAt(Ray ray,float reach,out Renderer emitter,out Collider target)
        {
            emitter=null;target=null;
            if(lift.Pick(ray,reach,out var star)){emitter=star;target=star.GetComponent<Collider>();return "light";}
            if(!Physics.Raycast(ray,out var hit,reach,~0,QueryTriggerInteraction.Collide))return null;
            target=hit.collider;
            if(target.transform==originalMirror || target.transform==reflectedMirror)return "mirror";
            if(target.transform.IsChildOf(doorway))return "door";
            if(target==Ground || lift.IsDeck(target))return "floor";
            if(target.GetComponent<OpeningLight>() || target.transform.parent==reflectionRoot){
                emitter=target.GetComponent<Renderer>();
                return source.EmitsLight?"light":null;
            }
            return null;
        }
        Transform reflectionRoot;
        Reflection CreateReflection(OpeningLight lamp)
        {
            if(!reflectionRoot)reflectionRoot=Child(room,"Reflected lamps",Vector3.zero);
            var instance=lamp.GetComponent<PlayerInstance>();
            var body=Instantiate(LampPrefabs.Default.Body(instance?instance.Shape:InstanceShape.Cube),reflectionRoot,false);
            var go=body.gameObject;
            go.name="Reflected "+lamp.name;
            go.transform.localScale=lamp.transform.lossyScale;
            var surface=body.surface;
            surface.sharedMaterial=Field.RevealMaterial;
            Physics.IgnoreCollision(go.GetComponent<Collider>(),entry.player.GetComponent<CharacterController>());
            // Visual images follow the source, never perturb its physics.
            go.layer=2;
            go.GetComponent<Collider>().isTrigger=true;
            var glow=body.glow;
            glow.name="Reflected glow";
            glow.type=lamp.glow.type;
            glow.shadows=lamp.glow.shadows;
            glow.intensity=0;
            var reflection=new Reflection{surface=surface,glow=glow};
            DoorPowerSource.Create(surface,meter,reflectionPoints,
                () => lamp && !(instance && instance.Recovering) ? lamp.Brightness * lamp.RevealAmount * reflection.opacity : 0f,
                door => InRange(surface.transform.position) ? 1f : 0f);
            return reflection;
        }
        internal void ReclaimPlacedReflections()
        {
            expired.Clear();
            foreach(var pair in reflections){
                if(pair.Key && !pair.Key.GetComponent<PlayerInstance>())continue;
                pair.Value.surface.gameObject.SetActive(false);
                Destroy(pair.Value.surface.gameObject);
                expired.Add(pair.Key);
            }
            foreach(var lamp in expired)reflections.Remove(lamp);
        }
        void UpdateReflections(float dt)
        {
            bool active=Effect(CognitionSignal.MirrorLight);
            if(active)foreach(var lamp in Field.ActiveLamps)
                if(lamp && !reflections.ContainsKey(lamp))reflections.Add(lamp,CreateReflection(lamp));
            expired.Clear();
            foreach(var pair in reflections){
                var lamp=pair.Key;var reflection=pair.Value;
                var instance=lamp?lamp.GetComponent<PlayerInstance>():null;
                bool wanted=active && lamp && !(instance && instance.Recovering);
                reflection.opacity=Mathf.MoveTowards(reflection.opacity,wanted?1:0,dt/.55f);
                if(!wanted && reflection.opacity<=0){Destroy(reflection.surface.gameObject);expired.Add(lamp);continue;}
                float visibility=reflection.opacity;
                if(lamp){
                    var local=transform.InverseTransformPoint(lamp.transform.position);
                    local.z=-local.z;
                    var image=reflection.surface.transform;
                    image.position=transform.TransformPoint(local);
                    image.rotation=Quaternion.LookRotation(Vector3.Reflect(lamp.transform.forward,transform.forward),
                        Vector3.Reflect(lamp.transform.up,transform.forward));
                    visibility*=lamp.RevealAmount;
                    image.localScale=lamp.transform.localScale;
                    reflection.glow.intensity=lamp.glow.enabled?lamp.glow.intensity*reflection.opacity:0;
                    reflection.glow.range=lamp.glow.range;
                }else reflection.glow.intensity=0;
                reflection.glow.enabled=reflection.glow.intensity>0;
                if(visibility>=1){
                    reflection.surface.sharedMaterial=source.AppearanceMaterial;
                    reflection.surface.SetPropertyBlock(null);
                }else{
                    reflection.surface.sharedMaterial=Field.RevealMaterial;
                    props.Clear();
                    OpeningLight.ApplyRevealProperties(reflection.surface,source.AppearanceMaterial,props,visibility);
                }
            }
            foreach(var lamp in expired)reflections.Remove(lamp);
        }
        bool InRange(Vector3 point)
        {
            var p=transform.InverseTransformPoint(point);
            float depth=HalfSize-p.x;
            return depth>=0 && depth<=chamberSize*sensingDepthFraction && Mathf.Abs(p.z)<=HalfSize && p.y>=0 && p.y<=chamberSize;
        }
        void Update()
        {
            if(!entry || !entry.playground.InLesson)return;
            var dt=Time.deltaTime;
            MoveMirrors(dt);
            source.SetLampMultiplier(entry.sentenceRuntime.LampBoost(LessonSpace));
            UpdateReflections(dt);
            var emission = Color.white * (.72f + entry.sentenceRuntime.MirrorGlow(LessonSpace));
            frameFinish.SetColor("_EmissionColor", emission);
            fadingFrame.SetColor("_EmissionColor", emission);
            bool copy=!entry.board.State.HasAcquired(mirrorLesson.acquisitionId)||Effect(CognitionSignal.MirrorCopy);
            mirrorOpacity=Mathf.MoveTowards(mirrorOpacity,copy?1:0,dt/.55f);
            reflectedMirror.gameObject.SetActive(mirrorOpacity>0);
            twin.GetPropertyBlock(props);props.SetFloat("_LessonVisibility",mirrorOpacity);twin.SetPropertyBlock(props);
            // The frame and glass disappear together; the imported frame retains its approved finish.
            reflectedFrame.sharedMaterial=mirrorOpacity<1?fadingFrame:frameFinish;
            fadingFrame.SetFloat("_LessonVisibility",mirrorOpacity);
            var journey=entry.journey;
            var style=journey.EndingDoor;
            doorGlow=ChargeDoor.FadeGlow(doorGlow,DoorLit,Time.unscaledDeltaTime);
            bool boosted=entry.sentenceRuntime.HasEffect(CognitionSignal.IlluminateLight,Spaces);
            meter.Advance(dt,boosted);
            var doorBoost=Mathf.Max(entry.sentenceRuntime.LampBoost(LessonSpace),entry.sentenceRuntime.LampBoost(Space.Starfield));
            doorAppearance.Draw(Charge,doorGlow,doorBoost,meter.Full && boosted,
                diffuseFill:doorDiffuseFill*source.Brightness);
            var feet=doorway.InverseTransformPoint(entry.player.transform.position);
            bool open=meter.Full && PassageEntranceDoor.WithinSensor(feet,DoorWidth,DoorHeight,journey.sensorRange,journey.sensorRange);
            float next=Mathf.MoveTowards(Openness,open?1:0,dt/(open?style.riseSeconds:style.lowerSeconds));
            if(next==Openness)return;
            float rise=(DoorHeight+ChargeDoor.OpenClearance)*Mathf.SmoothStep(0,1,next);
            var player=entry.player.GetComponent<CharacterController>();
            if(next<Openness && Mathf.Abs(feet.z)<player.radius+ChargeDoor.LeafDepth*.5f &&
                Mathf.Abs(feet.x)<DoorWidth*.5f+player.radius && feet.y+player.height>rise && feet.y<DoorHeight)return;
            Openness=next;
            doorAppearance.SetRise(rise);
            BoundaryChanged?.Invoke();
        }
        internal bool ReachedPortal(Ray ray,float reach) => mirrorPortal.Raycast(ray,out _,reach);

        void MoveMirrors(float dt)
        {
            if(!Effect(CognitionSignal.MirrorMove) || entry.sentenceRuntime.MotionFrozen)return;
            if(mirrorVelocity==Vector2.zero){
                float angle=Random.value*2*Mathf.PI;
                mirrorVelocity=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*.6f;
            }
            var p=originalMirror.localPosition;
            var half=mirrorPortal.size*.5f;
            float xLimit=HalfSize-half.x;
            float minY=half.y,maxY=chamberSize-half.y;
            p.x+=mirrorVelocity.x*dt;
            p.y+=mirrorVelocity.y*dt;
            if(p.x< -xLimit || p.x>xLimit)mirrorVelocity.x=-mirrorVelocity.x;
            if(p.y<minY || p.y>maxY)mirrorVelocity.y=-mirrorVelocity.y;
            p.x=Mathf.Clamp(p.x,-xLimit,xLimit);
            p.y=Mathf.Clamp(p.y,minY,maxY);
            originalMirror.localPosition=p;
            p.z=-p.z;
            reflectedMirror.localPosition=p;
        }
        public void Respawn()=>lift.Respawn();
        bool ISwitchableLight.WouldChange(bool on)=>source.Brightness!=(on?1:0);
        bool ISwitchableLight.Settling(bool on)=>source.TargetOn==on && source.TransitionEnabled && source.Brightness!=(on?1:0);
        void ISwitchableLight.SetOn(bool on)=>source.SetOn(on);
        void ISwitchableLight.Hold()=>source.HoldCurrentState();
        void OnDestroy(){doorAppearance?.Dispose();if(frameFinish)Destroy(frameFinish);if(fadingFrame)Destroy(fadingFrame);if(wallMesh)Destroy(wallMesh);if(ink)Destroy(ink);}
    }
}
