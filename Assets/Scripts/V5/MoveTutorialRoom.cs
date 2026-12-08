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
        PassageJourney.LightSpace space;
        HandledDoor entranceDoor;
        bool IsTeachingRoom => space == PassageJourney.LightSpace.SphereRoom;
        float EntranceZ => EntranceWall.transform.localPosition.z;
        readonly List<Renderer> shell = new List<Renderer>();
        MaterialPropertyBlock properties;
        OuterRoomEdges edges;
        Lamp sphere;
        bool sphereMovedLastStep;
        readonly List<Lamp> lamps = new List<Lamp>();
        float height, roomLevel;
        bool targetOn, fading;
        Color emission, baseColor;
        public float HalfWidth { get; private set; }
        public float ExitZ {get;private set;}
        public Transform Sphere => sphere.surface.transform;
        public Renderer EntranceWall { get; private set; }
        public bool AnyLit => lamps.Exists(lamp => lamp.Lit);
        bool IBrightenableLight.Lit => AnyLit;
        // Brightest sphere glow, 0 dark to 1 lit; drives the sphere-sourced "move" memory.
        public float SphereBrightness {
            get {
                float brightest=0;
                foreach(var lamp in lamps) brightest=Mathf.Max(brightest,lamp.level);
                return Mathf.SmoothStep(0,1,brightest);
            }
        }
        public bool ExitClearedOnce => journey && journey.entry.Progress.Has(ProgressEvent.TutorialExitCleared);
        internal void DescribeTargets(CognitionState.Group group, SentenceTargets targets)
        {
            if (!isActiveAndEnabled) return;
            if (!IsTeachingRoom)
            {
                // This room has one lamp. The output filter has already checked the requested change.
                if (group.Intent.Action != SentenceAction.Freeze || sphereMovedLastStep)
                    targets.Include(sphere.body.subject, Sphere.gameObject);
                return;
            }
            if (ExitClearedOnce) return;
            bool brightening = LightStateEffect.Commands(group, true) && sphere.level < 1;
            bool drifting = group.Intent?.Motion == SentenceMotion.Light && sphere.Lit;
            if (brightening || drifting) targets.Include(sphere.body.subject, Sphere.gameObject);
        }

        void ObserveExit()
        {
            if (IsTeachingRoom && sphere != null && !ExitClearedOnce && !ExitBlocked)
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
                SentenceSceneBindings.BindLightSubject(registry, lamp.surface, () => space, () => lamp.level, output);
        }

        internal void Bind(PassageJourney owner,ChapterOneLayout layout,Color lampEmission,bool darkRoom=false)
        {
            journey=owner;
            properties=new MaterialPropertyBlock();
            space=darkRoom ? PassageJourney.LightSpace.DarkRoom : PassageJourney.LightSpace.SphereRoom;
            entranceDoor=darkRoom ? layout.darkEntrance : layout.whiteDoor;
            edges=darkRoom ? layout.darkShell : layout.tutorialShell;
            shell.AddRange(edges.surfaces);
            EntranceWall=darkRoom ? layout.darkEntranceWall : layout.tutorialEntrance;
            ExitZ=(darkRoom ? layout.darkExitWall : layout.tutorialExit).transform.localPosition.z;
            HalfWidth=shell[0].transform.localScale.x*.5f;
            height=EntranceWall.transform.localScale.y;
            Fill=darkRoom ? layout.darkFill : layout.sphereFill;
            emission=lampEmission*journey.emissionStrength;
            baseColor=Color.white;
            sphere=BindSphere(darkRoom ? layout.centerSphere : layout.exitSphere,false);
            if (darkRoom){
                foreach(var wall in shell)ExcludeCorridorFog(wall);
                ExcludeCorridorFog(layout.hiddenExitWall.GetComponent<Renderer>());
                return;
            }
            if(journey.entry.chamberLight.observer)
                journey.entry.chamberLight.observer.BindWallMark(layout.tutorialExit,layout.exitSphere.surface);
            var heading=sphere.direction;
            sphere.direction=new Vector3(heading.x,Mathf.Abs(heading.y),-Mathf.Max(.35f,Mathf.Abs(heading.z))).normalized;
            foreach(var body in layout.SmallSpheres)BindSphere(body,true);
            ObserveExit();
        }

        void ExcludeCorridorFog(Renderer wall)
        {
            wall.GetPropertyBlock(properties);
            properties.SetFloat("_FogFreeInterior",1);
            wall.SetPropertyBlock(properties);
        }

        Lamp BindSphere(LampBody body,bool startsLit)
        {
            var lamp=new Lamp{body=body,slot=lamps.Count,size=body.transform.localScale.x,
                surface=body.surface,collider=body.GetComponent<SphereCollider>(),direction=body.StartDirection(),
                level=startsLit?1:0,light=body.glow};
            lamps.Add(lamp);
            lamp.light.range=journey.LightStyle.LampRange(journey.LightStyle.LampIntensity(lamp.size));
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
            var door = entranceDoor.Leaf;
            // Approach the actual leaf from the room side for either swing direction.
            var probe = new Vector3(0, ext.y + .03f, EntranceZ + journey.PathWidth);
            var nearest = Physics.ClosestPoint(journey.Root.TransformPoint(probe), door.GetComponent<BoxCollider>(),
                door.position, door.rotation);
            var target = journey.Root.InverseTransformPoint(nearest);
            target.z = Mathf.Max(EntranceZ+EntranceWall.transform.localScale.z*.5f, target.z) + ext.z + .03f;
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
            if (!IsTeachingRoom && lamp.level >= 1) journey.RevealDarkExit();
            float level = Mathf.SmoothStep(0,1,lamp.level);
            float boost = journey.entry.sentenceRuntime ? journey.entry.sentenceRuntime.LampBoost(space) : 1;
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
                ObservationTime.DeltaTime / Mathf.Max(.01f, journey.lightFadeDuration),finishFraction);
            foreach(var lamp in lamps) UpdateLamp(lamp,finishFraction);
            if (fading && !WouldChange(targetOn)) fading = false;
        }

        void UpdateLamp(Lamp lamp,float finishFraction)
        {
            if (fading)
            {
                bool wasLit=lamp.Lit;
                lamp.level = RoomLighting.AdvanceLevel(lamp.level, targetOn ? 1 : 0,
                    ObservationTime.DeltaTime / Mathf.Max(.01f, journey.lightFadeDuration),finishFraction);
                if (!wasLit && lamp.Lit && lamp!=sphere) MotionOutput?.RememberRelitLamp(lamp.slot,lamps.Count);
            }
            Render(lamp);
        }

        bool Moving(Lamp lamp)
        {
            if (!IsTeachingRoom) return lamp.Lit && MotionOutput?.HasMotion(SentenceMotion.Light)==true;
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
            var previousSpherePosition = Sphere.position;
            foreach (var lamp in lamps)
            {
                if (lamp.lastMotion == SentenceMotion.LightToDoor && lastDoorProgress != entranceDoor.BoundaryProgress)
                {
                    lamp.bestDoorDistance = float.PositiveInfinity;
                    lamp.blockedTime = 0;
                }
                Step(lamp, motion, drift);
            }
            sphereMovedLastStep = Sphere.position != previousSpherePosition;
            lastDoorProgress = entranceDoor.BoundaryProgress;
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
            Vector3 lo=new Vector3(-HalfWidth,0,EntranceZ+EntranceWall.transform.localScale.z*.5f)+ext;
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
                    if (obstacle && (shell.Contains(obstacle.GetComponent<Renderer>()) || obstacle.transform==entranceDoor.Leaf))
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
