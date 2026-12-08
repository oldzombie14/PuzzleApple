using System;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    // A lift reads player proximity and power. Its frame remains collectible while the leaf is up.
    public sealed class PassageEntranceDoor : IlluminatedChargeDoor, IProgressBoundary
    {
        PassageJourney journey;
        CharacterController player;
        ProgressLock gate;
        DoorChargeMeter meter;
        Renderer leaf;
        ChargeDoorAppearance appearance;
        PassagePlatform platformAtDoor;
        internal BoxCollider Slab {get;private set;}
        internal static float GarageSpill(RoomLightStyle style)=>style.LampIntensity(.25f)*.82f;
        float width,height,outerRange;
        internal float BloomWeight(Transform eye) =>
            ChargeDoor.NicheBloomWeight(eye,transform.TransformPoint(Vector3.up * (height * .5f)));
        public float HalfDepth => Leaf.localScale.z * Slab.size.z * .5f;
        float BottomAt(float progress) => (height + ChargeDoor.OpenClearance) * Mathf.SmoothStep(0, 1, progress);
        public float Energy => meter ? meter.Charge : 0f;
        public float Progress { get; private set; }
        public Transform Leaf => leaf.transform;
        public Space ControlSpaces { get; private set; }
        public float Clearance => BottomAt(Progress);
        public float BoundaryProgress => Mathf.Clamp01(Clearance / height);
        public bool AllowsConnection => Progress > 0;
        public event Action BoundaryChanged;

        internal void Bind(PassageJourney owner,bool receivesPlatform,bool hasBracket)
        {
            journey = owner;
            width = journey.EndingDoor.width;
            height = journey.EndingDoor.height;
            float output=receivesPlatform || hasBracket ? GarageSpill(journey.LightStyle) : journey.LightStyle.LampIntensity(.19f);
            if (receivesPlatform) platformAtDoor = journey.Platform;
            outerRange = receivesPlatform ? Mathf.Max(journey.sensorRange,
                journey.platformSpeed * journey.sensorLiftSeconds + journey.Platform.Deck.transform.localScale.z * .5f + ChargeDoor.LeafDepth) : journey.sensorRange;
            player = journey.entry.player.GetComponent<CharacterController>();
            appearance=new ChargeDoorAppearance(transform,journey,"Lift slab",output,parts:GetComponent<ChargeDoorParts>());
            leaf=appearance.Slab;
            Slab=leaf.GetComponent<BoxCollider>();
            gate = GetComponentInChildren<ProgressLock>(true);
            float approachFloor = receivesPlatform ? journey.Platform.Deck.bounds.max.y - transform.position.y : 0;
            gate.passableProgress = Mathf.Clamp01((approachFloor + player.height + player.skinWidth) / height);
            gate.BindBoundary(this);
            ControlSpaces = gate.BoundarySpaces;
            meter = GetComponent<DoorChargeMeter>();
            GetComponent<DoorPowerSource>().Track(() => DoorGlow);
            meter.StartSettled();
            appearance.Draw(Energy,DoorGlow,1,false);
        }

        void OnDestroy()=>appearance?.Dispose();

        public static bool WithinSensor(Vector3 feet, float openingWidth, float openingHeight, float outside, float inside)
        {
            float lateral = Mathf.Max(0,Mathf.Abs(feet.x)-openingWidth*.5f);
            float range = feet.z < 0 ? outside : inside;
            return feet.y > -.45f && feet.y < openingHeight && lateral*lateral + feet.z*feet.z <= range*range;
        }

        void Update()
        {
            if (!journey.CanCycleDoor || !journey.entry.room.Opened || journey.entry.ConfirmingExit) return;
            var runtime=journey.entry.sentenceRuntime;
            bool boosted=runtime.HasIntent(SentenceAction.Illuminate,SentenceCapabilityCatalog.Default.light,ControlSpaces);
            AdvanceGlow();
            if(InSentenceRegion)meter.Advance(Time.deltaTime,boosted);
            appearance.Draw(Energy,DoorGlow,runtime.LampBoost(ControlSpaces),meter.Full && boosted);
            var feet = transform.InverseTransformPoint(journey.entry.player.transform.position);
            bool open = meter.Full && WithinSensor(feet, width, height, outerRange, journey.sensorRange);
            if (open && !gate.Unlocked) open = InSentenceRegion;
            float next = Mathf.MoveTowards(Progress, open ? 1 : 0, Time.deltaTime / journey.sensorLiftSeconds);
            if (next == Progress) return;
            if (next < Progress && Mathf.Abs(feet.z) < player.radius + HalfDepth && Mathf.Abs(feet.x) < width * .5f + player.radius
                && feet.y + player.height > BottomAt(next) && feet.y < height) return;
            if (next < Progress && platformAtDoor && platformAtDoor.BlocksDescent(this,transform.position.y + BottomAt(next))) return;
            Progress = next;
            appearance.SetRise(Clearance);
            BoundaryChanged?.Invoke();
        }

        public bool Owns(Collider hit) => appearance!=null && appearance.Owns(hit);
    }
}
