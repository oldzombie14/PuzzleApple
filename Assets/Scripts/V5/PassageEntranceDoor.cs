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
        RailChargeRoom supply;
        Renderer leaf;
        ChargeDoorAppearance appearance;
        PassagePlatform platformAtDoor;
        internal BoxCollider Slab {get;private set;}
        internal const float CubeShare=.14f;
        float cubeCharge;
        internal static float GarageSpill(RoomLightStyle style)=>style.LampIntensity(.25f)*.82f;
        float width,height,outerRange;
        internal float BloomWeight(Transform eye) =>
            ChargeDoor.NicheBloomWeight(eye,transform.TransformPoint(Vector3.up * (height * .5f)));
        public float HalfDepth => Leaf.localScale.z * Slab.size.z * .5f;
        float BottomAt(float progress) => (height + ChargeDoor.OpenClearance) * Mathf.SmoothStep(0, 1, progress);
        public float Energy { get; private set; }
        public float Progress { get; private set; }
        public Transform Leaf => leaf.transform;
        public Space ControlSpaces { get; private set; }
        public float Clearance => BottomAt(Progress);
        public float BoundaryProgress => Mathf.Clamp01(Clearance / height);
        public bool AllowsConnection => Progress > 0;
        public event Action BoundaryChanged;

        public static PassageEntranceDoor Build(PassageJourney journey, string name, float z,
            string lockName, RailChargeRoom supply = null, bool receivesPlatform = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(journey.Root, false);
            root.localPosition = Vector3.forward * z;
            var door = root.gameObject.AddComponent<PassageEntranceDoor>();
            door.journey = journey;
            door.width = journey.EndingDoor.width;
            door.height = journey.EndingDoor.height;
            door.supply = supply;
            float output=receivesPlatform || supply ? GarageSpill(journey.LightStyle) : journey.LightStyle.LampIntensity(.19f);
            if (receivesPlatform) door.platformAtDoor = journey.Platform;
            door.outerRange = receivesPlatform ? Mathf.Max(journey.sensorRange,
                journey.platformSpeed * journey.sensorLiftSeconds + journey.Platform.Deck.transform.localScale.z * .5f + ChargeDoor.LeafDepth) : journey.sensorRange;
            door.player = journey.entry.player.GetComponent<CharacterController>();
            door.appearance=new ChargeDoorAppearance(root,journey,"Lift slab",output);
            door.leaf=door.appearance.Slab;
            door.Slab=door.leaf.GetComponent<BoxCollider>();
            door.gate = Instantiate(Resources.Load<ProgressLock>("V5/" + lockName), root, false);
            float approachFloor = receivesPlatform ? journey.Platform.Deck.bounds.max.y - root.position.y : 0;
            door.gate.passableProgress = Mathf.Clamp01((approachFloor + door.player.height + door.player.skinWidth) / door.height);
            door.gate.BindBoundary(door);
            door.ControlSpaces = door.gate.BoundarySpaces;
            door.Energy = supply ? 1-CubeShare : 1f;
            door.appearance.Draw(door.Energy,door.DoorGlow,1,false);
            return door;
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
            var style=journey.EndingDoor;
            if (supply && InSentenceRegion)
            {
                // The bracket starts supplying after ignition, then fills its share behind the lamp.
                float available=Mathf.InverseLerp(.12f,1,supply.Brightness);
                cubeCharge=Mathf.MoveTowards(cubeCharge,available,Time.deltaTime/(journey.lightFadeDuration+.55f));
            }
            float target=LightHeld?(supply?Mathf.Lerp(1-CubeShare,1,cubeCharge):1):0;
            var runtime=journey.entry.sentenceRuntime;
            bool boosted=runtime.HasIntent(SentenceAction.Illuminate,SentenceCapabilityCatalog.Default.light,ControlSpaces);
            float rate=target>Energy?style.chargeRate*(boosted?style.bonus:1):style.decayRate;
            if(InSentenceRegion)Energy=Mathf.MoveTowards(Energy,target,Time.deltaTime*rate);
            AdvanceGlow();
            appearance.Draw(Energy,DoorGlow,runtime.LampBoost(ControlSpaces),Energy==1 && boosted);
            var feet = transform.InverseTransformPoint(journey.entry.player.transform.position);
            bool open = Energy >= 1 && WithinSensor(feet, width, height, outerRange, journey.sensorRange);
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
