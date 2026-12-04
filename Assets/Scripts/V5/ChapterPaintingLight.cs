using UnityEngine;
using PuzzleApple.V5.Cognition;

namespace PuzzleApple.V5
{
    public sealed class ChapterPaintingLight : MonoBehaviour
    {
        public Light spot;
        public Renderer lens;
        public Renderer liner;
        public int linerMaterialIndex;
        public bool swing;
        [Range(0,45)] public float amplitude=20;
        [Min(.1f)] public float halfPeriod=3;
        Quaternion resting;
        float phase, initialIntensity;
        Color emission, lensColor, linerEmission, linerColor;
        MaterialPropertyBlock ink;
        public bool Lit => spot && spot.intensity>0;

        void Awake()
        {
            resting=transform.localRotation;
            initialIntensity=spot.intensity;
            emission=lens.sharedMaterial.GetColor("_EmissionColor");
            lensColor=lens.sharedMaterial.GetColor("_BaseColor");
            if (liner)
            {
                var material = liner.sharedMaterials[linerMaterialIndex];
                linerEmission = material.GetColor("_EmissionColor");
                linerColor = material.GetColor("_BaseColor");
            }
            ink=new MaterialPropertyBlock();
        }
        internal float Phase => phase;
        internal void RestorePhase(float value)
        {
            phase = value;
            if (swing) transform.localRotation = resting * Quaternion.Euler(amplitude * Mathf.Sin(phase), 0, 0);
        }
        public void Tick(bool moving)
        {
            if(swing && moving && Lit){
                RestorePhase(phase + Mathf.PI * Time.deltaTime / halfPeriod);
            }
            lens.GetPropertyBlock(ink);
            float level=Mathf.Clamp01(spot.intensity/Mathf.Max(.001f,initialIntensity));
            ink.SetColor("_EmissionColor",emission*level);
            ink.SetColor("_BaseColor",Color.Lerp(Color.gray*.05f,lensColor,level));
            lens.SetPropertyBlock(ink);
            if (liner)
            {
                liner.GetPropertyBlock(ink,linerMaterialIndex);
                ink.SetColor("_EmissionColor",linerEmission*level);
                ink.SetColor("_BaseColor",Color.Lerp(Color.gray*.05f,linerColor,level));
                liner.SetPropertyBlock(ink,linerMaterialIndex);
            }
        }
    }
}
