using UnityEngine;
using UnityEngine.Rendering;

namespace PuzzleApple.V5.Playground
{
    public sealed class AppliedFloorLight : PlayerLightUse
    {
        PlaygroundWorld world;
        MeshRenderer selection;
        Material selectionInk;
        Renderer floorSurface;
        Material original,emissive;
        MaterialPropertyBlock properties;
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
            if(!floorSurface)floorSurface=GetComponent<Renderer>();
            if(floorSurface.sharedMaterial.HasProperty("_AppliedFloorLight")){
                properties??=new MaterialPropertyBlock();
                floorSurface.GetPropertyBlock(properties);
                properties.SetFloat("_AppliedFloorLight",value);
                floorSurface.SetPropertyBlock(properties);
                return;
            }
            // The garden floor uses a native URP Lit material shared with the exhibit.
            if(!emissive){
                original=floorSurface.sharedMaterial;
                emissive=new Material(original);
                emissive.EnableKeyword("_EMISSION");
            }
            emissive.SetColor("_EmissionColor",original.GetColor("_EmissionColor")+Color.white*(.85f*value));
            floorSurface.sharedMaterial=value>0?emissive:original;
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
            if (emissive) Destroy(emissive);
            base.OnDestroy();
        }
    }
}
