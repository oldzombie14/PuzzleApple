using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class RailChargeRoom : MonoBehaviour, ISwitchableLight, ISentenceOutputState<EmissionState>
    {
        public const float Depth = 13, TrackDepth = 7;
        PassageJourney journey;
        Renderer cube;
        Light lamp;
        bool targetOn, changing;
        MaterialPropertyBlock ink;
        readonly System.Collections.Generic.HashSet<Collider> floors = new System.Collections.Generic.HashSet<Collider>();
        internal SentenceStateOutput LightOutput;
        internal Material Surface => journey.roomMaterial;
        public float Brightness { get; private set; }
        public bool IsLit(Collider hit) => Brightness > 0 && hit && hit.transform == cube.transform;
        public bool IsFloor(Collider hit) => floors.Contains(hit);
        public Vector3 SafeLanding => journey.Root.TransformPoint(new Vector3(journey.PathWidth * .5f + 1.15f, .08f, journey.GarageStart + 3));

        internal void Bind(PassageJourney owner,ChapterOneLayout layout)
        {
            journey=owner;
            ink=new MaterialPropertyBlock();
            cube=layout.garageLamp.surface;
            lamp=layout.garageLamp.glow;
            foreach(var floor in layout.garageFloors)floors.Add(floor);
            ApplyLevel(0);
        }

        void ApplyLevel(float level)
        {
            Brightness = level;
            float boost = journey.entry.sentenceRuntime ? journey.entry.sentenceRuntime.LampBoost(PassageJourney.LightSpace.RailRoom) : 1;
            ink.Clear();
            ink.SetColor("_BaseColor", Color.Lerp(Color.gray * .24f, Color.white, level));
            ink.SetColor("_EmissionColor", Color.white * (level * boost * 1.4f));
            cube.SetPropertyBlock(ink);
            float output = PassageEntranceDoor.GarageSpill(journey.LightStyle) * .32f;
            lamp.intensity = output * level * boost;
            lamp.range = journey.LightStyle.LampRange(output * boost);
        }
        void Update()
        {
            if (!journey || !journey.enabled) return;
            float next = changing ? RoomLighting.AdvanceLevel(Brightness, targetOn ? 1 : 0,
                Time.unscaledDeltaTime / Mathf.Max(.01f, journey.lightFadeDuration), LightOutput?.FinishFraction ?? 0) : Brightness;
            ApplyLevel(next);
            if (!Settling(targetOn)) changing = false;
        }
        public bool WouldChange(bool on) => Settling(on);
        public bool Settling(bool on) => Brightness != (on ? 1 : 0);
        public void SetOn(bool on) { targetOn = on; changing = true; }
        public void Hold() => changing = false;
        public EmissionState CaptureState() => new EmissionState(Brightness);
        public bool TryRestoreState(EmissionState state)
        {
            if (!cube || !state.Valid) return false;
            Hold();
            ApplyLevel(state.brightness);
            return true;
        }
    }
}
