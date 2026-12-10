using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    [DefaultExecutionOrder(-20)]
    public sealed class DoorStateEffects : MonoBehaviour, ISentenceOutputState<EmissionState>
    {
        public bool IsOn { get; private set; } = true;
        public bool IsOff => !IsOn;
        [Min(0)] public float fadeDuration=1.8f;
        public float Brightness {get;private set;}=1;
        bool transitionEnabled;
        public bool PassageEnabled => IsOn && door && door.Revealed;
        ThresholdDoor door;
        Light[] lights;
        bool[] lightDefaults;
        float[] lightIntensities;
        struct Surface { public Renderer renderer; public int index; public Color emission, tint; public MaterialPropertyBlock original, working; }
        readonly List<Surface> surfaces = new List<Surface>();
        bool initialized;
        float illuminated;
        float appliedLight;
        float dragPreview;
        public bool SentenceLit=>illuminated>0;
        internal bool EmitsAppliedOrSentenceLight => SentenceLit || appliedLight > 0;
        internal void SetAppliedLight(float value, float preview)
        {
            appliedLight = value;
            dragPreview = preview;
            if (initialized) ApplyAppearance();
        }
        public void SetIlluminated(float value)
        {
            if(illuminated==value)return;
            illuminated=value;
            if(initialized)ApplyAppearance();
        }
        void Awake()
        {
            door = GetComponent<ThresholdDoor>();
            lights = GetComponentsInChildren<Light>(true);
            lightDefaults = new bool[lights.Length];
            lightIntensities = new float[lights.Length];
            for (int i=0;i<lights.Length;i++){lightDefaults[i]=lights[i].enabled;lightIntensities[i]=lights[i].intensity;}
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var material=materials[i];
                    if (!material || !material.HasProperty("_EmissionColor")) continue;
                    var original=new MaterialPropertyBlock(); renderer.GetPropertyBlock(original,i);
                    var working=new MaterialPropertyBlock(); renderer.GetPropertyBlock(working,i);
                    var tint=original.HasColor("_BaseColor") ? original.GetColor("_BaseColor") : material.GetColor("_BaseColor");
                    surfaces.Add(new Surface {renderer=renderer,index=i,emission=material.GetColor("_EmissionColor"),tint=tint,original=original,working=working});
                }
            }
            initialized=true;
            ApplyAppearance();
        }
        public void SetState(bool on, bool off)
        {
            transitionEnabled=true;
            if (IsOn==on && IsOff==off && initialized) return;
            if(!on&&!off)return;
            IsOn=on&&!off;
            if(initialized) ApplyAppearance();
        }
        public EmissionState CaptureState() => new EmissionState(Brightness);
        public bool TryRestoreState(EmissionState state)
        {
            if (!initialized || !state.Valid) return false;
            Brightness = state.brightness;
            ApplyAppearance();
            return true;
        }
        public void HoldCurrentState()
        {
            transitionEnabled=false;
        }
        internal SentenceStateOutput DoorOutput;
        void Update()
        {
            if(!transitionEnabled)return;
            Brightness=fadeDuration>0?SentenceStateOutput.Advance(Brightness,IsOn?1:0,Time.unscaledDeltaTime/fadeDuration,DoorOutput):(IsOn?1:0);
            ApplyAppearance();
        }
        void ApplyAppearance()
        {
            float intensity=Mathf.SmoothStep(0,1,Brightness);
            for(int i=0;i<lights.Length;i++) if(lights[i]){lights[i].enabled=Brightness>0&&lightDefaults[i];lights[i].intensity=lightIntensities[i]*intensity;}
            foreach(var surface in surfaces)
            {
                if(!surface.renderer) continue;
                if (Brightness>=1 && !EmitsAppliedOrSentenceLight && dragPreview==0) { surface.renderer.SetPropertyBlock(surface.original,surface.index); continue; }
                var block=surface.working;
                block.SetColor("_BaseColor",Color.Lerp(surface.tint,Color.white,.42f*dragPreview));
                var baseEmission=surface.emission*intensity;
                float added=Mathf.Max(2f*illuminated,AppliedSurfaceLight.FrameGlow*appliedLight);
                block.SetColor("_EmissionColor",baseEmission+Color.white*added);
                if (dragPreview>0)
                {
                    // The authored HDR emission is already linear. SetColor would convert it again on hover.
                    Color neutral=Color.white*(baseEmission.grayscale+.23f*intensity);
                    var hover=Color.Lerp(baseEmission,neutral,.94f)+Color.white*added;
                    block.SetVector("_EmissionColor",Vector4.Lerp(block.GetVector("_EmissionColor"),hover,dragPreview));
                }
                surface.renderer.SetPropertyBlock(block,surface.index);
            }
        }
    }
}
