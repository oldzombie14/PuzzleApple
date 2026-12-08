using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class HandledDoor : MonoBehaviour, IProgressBoundary, ISwitchableDoor, ISentenceOutputState<HingeState>
    {
        [field: SerializeField] public Transform Pivot { get; private set; }
        [field: SerializeField] public Transform Leaf { get; private set; }
        [field: SerializeField] public Renderer Pin { get; private set; }


        PassageJourney journey;
        CharacterController player;
        Collider[] parts;
        bool ignoringDoorPlayer;
        HingeState hinge = new HingeState { cycleOpening = true };
        internal SentenceStateOutput StateOutput;
        public SentenceMotionOutput MotionOutput { get; internal set; }
        public PassageJourney.LightSpace Spaces { get; private set; }
        public bool Revealed { get; private set; }
        public bool Open { get; private set; }
        public bool TransitionEnabled { get; private set; }
        public float BoundaryProgress => hinge.progress;
        public bool AllowsConnection => hinge.progress > 0;
        public event System.Action BoundaryChanged;

        internal void Bind(PassageJourney owner, PassageJourney.LightSpace spaces, Renderer path, bool visible)
        {
            journey = owner;
            Spaces = spaces;
            player = owner.entry.player.GetComponent<CharacterController>();
            parts = Pivot.GetComponentsInChildren<Collider>(true);
            GetComponentInChildren<ProgressLock>(true).BindBoundary(this);
            var indices = new Vector4();
            int count = 0;
            for (int i = 0; i < 31; i++)
                if (((int)spaces & (1 << i)) != 0) indices[count++] = i;
            var block = new MaterialPropertyBlock();
            path.GetPropertyBlock(block);
            var pathMaterial = path.sharedMaterial;
            float pureWhite = block.HasFloat("_CorridorPureWhite") ? block.GetFloat("_CorridorPureWhite") : pathMaterial.GetFloat("_CorridorPureWhite");
            // Store the closed doorway plane in each part's mesh coordinates, so each finish travels with the leaf.
            var outward = transform.forward * Mathf.Sign(Vector3.Dot(path.bounds.center - Pivot.position, transform.forward));
            foreach (var surface in GetComponentsInChildren<Renderer>(true))
            {
                var t = surface.transform;
                var plane = (Vector4)t.localToWorldMatrix.transpose.MultiplyVector(outward);
                plane.w = Vector3.Dot(t.position - Pivot.position, outward);
                surface.sharedMaterial = pathMaterial;
                surface.GetPropertyBlock(block);
                block.SetVector("_DoorPathPlane", plane);
                block.SetFloat("_FogFreeInterior",(spaces & PassageJourney.LightSpace.DarkRoom)!=0?1:0);
                block.SetFloat("_CorridorPureWhite", pureWhite);
                block.SetFloat("_PlayableFloor", 0);
                block.SetVector("_HandledDoorRegions", indices);
                surface.SetPropertyBlock(block);
            }
            Show(visible);
        }

        internal void Reveal()
        {
            if (Revealed) return;
            Show(true);
            Register();
        }

        void Show(bool visible)
        {
            Revealed = visible;
            foreach (var surface in GetComponentsInChildren<Renderer>(true)) surface.enabled = visible;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = visible;
        }

        internal void Register()
        {
            if (!Revealed || StateOutput != null) return;
            var entry = journey.entry;
            var catalog = SentenceCapabilityCatalog.Default;
            StateOutput = SentenceSceneBindings.BindDoor(entry.Entities, Leaf, this, () => Spaces,
                catalog.hinge, () => hinge.progress, open => hinge.progress != (open ? 1 : 0), stateType: typeof(HingeState));
            MotionOutput = SentenceMotionOutput.Bind(entry.Entities, Leaf, () => Spaces, catalog.hinge,
                motion => motion == SentenceMotion.Door, (motion, group) => journey.CanCycleDoor,
                stateSource: this, stateType: typeof(HingeState));
            MotionOutput.BindIllumination(SentenceMotion.Door, () => entry.sentenceRuntime.Emits(catalog.door, Spaces));
            StateOutput.Channel.DescribeTargets = MotionOutput.Channel.DescribeTargets =
                SentenceTargetFilter.Object(SentenceSubject.WhiteDoor, Leaf);
        }

        public bool WouldChange(bool open) => Revealed && (open ? hinge.progress < .999f : hinge.progress > .001f);
        public void SetOpen(bool value) { if (Revealed) { Open = value; TransitionEnabled = true; } }
        public void Hold() => TransitionEnabled = false;
        public void Release() => Hold();
        public HingeState CaptureState() => hinge;
        public bool TryRestoreState(HingeState state)
        {
            if (!Revealed || !(state.progress >= 0 && state.progress <= 1)) return false;
            if ((state.progress < hinge.progress || state.reverseSwing != hinge.reverseSwing && hinge.progress > 0) &&
                PlayerBlocksSwing(SwingAngle(state.progress, state.reverseSwing))) return false;
            hinge.cycleOpening = state.cycleOpening;
            ApplyProgress(state.progress, state.reverseSwing);
            Physics.SyncTransforms();
            if (ignoringDoorPlayer && !DoorOverlapsPlayer()) SetDoorPlayerCollision(false);
            return true;
        }

        float SwingAngle(float progress, bool reverse) => (reverse ? -1 : 1) * journey.openAngle * Mathf.SmoothStep(0, 1, progress);
        internal void Step()
        {
            if (!Revealed) return;
            bool cycling = !TransitionEnabled && journey.CanCycleDoor && MotionOutput?.HasMotion(SentenceMotion.Door) == true;
            if (cycling && Time.deltaTime > 0) Open = hinge.CycleTarget();
            float target = Open ? 1 : 0;
            float next = TransitionEnabled || cycling
                ? SentenceStateOutput.Advance(hinge.progress, target, Time.deltaTime / Mathf.Max(.01f, journey.doorDuration), StateOutput)
                : hinge.progress;
            bool opening = next > hinge.progress;
            if (opening || next < hinge.progress && !PlayerBlocksSwing(SwingAngle(next, hinge.reverseSwing)))
            {
                bool reverse = hinge.progress == 0
                    ? transform.InverseTransformPoint(player.bounds.center).z * Leaf.localPosition.x > 0
                    : hinge.reverseSwing;
                ApplyProgress(next, reverse);
            }
            if (hinge.progress == target) TransitionEnabled = false;
            if (!opening && ignoringDoorPlayer && !DoorOverlapsPlayer()) SetDoorPlayerCollision(false);
        }

        void ApplyProgress(float next, bool reverse)
        {
            if (next == hinge.progress && reverse == hinge.reverseSwing) return;
            if (next > hinge.progress && !ignoringDoorPlayer) SetDoorPlayerCollision(true);
            hinge.reverseSwing = reverse;
            Pivot.localRotation = Quaternion.Euler(0, SwingAngle(next, reverse), 0);
            hinge.progress = next;
            BoundaryChanged?.Invoke();
        }

        internal void RefreshCollision()
        {
            if (ignoringDoorPlayer) SetDoorPlayerCollision(true);
        }

        void SetDoorPlayerCollision(bool ignore)
        {
            foreach (var part in parts) Physics.IgnoreCollision(part, player, ignore);
            ignoringDoorPlayer = ignore;
        }

        bool DoorOverlapsPlayer()
        {
            foreach (var part in parts)
                if (Physics.ComputePenetration(part, part.transform.position, part.transform.rotation,
                    player, player.transform.position, player.transform.rotation, out _, out _)) return true;
            return false;
        }

        bool PlayerBlocksSwing(float nextAngle)
        {
            var motor=player;
            Vector3 centre=Pivot.parent.InverseTransformPoint(motor.bounds.center)-Pivot.localPosition;
            if(Mathf.Abs(centre.y-Leaf.localPosition.y)>(motor.height+Leaf.localScale.y)*.5f)return false;
            float padding=motor.radius+.16f;
            float halfDepth=Leaf.localScale.z*.5f;
            float minX=Leaf.localPosition.x-Leaf.localScale.x*.5f, maxX=minX+Leaf.localScale.x;
            if(Mathf.Abs(centre.z)<padding && centre.x>=minX-padding && centre.x<=maxX+padding)return true;
            float currentAngle=SwingAngle(BoundaryProgress,hinge.reverseSwing);
            float midAngle=(currentAngle+nextAngle)*.5f;
            float bearing=Mathf.Atan2(-centre.z,centre.x)*Mathf.Rad2Deg;
            float angle=Mathf.Clamp(midAngle+Mathf.DeltaAngle(midAngle,bearing),Mathf.Min(currentAngle,nextAngle),Mathf.Max(currentAngle,nextAngle));
            Vector3 local=Quaternion.Euler(0,-angle,0)*centre;
            float x=Mathf.Clamp(local.x,minX,maxX);
            float z=Mathf.Clamp(local.z,-halfDepth,halfDepth);
            if (new Vector2(local.x-x,local.z-z).sqrMagnitude<padding*padding) return true;

            // Handles project beyond the slab. Check both at the proposed closing angle.
            var turn = Quaternion.AngleAxis(nextAngle-currentAngle,Pivot.up);
            foreach (var part in parts)
            {
                if (!(part is SphereCollider)) continue;
                var knob = part.transform;
                var nextPosition = Pivot.position + turn * (knob.position - Pivot.position);
                if (Physics.ComputePenetration(part,nextPosition,turn * knob.rotation,
                    motor,motor.transform.position,motor.transform.rotation,out _,out _)) return true;
            }
            return false;
        }
    }
}
