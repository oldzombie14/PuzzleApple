using UnityEngine;

namespace PuzzleApple.V5
{
    public class BracketLamp : MonoBehaviour, ISwitchableLight, ISentenceOutputState<EmissionState>
    {
        PassageJourney journey;
        Renderer cube;
        Light lamp;
        bool targetOn, changing;
        float chargeLevel;
        MaterialPropertyBlock ink;
        internal SentenceStateOutput LightOutput;
        public float Brightness { get; private set; }
        public bool IsLit(Collider hit) => Brightness > 0 && hit && hit.transform == cube.transform;
        PassageJourney.LightSpace space;
        internal void BindLamp(PassageJourney owner,LampBody fixture)
        {
            journey=owner;
            space=PassageJourney.LightSpace.RailRoom;
            ink=new MaterialPropertyBlock();
            cube=fixture.surface;
            lamp=fixture.glow;
            var power=fixture.GetComponent<DoorPowerSource>();
            chargeLevel=power.Brightness;
            targetOn=chargeLevel>0;
            ApplyLevel(chargeLevel);
            power.Track(() => chargeLevel);
        }

        void ApplyLevel(float level)
        {
            Brightness = level;
            float boost = journey.entry.sentenceRuntime ? journey.entry.sentenceRuntime.LampBoost(space) : 1;
            ink.Clear();
            ink.SetColor("_BaseColor", Color.Lerp(Color.gray * .24f, Color.white, level));
            ink.SetColor("_EmissionColor", Color.white * (level * boost * 1.4f));
            cube.SetPropertyBlock(ink);
            float output = PassageEntranceDoor.GarageSpill(journey.LightStyle) * .32f;
            lamp.intensity = output * level * boost;
            lamp.range = journey.LightStyle.LampRange(output * boost);
        }
        protected void Update()
        {
            if (!journey || !journey.enabled) return;
            float next = changing ? RoomLighting.AdvanceLevel(Brightness, targetOn ? 1 : 0,
                ObservationTime.DeltaTime / Mathf.Max(.01f, journey.lightFadeDuration), LightOutput?.FinishFraction ?? 0) : Brightness;
            ApplyLevel(next);
            if (!Settling(targetOn)) changing = false;
            float available = Mathf.InverseLerp(.12f, 1f, Brightness);
            chargeLevel = Mathf.MoveTowards(chargeLevel, available, Time.deltaTime / (journey.lightFadeDuration + .55f));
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
