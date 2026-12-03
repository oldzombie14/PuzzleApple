using UnityEngine;
using UnityEngine.Rendering;

namespace PuzzleApple.V5.Playground
{
    public sealed class AppliedFloorLight : PlayerLightUse
    {
        PlaygroundWorld world;
        MeshRenderer selection;
        Material selectionInk;
        float level, fadeAfter;
        public bool EmitsLight => level > 0;
        public void Bind(PlaygroundWorld owner) => world = owner;

        public void Preview(bool value)
        {
            if (!selection && value)
            {
                var overlay = new GameObject("Floor selection hatch");
                overlay.transform.SetParent(transform, false);
                overlay.layer = gameObject.layer;
                overlay.AddComponent<MeshFilter>().sharedMesh = GetComponent<MeshFilter>().sharedMesh;
                selection = overlay.AddComponent<MeshRenderer>();
                selection.shadowCastingMode = ShadowCastingMode.Off;
                selection.receiveShadows = false;
                selectionInk = new Material(Resources.Load<Shader>("V5/FloorSelection"));
                selection.sharedMaterial = selectionInk;
            }
            if (selection && selection.enabled != value) selection.enabled = value;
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
        protected override void OnDestroy()
        {
            if (selectionInk) Destroy(selectionInk);
            base.OnDestroy();
        }
    }
}
