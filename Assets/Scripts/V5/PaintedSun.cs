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
        [Tooltip("Seconds to cover two canvas widths at drift speed.")]
        [Min(1)] public float period = 36;

        ChapterRoom room;
        SentenceStateOutput emission;
        SentenceMotionOutput motion;
        Vector3 origin;
        Rect bounds, legacyArc;
        float startAngle;
        Vector2 direction;
        float brightness = 1, target = 1;
        bool driving;
        MaterialPropertyBlock discTint;
        static readonly int Tint = Shader.PropertyToID("_Color");
        public bool Lit => brightness > 0;
        internal float Brightness => brightness;

        void Awake()
        {
            origin = transform.localPosition;
            discTint = new MaterialPropertyBlock();
        }

        internal void Bind(ChapterRoom owner, FramedPainting artwork)
        {
            room = owner;
            bounds = artwork.GetSunBounds(origin, out legacyArc, out startAngle);
            float angle = Random.value * (2 * Mathf.PI);
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var registry = owner.Entry.Entities;
            emission = SentenceSceneBindings.BindLight(registry, this, this, () => room.Space,
                () => brightness, stateType: typeof(EmissionState));
            motion = SentenceMotionOutput.Bind(registry, this, () => room.Space, SentenceCapabilityCatalog.Default.position,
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
                Drift(Time.deltaTime);
            ApplyEmission();
        }

        void Drift(float dt)
        {
            Vector2 p = transform.localPosition;
            p += direction * (dt * 2 * bounds.width / Mathf.Max(1, period));
            if (p.x <= bounds.xMin || p.x >= bounds.xMax)
                direction.x = p.x <= bounds.xMin ? Mathf.Abs(direction.x) : -Mathf.Abs(direction.x);
            if (p.y <= bounds.yMin || p.y >= bounds.yMax)
                direction.y = p.y <= bounds.yMin ? Mathf.Abs(direction.y) : -Mathf.Abs(direction.y);
            Place(p);
        }
        void Place(Vector2 p) => transform.localPosition = new Vector3(Mathf.Clamp(p.x,bounds.xMin,bounds.xMax),
            Mathf.Clamp(p.y,bounds.yMin,bounds.yMax), origin.z);

        void ApplyEmission()
        {
            var runtime = room.Entry.sentenceRuntime;
            float boost = runtime.LampBoost(room.Space);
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
            public Vector2 position, direction;
        }
        MotionState ISentenceOutputState<MotionState>.CaptureState() => new MotionState {
            version = 3, position = transform.localPosition, direction = direction
        };
        public bool TryRestoreState(MotionState state)
        {
            if (!room) return false;
            if (state.version == 2)
            {
                if (!float.IsFinite(state.phase)) return false;
                float angle = startAngle + state.phase;
                float x = Mathf.Cos(angle);
                state.position = new Vector2(legacyArc.center.x + legacyArc.width * .5f * x,
                    legacyArc.yMin + legacyArc.height * (1 - x * x));
                state.direction = new Vector2(-legacyArc.width * .5f, 2 * legacyArc.height * x).normalized *
                    (Mathf.Sin(angle) >= 0 ? 1 : -1);
            }
            else if (state.version == 0 && float.IsFinite(state.phase))
            {
                float angle = state.phase;
                state.position = (Vector2)origin + new Vector2(-1.825f * (1 - Mathf.Cos(angle)), .95f * Mathf.Sin(angle));
                state.direction = new Vector2(-1.825f * Mathf.Sin(angle), .95f * Mathf.Cos(angle)).normalized;
            }
            else if (state.version != 1 && state.version != 3) return false;
            if (!DriftPose.Finite(state.position) || !DriftPose.Finite(state.direction) ||
                Mathf.Abs(state.direction.sqrMagnitude - 1) > .001f) return false;
            Place(state.position);
            direction = state.direction;
            return true;
        }
    }
}
