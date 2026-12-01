using System.Collections.Generic;
using System.Linq;
using PuzzleApple.V5.Cognition;
using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class MoveTutorialRoom : MonoBehaviour, ISwitchableLight, ISentenceMovable, IBrightenableLight, ISentenceOutputState<MoveTutorialRoom.LightState>, ISentenceOutputState<MoveTutorialRoom.MotionState>
    {
        internal SentenceStateOutput LightOutput;
        public SentenceMotionOutput MotionOutput {get;internal set;}
        // The shell is lit only by the spheres' real lights plus this room's RoomLightBalance fill.
        public RoomLightBalance Fill { get; private set; }

        [System.Serializable]
        public struct MotionState { public DriftPose[] lamps; }
        MotionState ISentenceOutputState<MotionState>.CaptureState() => new MotionState {
            lamps = lamps.Select(l => new DriftPose {
                position = l.surface.transform.localPosition, direction = l.direction, parked = l.parked
            }).ToArray()
        };
        public bool TryRestoreState(MotionState state)
        {
            if (state.lamps == null || state.lamps.Length != lamps.Count ||
                state.lamps.Any(p => !p.Valid || p.direction == Vector3.zero)) return false;
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                var pose = state.lamps[i];
                lamp.surface.transform.localPosition = pose.position;
                lamp.direction = pose.direction;
                lamp.parked = pose.parked;
                lamp.blockedTime = 0;
                lamp.bestDoorDistance = float.PositiveInfinity;
            }
            ObserveExit();
            return true;
        }

        sealed class Lamp
        {
            public LampBody body;
            public float size;
            public Renderer surface;
            public SphereCollider collider;
            public Light light;
            public Vector3 direction;
            public float level;
            public bool Lit => level > 0;
            public bool parked;
            public float blockedTime;
            public float bestDoorDistance = float.PositiveInfinity;
            public SentenceMotion lastMotion;
            public int slot;
        }

        PassageJourney journey;
        readonly List<Renderer> shell = new List<Renderer>();
        readonly Dictionary<Vector3, Mesh> panelMeshes = new Dictionary<Vector3, Mesh>();
        readonly List<Mesh> openingMeshes = new List<Mesh>();
        MaterialPropertyBlock properties;
        OuterRoomEdges edges;
        Lamp sphere;
        readonly List<Lamp> lamps = new List<Lamp>();
        Material shellMaterial;
        internal Material ShellMaterial => shellMaterial;
        float height, roomLevel;
        bool targetOn, fading;
        Color emission, baseColor;
        public float HalfWidth { get; private set; }
        public float ExitZ => journey.pathLength + 2 * HalfWidth;
        public Transform Sphere => sphere.surface.transform;
        public Renderer EntranceWall { get; private set; }
        public bool AnyLit => lamps.Exists(lamp => lamp.Lit);
        bool IBrightenableLight.Lit => AnyLit;
        // Brightest sphere glow, 0 dark to 1 lit; drives the sphere-sourced "move" memory.
        public float SphereBrightness => Mathf.SmoothStep(0, 1, lamps.Count == 0 ? 0 : lamps.Max(lamp => lamp.level));
        public bool ExitClearedOnce => journey && journey.entry.Progress.Has(ProgressEvent.TutorialExitCleared);
        internal void DescribeTargets(CognitionState.Group group, SentenceTargets targets)
        {
            if (!isActiveAndEnabled || ExitClearedOnce) return;
            bool brightening = LightStateEffect.Commands(group, true) && sphere.level < 1;
            bool drifting = group.Intent?.Motion == SentenceMotion.Light && sphere.Lit;
            if (brightening || drifting) targets.Include(sphere.body.subject, Sphere.gameObject);
        }

        void ObserveExit()
        {
            if (sphere != null && !ExitClearedOnce && !ExitBlocked)
                journey.entry.Progress.Record(ProgressEvent.TutorialExitCleared);
        }

        public bool ExitBlocked
        {
            get
            {
                var motor = journey.entry.player.GetComponent<CharacterController>();
                Vector3 p = Sphere.localPosition;
                float playerRadius = motor.radius + motor.skinWidth;
                float lane = Mathf.Max(0, journey.PathWidth*.5f - playerRadius);
                // The farthest walkable lane is the last one the sphere can block.
                float dx = Mathf.Abs(p.x) + lane;
                float dy = p.y - Mathf.Clamp(p.y,playerRadius,Mathf.Max(playerRadius,motor.height-playerRadius));
                float dz = Mathf.Max(0, Mathf.Abs(p.z-ExitZ)-PassageJourney.RoomWallThickness*.5f);
                float clearance = Sphere.localScale.x*.5f + playerRadius;
                return dx*dx+dy*dy+dz*dz < clearance*clearance;
            }
        }
        public bool WouldChange(bool on)
        {
            float target = on ? 1 : 0;
            return lamps.Exists(lamp => lamp.level != target);
        }
        public bool Changing => fading && WouldChange(targetOn);
        public bool Settling(bool on) => WouldChange(on);
        public void RegisterSentenceSubjects(SentenceEntityRegistry registry, SentenceStateOutput output)
        {
            foreach (var lamp in lamps)
                SentenceSceneBindings.BindLightSubject(registry, lamp.surface, () => PassageJourney.LightSpace.SphereRoom, () => lamp.level, output);
        }

        public void Build(PassageJourney owner, float openingHeight, Material lampFinish)
        {
            journey = owner;
            properties = new MaterialPropertyBlock();
            var original = FindFirstObjectByType<OuterRoomEdges>();
            var floor = original.surfaces.OrderBy(r=>r.bounds.center.y).First();
            var ceiling = original.surfaces.OrderByDescending(r=>r.bounds.center.y).First();
            HalfWidth = floor.bounds.size.x * .5f;
            height = ceiling.bounds.min.y - floor.bounds.max.y;
            shellMaterial = new Material(floor.sharedMaterial);
            Material wall = shellMaterial;
            float middle = journey.pathLength + HalfWidth;
            float width = HalfWidth * 2;
            Fill = RoomLightBalance.Create(journey.Root, "Sphere room light balance", new Vector3(0,height*.5f,middle),
                new Vector3(width,height,width), journey.LightStyle);
            const float wallDepth=PassageJourney.RoomWallThickness;
            Panel("Floor", new Vector3(0,-.15f,middle), new Vector3(width,.3f,width+wallDepth), Vector3.up, wall);
            Panel("Ceiling", new Vector3(0,height+.15f,middle), new Vector3(width,.3f,width), Vector3.down, wall);
            foreach (int sign in new[] {-1,1})
                Panel("Side", new Vector3(sign*(HalfWidth+wallDepth*.5f),height*.5f,middle), new Vector3(wallDepth,height,width), Vector3.left*sign, wall);
            foreach (float z in new[] {journey.pathLength, ExitZ})
            {
                Vector3 inward = z == ExitZ ? Vector3.back : Vector3.forward;
                var mesh = OpeningWallMesh.Build(journey.PathWidth/width,0,openingHeight/height,inward==Vector3.forward);
                openingMeshes.Add(mesh);
                Panel("Door wall", new Vector3(0,height*.5f,z), new Vector3(width,height,wallDepth), inward, wall, mesh, openingHeight);
            }
            EntranceWall.GetPropertyBlock(properties);
            properties.SetVector("_HandledDoorMouth", new Vector4(journey.PathWidth / (2 * width),
                openingHeight / height - .5f, 0, 0));
            EntranceWall.SetPropertyBlock(properties);
            var threshold = shell[0];
            float floorDepth = threshold.transform.localScale.z;
            float innerWall = journey.pathLength + EntranceWall.transform.localScale.z * .5f;
            threshold.GetPropertyBlock(properties);
            properties.SetVector("_HandledDoorFloor", new Vector4(journey.PathWidth / (2 * width),
                (innerWall - threshold.transform.localPosition.z) / floorDepth, 0, 0));
            float exitFace=ExitZ-wallDepth*.5f;
            properties.SetVector("_BlackExitSill",new Vector4(journey.PathWidth/(2*width),
                (exitFace-threshold.transform.localPosition.z)/floorDepth,0,0));
            threshold.SetPropertyBlock(properties);
            edges = shell[0].gameObject.AddComponent<OuterRoomEdges>();
            edges.surfaces = shell.ToArray();
            var ink = lampFinish;
            // Same lamp finish as the far room's drifting cubes: white body, uniform emission and Bloom.
            emission = ink.GetColor("_EmissionColor") * journey.emissionStrength;
            baseColor = Color.white;
            float diameter = Mathf.Max(journey.PathWidth,openingHeight)*1.15f;
            float radius = diameter * .5f;
            float clearance = Mathf.Clamp(Mathf.Min(journey.PathWidth * .5f, openingHeight - radius), 0, radius);
            float inset = .17f + Mathf.Sqrt(radius * radius - clearance * clearance);
            sphere = CreateSphere(LampPrefabs.Default.tutorialExitSphere, "Move tutorial Sphere", diameter, new Vector3(0,radius,ExitZ-inset), ink, false);
            // Send the exit sphere back into the room when it first clears the opening.
            Vector3 heading = sphere.direction;
            sphere.direction = new Vector3(heading.x, Mathf.Abs(heading.y), -Mathf.Max(.35f, Mathf.Abs(heading.z))).normalized;
            ObserveExit();
            // Stagger the small lamps on both sides of the route, clear of the exit sphere.
            for (int i=0; i<10; i++)
            {
                float side = i%2 == 0 ? -1 : 1;
                float x = side * HalfWidth * Random.Range(.2f,.8f);
                float y = height * Random.Range(.18f,.75f);
                float z = journey.pathLength + width * (.12f + .16f*(i/2));
                float sizeFraction=Mathf.Lerp(.14f,.30f,((i*7)%10)/9f);
                CreateSphere(LampPrefabs.Default.sphere, "Move tutorial small sphere " + (i+1), diameter*sizeFraction,
                    new Vector3(x,y,z), ink, true);
            }
        }

        void Panel(string name, Vector3 position, Vector3 size, Vector3 inward, Material material, Mesh opening=null, float openingHeight=0)
        {
            var go = opening ? new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Move tutorial " + name;
            go.transform.SetParent(journey.Root,false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var surface = go.GetComponent<Renderer>();
            var filter = go.GetComponent<MeshFilter>();
            var mesh = opening;
            if (opening)
            {
                float halfOpening = journey.PathWidth/(2*size.x);
                float top = openingHeight/size.y-.5f;
                foreach (int sign in new[]{-1,1})
                {
                    var jamb=go.AddComponent<BoxCollider>();
                    jamb.center=new Vector3(sign*(.5f+halfOpening)*.5f,0,0);
                    jamb.size=new Vector3(.5f-halfOpening,1,1);
                }
                var lintel=go.AddComponent<BoxCollider>();
                lintel.center=Vector3.up*((.5f+top)*.5f);
                lintel.size=new Vector3(2*halfOpening,.5f-top,1);
            }
            else if (!panelMeshes.TryGetValue(inward, out mesh))
            {
                mesh = SplitPanelFaces(filter.sharedMesh, inward);
                panelMeshes.Add(inward, mesh);
            }
            filter.sharedMesh = mesh;
            surface.sharedMaterials = new[] { material, journey.blackSurround };
            properties.Clear();
            properties.SetVector("_RoomShellInward",inward);
            properties.SetFloat("_UseInkRoomBounds",1);
            Vector3 a = journey.Root.TransformPoint(new Vector3(-HalfWidth,0,journey.pathLength));
            Vector3 b = journey.Root.TransformPoint(new Vector3(HalfWidth,height,ExitZ));
            properties.SetVector("_InkRoomMin",Vector3.Min(a,b));
            properties.SetVector("_InkRoomMax",Vector3.Max(a,b));
            surface.SetPropertyBlock(properties);
            shell.Add(surface);
            if (inward == Vector3.forward) EntranceWall = surface;
        }

        static Mesh SplitPanelFaces(Mesh cube, Vector3 inward)
        {
            var inside = new List<int>();
            var outside = new List<int>();
            var triangles = cube.triangles;
            var normals = cube.normals;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var face = Vector3.Dot(normals[triangles[i]], inward) > .5f ? inside : outside;
                face.Add(triangles[i]);
                face.Add(triangles[i+1]);
                face.Add(triangles[i+2]);
            }
            var mesh = Instantiate(cube);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(inside, 0);
            mesh.SetTriangles(outside, 1);
            return mesh;
        }

        Lamp CreateSphere(LampBody prefab, string name, float diameter, Vector3 position, Material material, bool startsLit)
        {
            var body = Instantiate(prefab, journey.Root, false);
            body.Place(name, position, diameter, material);
            var lamp = new Lamp {body=body, slot=lamps.Count, size=diameter, surface=body.surface, collider=body.GetComponent<SphereCollider>(), direction=body.StartDirection(), level=startsLit?1:0};
            lamps.Add(lamp);
            lamp.light = body.glow;
            lamp.light.range = journey.LightStyle.LampRange(journey.LightStyle.LampIntensity(diameter));
            Render(lamp);
            return lamp;
        }


        public bool CanDirect(SentenceMotion signal)
        {
            return lamps.Exists(lamp => lamp.Lit && (lamp.lastMotion!=signal || lamp.blockedTime<.45f) && CanDirect(lamp,signal));
        }
        // light move drifts any lit sphere; directed motions need a sphere that can reach its target.
        public bool CanMove(SentenceMotion motion) => motion==SentenceMotion.Light ? AnyLit
            : (motion==SentenceMotion.LightToDoor || motion==SentenceMotion.LightToLight || motion==SentenceMotion.LightToFloor) && CanDirect(motion);

        bool CanDirect(Lamp lamp, SentenceMotion signal)
        {
            var t=lamp.surface.transform;
            var ext=t.localScale*.5f;
            if (signal == SentenceMotion.LightToLight) return (ClusterTarget(lamp)-t.localPosition).sqrMagnitude>.0001f;
            if (signal == SentenceMotion.LightToFloor) return t.localPosition.y>ext.y+.031f;
            return signal == SentenceMotion.LightToDoor && Vector3.Distance(t.localPosition,DoorTarget(ext))>DoorTolerance;
        }

        const float DoorTolerance = .01f;
        Vector3 DoorTarget(Vector3 ext)
        {
            var door = journey.Door;
            // Approach the actual leaf from the room side for either swing direction.
            var probe = new Vector3(0, ext.y + .03f, journey.pathLength + journey.PathWidth);
            var nearest = Physics.ClosestPoint(journey.Root.TransformPoint(probe), journey.WhiteDoorCollider,
                door.position, door.rotation);
            var target = journey.Root.InverseTransformPoint(nearest);
            target.z = Mathf.Max(journey.pathLength+EntranceWall.transform.localScale.z*.5f, target.z) + ext.z + .03f;
            target.y = probe.y;
            return target;
        }

        Vector3 ClusterTarget(Lamp lamp)
        {
            var p=lamp.surface.transform.localPosition;
            Lamp nearest=null;
            float best=float.PositiveInfinity;
            foreach(var other in lamps){
                if(other==lamp || !other.Lit)continue;
                float distance=(other.surface.transform.localPosition-p).sqrMagnitude;
                if(distance<best){nearest=other;best=distance;}
            }
            if(nearest==null)return p;
            var delta=nearest.surface.transform.localPosition-p;
            float stop=(lamp.size+nearest.size)*.5f+.15f;
            return p+delta.normalized*Mathf.Max(0,delta.magnitude-stop);
        }
        public bool IsFloor(Collider hit)=>hit && shell.Count>0 && hit.transform==shell[0].transform;
        public bool IsLit(Collider hit) => lamps.Exists(lamp => hit==lamp.collider && lamp.Lit);
        // Spheres currently showing motion, observable for learning "move".
        public Collider[] MovingSpheres() => lamps.Where(Moving).Select(lamp => lamp.collider).ToArray();
        public void SetOn(bool on)
        {
            targetOn = on;
            fading = true;
        }
        [System.Serializable]
        public struct LightState
        {
            public float roomLevel;
            public EmissionState[] lamps;
            public bool[] lit;
        }
        public LightState CaptureState() => new LightState {
            roomLevel = roomLevel,
            lamps = lamps.Select(lamp => new EmissionState(lamp.level)).ToArray(),
            lit = lamps.Select(lamp => lamp.Lit).ToArray()
        };
        public bool TryRestoreState(LightState state)
        {
            if (sphere == null || !(state.roomLevel >= 0 && state.roomLevel <= 1) ||
                state.lamps == null || state.lamps.Length != lamps.Count || state.lit == null ||
                state.lit.Length != lamps.Count || state.lamps.Any(level => !level.Valid)) return false;
            roomLevel = state.roomLevel;
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                lamp.level = state.lamps[i].brightness;
                Render(lamp);
            }
            return true;
        }
        public void Hold() { fading=false; }

        void Render(Lamp lamp)
        {
            float level = Mathf.SmoothStep(0,1,lamp.level);
            float boost = journey.entry.sentenceRuntime ? journey.entry.sentenceRuntime.LampBoost(PassageJourney.LightSpace.SphereRoom) : 1;
            properties.Clear();
            properties.SetColor("_BaseColor",Color.Lerp(new Color(.12f,.12f,.12f),baseColor,level));
            properties.SetColor("_EmissionColor",emission*(level*boost));
            lamp.surface.SetPropertyBlock(properties);
            lamp.light.intensity = journey.LightStyle.LampIntensity(lamp.size)*level*boost;
        }

        void Update()
        {
            float finishFraction=LightOutput?.FinishFraction??0;
            if (fading) roomLevel = RoomLighting.AdvanceLevel(roomLevel, targetOn ? 1 : 0,
                Time.unscaledDeltaTime / Mathf.Max(.01f, journey.lightFadeDuration),finishFraction);
            foreach(var lamp in lamps) UpdateLamp(lamp,finishFraction);
            if (fading && !WouldChange(targetOn)) fading = false;
        }

        void OnDestroy()
        {
            foreach (var mesh in panelMeshes.Values) Destroy(mesh);
            foreach (var mesh in openingMeshes) Destroy(mesh);
            if (shellMaterial) Destroy(shellMaterial);
        }

        void UpdateLamp(Lamp lamp,float finishFraction)
        {
            if (fading)
            {
                bool wasLit=lamp.Lit;
                lamp.level = RoomLighting.AdvanceLevel(lamp.level, targetOn ? 1 : 0,
                    Time.unscaledDeltaTime / Mathf.Max(.01f, journey.lightFadeDuration),finishFraction);
                if (!wasLit && lamp.Lit && lamp!=sphere) MotionOutput?.RememberRelitLamp(lamp.slot,lamps.Count);
            }
            Render(lamp);
        }

        bool Moving(Lamp lamp)
        {
            if (lamp.parked && !(MotionOutput?.HasMotion(SentenceMotion.Light)==true))return false;
            if (lamp != sphere) return journey.DemonstrationLampMoving(MotionOutput,lamp.Lit,lamp.slot,PassageJourney.LightSpace.SphereRoom);
            return lamp.Lit && journey.DemonstrationLampMoving(MotionOutput,true,-1,PassageJourney.LightSpace.SphereRoom);
        }

        float lastDoorProgress;
        void FixedUpdate()
        {
            if (journey.entry.portableClosure && journey.entry.portableClosure.Isolated) return;
            if (journey.entry.sentenceRuntime.MotionFrozen) return;
            if (!journey.enabled) return;
            var motion=(MotionOutput?.HasMotion(SentenceMotion.LightToFloor)==true)?SentenceMotion.LightToFloor:
                (MotionOutput?.HasMotion(SentenceMotion.LightToDoor)==true)?SentenceMotion.LightToDoor:
                (MotionOutput?.HasMotion(SentenceMotion.LightToLight)==true)?SentenceMotion.LightToLight:default;
            bool drift = MotionOutput?.HasMotion(SentenceMotion.Light) == true;
            foreach (var lamp in lamps)
            {
                if (lamp.lastMotion == SentenceMotion.LightToDoor && lastDoorProgress != journey.DoorProgress)
                {
                    lamp.bestDoorDistance = float.PositiveInfinity;
                    lamp.blockedTime = 0;
                }
                Step(lamp, motion, drift);
            }
            lastDoorProgress = journey.DoorProgress;
        }

        void Impact(Lamp lamp, Vector3 point, Vector3 normal)
        {
            // Let the wave expand well beyond the silhouette of the lamp that made it.
            if(lamp.Lit)edges.Impact(point,normal,journey.floorSurface,1.6f+lamp.size*.85f);
        }

        void Step(Lamp lamp, SentenceMotion motion, bool drift)
        {
            var t=lamp.surface.transform;
            Vector3 p=t.localPosition, ext=t.localScale*.5f;
            Vector3 lo=new Vector3(-HalfWidth,0,journey.pathLength+EntranceWall.transform.localScale.z*.5f)+ext;
            Vector3 hi=new Vector3(HalfWidth,height,ExitZ-PassageJourney.RoomWallThickness*.5f)-ext;
            float step=lamp.body.driftSpeed*Time.fixedDeltaTime;
            if(lamp.lastMotion!=motion){
                lamp.blockedTime=0;
                lamp.bestDoorDistance=float.PositiveInfinity;
                lamp.lastMotion=motion;
            }
            if(motion!=default)lamp.parked=true;
            if(drift)lamp.parked=false;
            bool drifting=Moving(lamp);
            Vector3 target;
            if(drifting)
            {
                // Clear the narrow opening before starting free three-dimensional motion.
                Vector3 direction = lamp==sphere && p.z > hi.z+.001f ? Vector3.back : lamp.direction;
                target = p + direction * step;
            }
            else if(!lamp.Lit)return;
            else if(motion!=default){
                Vector3 goal=motion==SentenceMotion.LightToDoor?DoorTarget(ext):
                    motion==SentenceMotion.LightToFloor?new Vector3(p.x,ext.y+.03f,p.z):ClusterTarget(lamp);
                float travel=MotionOutput.DirectedStep(step,Vector3.Distance(p,goal),Time.fixedDeltaTime);
                target=Vector3.MoveTowards(p,goal,travel);
            }
            else return;
            // The sphere starts seated in the opening. Allow its first motion to slide clear.
            if(p.z>hi.z)hi.z=p.z;
            for(int axis=0;axis<3;axis++)
            {
                if(target[axis]>=lo[axis]&&target[axis]<=hi[axis])continue;
                bool low=target[axis]<lo[axis];
                target[axis]=low?lo[axis]:hi[axis];
                var normal=Vector3.zero;
                normal[axis]=low?1:-1;
                if(Vector3.Dot(lamp.direction,normal)>=0||!drifting)continue;
                LampBody.Bounce(ref lamp.direction,normal);
                var contact=target;
                contact[axis]-=normal[axis]*ext[axis];
                Impact(lamp,journey.Root.TransformPoint(contact),journey.Root.TransformDirection(normal));
            }
            Vector3 offset = journey.Root.TransformVector(target - p);
            bool gathering = !drifting && motion==SentenceMotion.LightToDoor;
            if (gathering)
                offset = DirectedMotion.ApproachStep(offset, d => DirectedMotion.GatherStepClear(lamp.collider,d,false,step));
            else if (!DirectedMotion.SphereStepClear(lamp.collider,offset,false,out var worldNormal,out var obstacle) ||
                (!drifting && offset.magnitude>step+.001f && !DirectedMotion.GatherStepClear(lamp.collider,offset,false,step)))
            {
                var normal=journey.Root.InverseTransformDirection(worldNormal);
                if (drifting && normal.sqrMagnitude>0 && Vector3.Dot(lamp.direction,normal)<0)
                {
                    LampBody.Bounce(ref lamp.direction,normal);
                    if (obstacle && (shell.Contains(obstacle.GetComponent<Renderer>()) || obstacle.transform==journey.Door))
                        Impact(lamp,obstacle.ClosestPoint(t.position),worldNormal);
                }
                if(!drifting)lamp.blockedTime+=Time.fixedDeltaTime;
                return;
            }
            t.position += offset;
            if (lamp == sphere) ObserveExit();
            if(gathering){
                // A sphere can keep sidestepping between neighbours without getting any closer to the door.
                float distance=Vector3.Distance(t.localPosition,DoorTarget(ext));
                if(distance<=lamp.bestDoorDistance-DoorTolerance){
                    lamp.bestDoorDistance=distance;
                    lamp.blockedTime=0;
                }else lamp.blockedTime+=Time.fixedDeltaTime;
            }else if(!drifting)lamp.blockedTime=offset.sqrMagnitude<.0000001f?lamp.blockedTime+Time.fixedDeltaTime:0;
        }
    }
}
