using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PuzzleApple.V5
{
    public sealed class PaintedSun : MonoBehaviour, ISwitchableLight, IBrightenableLight,
        ISentenceOutputState<EmissionState>, ISentenceOutputState<PaintedSun.MotionState>
    {
        public SpriteRenderer disc;
        public Light2D sunlight;
        [Min(0)] public float intensity = 1.55f;
        [Tooltip("Diameter of the painted disc as a fraction of the sprite, excluding transparent padding.")]
        [Range(0, 1)] public float visibleDiscFraction = .75f;
        [Tooltip("Seconds for one complete trip across the sky and back.")]
        [Min(1)] public float period = 36;

        ChapterRoom room;
        SentenceStateOutput emission;
        SentenceMotionOutput motion;
        Vector3 origin;
        Rect arc;
        float startAngle, phase;
        const float FullTurn = 2 * Mathf.PI;
        float brightness = 1, target = 1;
        bool driving;
        MaterialPropertyBlock discTint;
        static readonly int Tint = Shader.PropertyToID("_Color");
        public bool Lit => brightness > 0;

        void Awake()
        {
            origin = transform.localPosition;
            discTint = new MaterialPropertyBlock();
        }

        internal void Bind(ChapterRoom owner, FramedPainting artwork)
        {
            room = owner;
            artwork.GetSunArc(origin, out arc, out startAngle);
            var registry = owner.Entry.Entities;
            emission = SentenceSceneBindings.BindLight(registry, this, this, () => owner.Space,
                () => brightness, stateType: typeof(EmissionState));
            motion = SentenceMotionOutput.Bind(registry, this, () => owner.Space, SentenceCapabilityCatalog.Default.position,
                move => move == SentenceMotion.Light, (move, group) => Lit, emits: () => Lit, stateType: typeof(MotionState));
        }

        public bool WouldChange(bool on) => brightness != (on ? 1 : 0);
        public bool Settling(bool on) => driving && WouldChange(on);
        public void SetOn(bool on) { target = on ? 1 : 0; driving = true; }
        public void Hold() { target = brightness; driving = false; }

        void Update()
        {
            if (!room) return;
            if (driving)
                brightness = SentenceStateOutput.Advance(brightness, target,
                    Time.unscaledDeltaTime / Mathf.Max(.01f, room.Entry.chamberLight.fadeDuration), emission);
            if (Lit && motion.HasMotion(SentenceMotion.Light) && Time.deltaTime > 0)
                PlaceOnArc(phase + FullTurn * Time.deltaTime / Mathf.Max(1, period));
            ApplyEmission();
        }

        void PlaceOnArc(float angle)
        {
            phase = Mathf.Repeat(angle, FullTurn);
            float x = Mathf.Cos(startAngle + phase);
            transform.localPosition = new Vector3(arc.center.x + arc.width * .5f * x,
                arc.yMin + arc.height * (1 - x * x), origin.z);
        }

        void ApplyEmission()
        {
            float boost = room.Entry.sentenceRuntime.LampBoost(room.Space);
            sunlight.intensity = intensity * brightness * boost;
            disc.color = new Color(1, 1, 1, brightness);
            float highlight = 1.15f * boost;
            disc.GetPropertyBlock(discTint);
            discTint.SetColor(Tint, new Color(highlight, highlight, highlight, 1));
            disc.SetPropertyBlock(discTint);
        }

        public EmissionState CaptureState() => new EmissionState(brightness);
        public bool TryRestoreState(EmissionState state)
        {
            if (!room || !state.Valid) return false;
            brightness = state.brightness;
            if (!driving) target = brightness;
            ApplyEmission();
            return true;
        }

        [System.Serializable]
        public struct MotionState
        {
            public int version;
            public float phase;
            public Vector2 position, direction; // Version 1 stored a bouncing disc's pose.
        }
        MotionState ISentenceOutputState<MotionState>.CaptureState() => new MotionState {
            version = 2, phase = phase
        };
        public bool TryRestoreState(MotionState state)
        {
            if (!room) return false;
            if (state.version == 2)
            {
                if (!float.IsFinite(state.phase)) return false;
                PlaceOnArc(state.phase);
                return true;
            }
            if (state.version == 0 && float.IsFinite(state.phase))
            {
                float angle = state.phase;
                state.position = (Vector2)origin + new Vector2(-1.825f * (1 - Mathf.Cos(angle)), .95f * Mathf.Sin(angle));
                state.direction = new Vector2(-1.825f * Mathf.Sin(angle), .95f * Mathf.Cos(angle)).normalized;
            }
            else if (state.version != 1) return false;
            if (!DriftPose.Finite(state.position) || !DriftPose.Finite(state.direction) ||
                Mathf.Abs(state.direction.sqrMagnitude - 1) > .001f) return false;
            // Older tracks have a different height. Keep their horizontal position and travel direction.
            float x = 2 * Mathf.InverseLerp(arc.xMin, arc.xMax, state.position.x) - 1;
            float angleOnArc = Mathf.Acos(x);
            PlaceOnArc((state.direction.x > 0 ? FullTurn - angleOnArc : angleOnArc) - startAngle);
            return true;
        }
    }
}
