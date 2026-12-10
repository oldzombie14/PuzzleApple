using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    public sealed class AppliedFloorLight : PlayerLightUse
    {
        PlaygroundWorld world;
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
        public static AppliedFloorLight Bind(Collider ground, WorldEntry entry, PassageJourney.LightSpace space, PlaygroundWorld outdoor = null)
        {
            if (!ground.TryGetComponent<AppliedFloorLight>(out var floor))
                floor = ground.gameObject.AddComponent<AppliedFloorLight>();
            floor.world = outdoor;
            var properties = SentenceCapabilityCatalog.Default;
            SentenceEntity.Bind(entry.Entities, floor, floor, () => space)
                .WithProperty(properties.floor)
                .WithProperty(properties.light, () => floor.EmitsLight);
            return floor;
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
            }
            emissive.SetColor("_EmissionColor",originalMaterial.GetColor("_EmissionColor")+Color.white*(.85f*value));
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
