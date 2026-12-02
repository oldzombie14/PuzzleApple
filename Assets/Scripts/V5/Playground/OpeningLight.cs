using UnityEngine;
using UnityEngine.Events;

namespace PuzzleApple.V5.Playground
{
    public enum LightLevelState { Off, InBetween, On }
    public sealed class OpeningLight : MonoBehaviour, ISentenceOutputState<EmissionState>
    {
        internal SentenceStateOutput LightOutput;
        public Renderer surface;
        public Light glow;
        [Tooltip("动态灯共用全局灯的材质与亮度，避免每盏灯复制材质。")]
        public OpeningLight appearanceSource;
        [System.NonSerialized] public bool illuminate = true;
        public const float PlaygroundPointIntensity=.7f, PlaygroundPointRange=2.5f;
        [System.NonSerialized] public float localOutput=PlaygroundPointIntensity;
        public Color LitEmission => emission;
        public Color LitBaseColor => onColor;
        public Material AppearanceMaterial => runtimeMaterial;
        public bool initiallyOff;
        public Color offColor = Color.black;
        [Min(0)] public float transitionDuration = 1.2f;
        public UnityEvent<bool> stateChanged = new UnityEvent<bool>();
        public float Brightness => appearanceSource ? appearanceSource.Brightness : brightness;
        public bool EmitsLight => Brightness * RevealAmount > 0;
        public bool IsOn => Brightness >= 1;
        public bool IsOff => Brightness <= 0;
        public LightLevelState CurrentState => IsOn ? LightLevelState.On : IsOff ? LightLevelState.Off : LightLevelState.InBetween;
        public bool TargetOn => appearanceSource ? appearanceSource.TargetOn : targetOn;
        public bool TransitionEnabled => appearanceSource ? appearanceSource.TransitionEnabled : transitionEnabled;
        bool targetOn = true, transitionEnabled;
        Material runtimeMaterial;
        Color emission, onColor;
        float brightness = 1, onLightIntensity;
        NightEnvironment environment;
        MaterialPropertyBlock revealProperties;
        float revealStart, revealDuration;
        bool revealing;
        const float LocalGlowFadeDuration = .35f;
        float localGlowAmount;
        public float RevealAmount { get; private set; } = 1;
        public void BeginReveal(Material material, float start, float duration)
        {
            revealStart=start; revealDuration=Mathf.Max(.01f,duration); revealing=true;
            RevealAmount=0;
            localGlowAmount=0;
            surface.sharedMaterial=material;
            if(revealProperties==null)revealProperties=new MaterialPropertyBlock();
            ApplyReveal();
            if(glow){glow.intensity=0;glow.enabled=false;}
        }
        public void SetReveal(Material transparent,float amount)
        {
            surface.sharedMaterial=transparent;
            RevealAmount=amount;
            if(revealProperties==null)revealProperties=new MaterialPropertyBlock();
            ApplyReveal();
        }
        void ApplyReveal()
        {
            ApplyRevealProperties(surface,appearanceSource.AppearanceMaterial,revealProperties,RevealAmount);
        }
        internal static void ApplyRevealProperties(Renderer target,Material source,MaterialPropertyBlock properties,float visibility)
        {
            var color=source.GetColor("_BaseColor");color.a=visibility;
            properties.SetColor("_BaseColor",color);
            // URP stores HDR emission in linear space. SetColor would convert it a second time.
            properties.SetVector("_EmissionColor",(Vector4)source.GetColor("_EmissionColor")*visibility);
            properties.SetColor("_SpecColor",source.GetColor("_SpecColor")*visibility);
            target.SetPropertyBlock(properties);
        }
        void Awake()
        {
            if (!surface) surface = GetComponent<Renderer>();
            if (appearanceSource)
            {
                if(!revealing)surface.sharedMaterial = appearanceSource.AppearanceMaterial;
                return;
            }
            runtimeMaterial = surface.material;
            environment=FindFirstObjectByType<NightEnvironment>();
            emission = runtimeMaterial.GetColor("_EmissionColor");
            onColor = runtimeMaterial.GetColor("_BaseColor");
            // Explicit specular control lets reflections fade with the lamp as well.
            runtimeMaterial.SetFloat("_WorkflowMode", 0);
            runtimeMaterial.EnableKeyword("_SPECULAR_SETUP");
            runtimeMaterial.SetColor("_SpecColor", new Color(.04f, .04f, .04f, 1));
            if (glow) onLightIntensity = glow.intensity;
            if(initiallyOff){brightness=0;targetOn=false;ApplyAppearance();}
        }
        public void SetOn(bool value)
        {
            if (appearanceSource) return;
            if (targetOn == value && transitionEnabled) return;
            targetOn = value;
            transitionEnabled = true;
            if (transitionDuration <= 0) { brightness = value ? 1 : 0; ApplyAppearance(); }
            stateChanged.Invoke(value);
        }
        internal bool CanRestoreBrightness => !appearanceSource && runtimeMaterial;
        public EmissionState CaptureState() => new EmissionState(Brightness);
        public bool TryRestoreState(EmissionState state)
        {
            if (!CanRestoreBrightness || !state.Valid) return false;
            brightness = state.brightness;
            ApplyAppearance();
            return true;
        }
        public void HoldCurrentState() { transitionEnabled = false; }
        void Update()
        {
            if (appearanceSource)
            {
                if(revealing)
                {
                    RevealAmount=Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-revealStart)/revealDuration));
                    ApplyReveal();
                    if(RevealAmount>=1)
                    {
                        revealing=false;surface.SetPropertyBlock(null);
                        surface.sharedMaterial=appearanceSource.AppearanceMaterial;
                    }
                }
                if (glow)
                {
                    // Nearby-light budget changes must fade too, even after the body is revealed.
                    localGlowAmount=Mathf.MoveTowards(localGlowAmount,illuminate?1:0,
                        Time.unscaledDeltaTime/LocalGlowFadeDuration);
                    glow.intensity = Mathf.SmoothStep(0, 1, appearanceSource.brightness) * localOutput * RevealAmount * appearanceSource.lampMultiplier
                        * Mathf.SmoothStep(0,1,localGlowAmount);
                    glow.enabled = glow.intensity>0;
                }
                return;
            }
            if (!transitionEnabled) return;
            // The sky leads both directions; the lamp then overlaps it with a slower fade.
            if(environment&&environment.lamp==this&&transitionDuration>0&&
                (targetOn?environment.NightBlend>.8f:environment.NightBlend<.2f))return;
            float target = targetOn ? 1 : 0;
            if (brightness == target) return;
            brightness = transitionDuration > 0
                ? RoomLighting.AdvanceLevel(brightness, target, Time.unscaledDeltaTime / transitionDuration,LightOutput?.FinishFraction??0) : target;
            ApplyAppearance();
        }
        float lampMultiplier=1;
        public void SetLampMultiplier(float value)
        {
            if(lampMultiplier==value)return;
            lampMultiplier=value;
            ApplyAppearance();
        }
        void ApplyAppearance()
        {
            float eased = Mathf.SmoothStep(0, 1, brightness);
            runtimeMaterial.SetColor("_EmissionColor", Color.Lerp(Color.black, emission, eased)*lampMultiplier);
            runtimeMaterial.SetColor("_BaseColor", Color.Lerp(offColor, onColor, eased));
            runtimeMaterial.SetColor("_SpecColor", new Color(.04f, .04f, .04f, 1) * eased);
            if (glow) { glow.intensity = onLightIntensity * eased * lampMultiplier; glow.enabled = brightness > 0; }
        }
        void OnDestroy() { if (runtimeMaterial) Destroy(runtimeMaterial); }
    }
}
