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
        float level, fadeAfter;
        public bool EmitsLight => level > 0;
        public void Bind(PlaygroundWorld owner)
        {
            world = owner;
            surface = GetComponent<Renderer>();
            original = new MaterialPropertyBlock();
            highlight = new MaterialPropertyBlock();
        }

        public void Preview(bool value)
        {
            if (previewing == value || !surface) return;
            previewing = value;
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
            world.SetAppliedFloorLight(Mathf.SmoothStep(0f, 1f, level));
        }
        void ClearLight()
        {
            if (level == 0) return;
            level = 0;
            if (world) world.SetAppliedFloorLight(0);
        }
        void OnDisable()
        {
            Preview(false);
            if (Region) Recover(0);
            ClearLight();
        }
    }
}
