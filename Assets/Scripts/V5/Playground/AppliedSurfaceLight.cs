using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    public sealed class AppliedSurfaceLight : PlayerLightUse
    {
        PlaygroundWorld world;
        DoorStateEffects threshold;
        bool isFrame;
        internal const float FrameGlow = .85f;
        float emissionStrength = .85f;
        float frameBoost = 1;
        Renderer surface;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock original, highlight;
        bool previewing;
        Material originalMaterial, emissive, soil;
        Color soilTint;
        internal void BindSoil(Material material)
        {
            soil = material;
            soilTint = soil.GetColor(BaseColor);
        }

        MaterialPropertyBlock properties;
        float level, fadeAfter;
        public bool EmitsLight => level > 0;
        public static AppliedSurfaceLight BindFloor(Collider ground, WorldEntry entry, PassageJourney.LightSpace space, PlaygroundWorld outdoor = null)
        {
            if (!ground.TryGetComponent<AppliedSurfaceLight>(out var floor))
                floor = ground.gameObject.AddComponent<AppliedSurfaceLight>();
            floor.world = outdoor;
            var properties = SentenceCapabilityCatalog.Default;
            SentenceEntity.Bind(entry.Entities, floor, floor, () => space)
                .WithProperty(properties.floor)
                .WithProperty(properties.light, () => floor.EmitsLight);
            return floor;
        }

        internal static AppliedSurfaceLight BindFrame(Transform frame, PlaygroundWorld outdoor)
        {
            if (!frame.TryGetComponent<AppliedSurfaceLight>(out var target))
                target = frame.gameObject.AddComponent<AppliedSurfaceLight>();
            target.isFrame = true;
            target.threshold = frame.GetComponent<DoorStateEffects>();
            target.surface = frame.GetComponentInChildren<Renderer>();
            if (!target.threshold)
            {
                var stone = outdoor.door.GetComponentInChildren<Renderer>().sharedMaterial;
                target.emissionStrength = stone.GetColor("_EmissionColor").grayscale + FrameGlow;
            }
            var catalog = SentenceCapabilityCatalog.Default;
            object endpoint = target.threshold ? (object)outdoor : target;
            SentenceEntity.Bind(outdoor.Entry.Entities, target, endpoint, () => PassageJourney.LightSpace.Playground)
                .WithProperty(catalog.door)
                .WithProperty(catalog.light, () => target.EmitsLight || (target.threshold && target.threshold.SentenceLit));
            return target;
        }

        internal void SetFrameBoost(float boost)
        {
            if (frameBoost == boost) return;
            frameBoost = boost;
            if (EmitsLight) RenderLevel(Mathf.SmoothStep(0, 1, level));
        }

        void Awake()
        {
            surface = GetComponent<Renderer>();
            original = new MaterialPropertyBlock();
            highlight = new MaterialPropertyBlock();
        }

        public void Preview(bool value)
        {
            if (previewing == value || !surface) return;
            previewing = value;
            if (threshold)
            {
                RenderLevel(Mathf.SmoothStep(0, 1, level));
                return;
            }
            if (soil)
            {
                soil.SetColor(BaseColor, value ? Color.Lerp(soilTint, Color.white, .2f) : soilTint);
                return;
            }
            if (!value)
            {
                surface.SetPropertyBlock(original.isEmpty ? null : original);
                return;
            }

            surface.GetPropertyBlock(original);
            surface.GetPropertyBlock(highlight);
            var tint = original.HasColor(BaseColor) ? original.GetColor(BaseColor) : surface.sharedMaterial.GetColor(BaseColor);
            var lighter = Color.Lerp(tint, Color.white, .20f);
            lighter.a = tint.a;
            highlight.SetColor(BaseColor, lighter);
            surface.SetPropertyBlock(highlight);
        }
        public bool Apply(WorldDropRegion region)
        {
            if (!Reserve(region)) return false;
            Preview(false);
            fadeAfter = 0;
            return true;
        }
        protected override void Restore(float delay, bool immediate)
        {
            Preview(false);
            fadeAfter = Time.unscaledTime + delay;
            if (immediate) ClearLight();
        }
        void Update()
        {
            float target = Region ? 1f : 0f;
            if (level == target || Time.unscaledTime < fadeAfter) return;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / IlluminationEffects.FadeSeconds);
            RenderLevel(Mathf.SmoothStep(0f, 1f, level));
        }
        void ClearLight()
        {
            if (level == 0) return;
            level = 0;
            RenderLevel(0);
        }
        void RenderLevel(float value)
        {
            if (threshold)
            {
                float hover = previewing ? 1f : Region ? 1f-value : 0f;
                threshold.SetAppliedLight(value*frameBoost, hover);
                return;
            }
            if (isFrame) value *= frameBoost;
            if(world){world.SetAppliedFloorLight(value);return;}
            if(soil){soil.SetFloat("_AppliedFloorLight",value);return;}
            if(surface.sharedMaterial.HasProperty("_AppliedFloorLight")){
                properties??=new MaterialPropertyBlock();
                surface.GetPropertyBlock(properties);
                properties.SetFloat("_AppliedFloorLight",value);
                surface.SetPropertyBlock(properties);
                return;
            }
            // Native lit surfaces use material emission.
            if(!emissive){
                originalMaterial=surface.sharedMaterial;
                emissive=new Material(originalMaterial);
                emissive.EnableKeyword("_EMISSION");
                if (isFrame) emissive.SetTexture("_EmissionMap", Texture2D.whiteTexture);
            }
            var emission=originalMaterial.GetColor("_EmissionColor")+Color.white*(emissionStrength*value);
            if (isFrame && QualitySettings.activeColorSpace==ColorSpace.Linear)
                emission=emission.linear;
            emissive.SetColor("_EmissionColor",emission);
            surface.sharedMaterial=value>0?emissive:originalMaterial;
        }
        void OnDisable()
        {
            Preview(false);
            if (Region) Recover(0);
            ClearLight();
        }
        protected override void OnDestroy()
        {
            if (emissive) Destroy(emissive);
            base.OnDestroy();
        }
    }
}
