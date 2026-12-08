using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PuzzleApple.V5
{
    [DefaultExecutionOrder(250)]
    public sealed class WhiteAscent : MonoBehaviour
    {
        [Min(.1f)] public float whiteBlendHeight=3.2f;
        public float totalRise => baseY;
        [Min(0)] public float whiteStartHeight;
        internal const float StairStart=2f;
        public bool showHorizon=true;
        [Range(.5f,4)] public float outlinePixels=1.8f;
        [Range(0,120)] public int starCount=64;
        [Min(1)] public float fallRecoveryDepth=8;
        public AudioClip igniteClip,swellClip,flashClip;
        [Range(0,1)] public float igniteVolume=.22f;
        public bool Completed {get;private set;}
        public bool Playing {get;private set;}
        public float WhiteAmount {get;private set;}
        [field: SerializeField] public Transform Symbol {get;private set;}
        [field: SerializeField] public Transform Landing {get;private set;}
        [SerializeField] BoxCollider slope;
        internal bool IsFloor(Collider hit)=>hit==slope || Landing && hit.transform==Landing;
        public float TopZ {get;private set;}
        ChargeDoor door;
        PassageJourney journey;
        Material steps,mark,haze,rippleInk,veilMaterial;
        public AscentStars Stars {get;private set;}
        Renderer veil;
        Transform horizon;
        [SerializeField] Transform plinth;
        readonly LineRenderer[] symbolRipples=new LineRenderer[2];
        AltarParticles particles;

        Volume volume,daylight;
        Bloom stairBloom;
        LiftGammaGain stairGain;
        VolumeProfile profile,daylightProfile;
        ColorAdjustments exposure;
        Camera cam;
        float time,baseY;
        Vector3 symbolHome;
        Quaternion symbolRotation;
        internal void Bind(PassageJourney j,ChargeDoor d,ChapterOneLayout layout)
        {
            journey=j;door=d;cam=j.entry.player.view.GetComponent<Camera>();
            float stairWidth=d.MouthWidth;
            steps=layout.Animate(Landing.GetComponent<Renderer>().sharedMaterial);
            steps.SetFloat("_InkPixels",outlinePixels);
            var rampTop=slope.center+new Vector3(0,slope.size.y*.5f,slope.size.z*.5f);
            TopZ=transform.InverseTransformPoint(slope.transform.TransformPoint(rampTop)).z;
            baseY=Landing.localPosition.y+Landing.localScale.y*.5f;
            symbolHome=Symbol.localPosition;
            symbolRotation=Symbol.localRotation;
            mark=layout.Animate(Symbol.GetComponent<Renderer>().sharedMaterial);
            haze=new Material(Resources.Load<Shader>("V5/AscentInk"));haze.SetColor("_Face",new Color(.94f,.93f,.92f));haze.SetColor("_Edge",new Color(.8f,.79f,.78f));
            // Mask the black room exteriors behind the first step as the stair enters daylight.
            var backdrop=GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name="Fading lower world";backdrop.transform.SetParent(transform,false);
            backdrop.transform.localPosition=Vector3.forward*(d.LeafZ+.32f);
            backdrop.transform.localScale=Vector3.one*(cam.farClipPlane*3);
            var backCollider=backdrop.GetComponent<Collider>();backCollider.enabled=false;Destroy(backCollider);
            veilMaterial=new Material(Resources.Load<Shader>("V5/AscentVeil"));
            veil=backdrop.GetComponent<Renderer>();veil.sharedMaterial=veilMaterial;veil.enabled=false;
            veil.shadowCastingMode=ShadowCastingMode.Off;
            horizon=new GameObject("White horizon",typeof(LineRenderer)).transform;
            horizon.SetParent(transform,false);horizon.localPosition=new Vector3(0,baseY-4,TopZ);
            var line=horizon.GetComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;line.positionCount=128;line.widthMultiplier=.08f;line.sharedMaterial=haze;
            for(int i=0;i<line.positionCount;i++){
                float angle=i*Mathf.PI*2/line.positionCount;
                line.SetPosition(i,new Vector3(Mathf.Cos(angle)*110,0,Mathf.Sin(angle)*110));
            }
            horizon.gameObject.SetActive(false);
            var starMesh=j.Stars.GetComponentInChildren<MeshFilter>(true);
            Stars=new GameObject("Ascent stars").AddComponent<AscentStars>();
            Stars.transform.SetParent(transform,false);
            Stars.Build(starMesh,starCount,stairWidth,StairStart,TopZ,baseY,journey);
            rippleInk=new Material(starMesh.GetComponent<Renderer>().sharedMaterial);
            rippleInk.SetVector("_CorridorAxis",Vector4.zero);
            rippleInk.SetFloat("_FogInfluence",0);
            rippleInk.SetColor("_EmissionColor",Color.black);
            rippleInk.SetColor("_BaseColor",new Color(.08f,.08f,.08f,.72f));
            for(int i=0;i<symbolRipples.Length;i++){
                var ring=new GameObject("Altar ripple",typeof(LineRenderer)).GetComponent<LineRenderer>();
                ring.transform.SetParent(transform,false);ring.transform.localPosition=Symbol.localPosition;
                ring.useWorldSpace=false;ring.loop=true;ring.positionCount=64;ring.widthMultiplier=.018f;ring.sharedMaterial=rippleInk;
                for(int k=0;k<64;k++){float angle=Mathf.PI*k/32;ring.SetPosition(k,new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0));}
                ring.enabled=false;symbolRipples[i]=ring;
            }
            particles=Symbol.gameObject.AddComponent<AltarParticles>();
            particles.Build(starMesh.sharedMesh,j.lampMaterial);

            // The room's wide bloom would spill across the black tread edges and stars on white.
            var upperLight=new GameObject("White stair daylight");upperLight.transform.SetParent(transform,false);
            daylight=upperLight.AddComponent<Volume>();daylight.isGlobal=true;daylight.priority=110;daylight.weight=0;
            daylightProfile=ScriptableObject.CreateInstance<VolumeProfile>();daylight.sharedProfile=daylightProfile;
            stairBloom=daylightProfile.Add<Bloom>();stairBloom.intensity.Override(.8f);stairBloom.scatter.Override(.6f);stairBloom.threshold.Override(1.1f);
            stairGain=daylightProfile.Add<LiftGammaGain>();stairGain.gain.Override(new Vector4(1,1,1,0));
            volume=gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=120;profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;
            exposure=profile.Add<ColorAdjustments>();exposure.postExposure.Override(0);
            var bloom=profile.Add<Bloom>();bloom.intensity.Override(2);bloom.threshold.Override(1.1f);volume.weight=0;
        }
        public bool LookingAtSymbol(){
            if(Completed || Playing || !journey.enabled || door.Paused || !journey.entry.player.CanInteractWithWorld)return false;
            var eye=journey.entry.player.view;
            return Physics.Raycast(eye.position,eye.forward,out var hit,5,~0,QueryTriggerInteraction.Ignore) && hit.collider.transform==Symbol;
        }
        public bool Ignite(){
            if(!LookingAtSymbol())return false;
            journey.entry.UnderstandLight();
            StartCoroutine(Depart(true));return true;
        }
        void LateUpdate(){
            if(!door || !journey.enabled){if(daylight)daylight.weight=0;return;}
            time+=Time.deltaTime;
            if(!Completed && !Playing){
                Symbol.localRotation=symbolRotation*Quaternion.Euler(0,20*Mathf.Sin(time*.6f),0);
                Symbol.localPosition=symbolHome+Vector3.up*(.1f*Mathf.Sin(time*1.4f));
            }
            if(door.Paused){daylight.weight=0;return;}
            var eye=journey.entry.player.view;
            var local=transform.InverseTransformPoint(eye.position);
            var feet=transform.InverseTransformPoint(journey.entry.player.transform.position);
            if(!Playing && !door.Stunned && feet.z>door.LeafZ && feet.y < -fallRecoveryDepth)door.RecoverFromFall();
            bool upstairs=local.z>door.LeafZ && Mathf.Abs(local.x)<door.width;
            float heightAlongFlight=baseY*Mathf.InverseLerp(StairStart,TopZ,local.z);
            var threshold=whiteStartHeight>0?whiteStartHeight:(baseY-whiteBlendHeight)*.5f;
            WhiteAmount=upstairs && !Completed?Mathf.SmoothStep(0,1,Mathf.InverseLerp(threshold,threshold+whiteBlendHeight,heightAlongFlight)):0;
            if(!Playing){
                daylight.weight=upstairs?Mathf.SmoothStep(0,1,Mathf.InverseLerp(door.LeafZ,2.5f,local.z)):0;
                stairBloom.threshold.value=Mathf.Lerp(1.1f,1.8f,WhiteAmount);
                stairGain.gain.value=new Vector4(1,1,1,.7f*WhiteAmount);
            }
            Stars.Draw(eye,WhiteAmount,time,upstairs || (journey.InSecondRoom && door.Lift>.02f));
            veil.enabled=WhiteAmount>0;veilMaterial.SetFloat("_Amount",WhiteAmount);
            if(WhiteAmount>0){
                cam.backgroundColor=Color.Lerp(Color.black,Color.white,WhiteAmount);
                RenderSettings.fogColor=Color.Lerp(Color.black,Color.white,WhiteAmount);
                RenderSettings.fogDensity=Mathf.Lerp(RenderSettings.fogDensity,.065f,WhiteAmount);
                RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,Color.white,WhiteAmount);
            }
            horizon.gameObject.SetActive(showHorizon && WhiteAmount>.98f);
            if(Completed && !Playing && upstairs && local.y>baseY && local.z>=TopZ+.6f)StartCoroutine(Depart(false));
        }
        IEnumerator IgniteSymbol(){
            var p=journey.entry.player;
            var voice=door.GetComponent<AudioSource>();
            if(igniteClip)journey.entry.feedback.PlaySymbolCollect(igniteClip,igniteVolume);
            if(swellClip)voice.PlayOneShot(swellClip);
            var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(Symbol.position-p.view.position,Vector3.up));
            particles.Ignite();
            foreach(var ring in symbolRipples){
                ring.transform.position=Symbol.position;
                ring.transform.rotation=Quaternion.LookRotation(Symbol.position-p.view.position,p.view.up);
            }

            for(float t=0;t<2.8f;t+=ObservationTime.DeltaTime){
                float k=Mathf.SmoothStep(0,1,t/2.8f);
                for(int i=0;i<symbolRipples.Length;i++){
                    float u=(t-.24f*i)/1.35f;
                    var ripple=symbolRipples[i];bool active=u>=0 && u<1;
                    if(active && !ripple.enabled)particles.Scatter(p.view,i);
                    ripple.enabled=active;
                    ripple.transform.localScale=Vector3.one*Mathf.Lerp(.06f,1.35f,u);
                    ripple.widthMultiplier=.028f*(1-Mathf.Clamp01(u));
                }
                // Retain the stair gain through ignition; only the white flash adds exposure.
                volume.weight=0;daylight.weight=1;
                mark.SetColor("_Face",Color.white*(1+5*k));mark.SetColor("_Edge",Color.Lerp(Color.black,Color.white,k));
                Symbol.rotation=Quaternion.Slerp(Symbol.rotation,facing,ObservationTime.DeltaTime*3);
                yield return null;
            }
            if(flashClip)voice.PlayOneShot(flashClip);
        }

        internal IEnumerator ArrivePlayground(){
            var route=journey.entry.playground;
            yield return route.Prepare();
            if(!route.Prepared)yield break;
            route.ArriveFromAscent();
            route.World.ChapterOneWord.SetCompleted();
            Completed=true;WhiteAmount=0;veil.enabled=false;plinth.gameObject.SetActive(false);Symbol.gameObject.SetActive(false);horizon.gameObject.SetActive(false);
        }

        IEnumerator Depart(bool first){
            var entry=journey.entry;
            if(entry.playground.Transitioning)yield break;
            Playing=true;
            try{
                yield return entry.playground.Transitions.Run(entry,first?Color.white:Color.black,first?.8f:.2f,first?3:.2f,
                    ArrivePlayground(),first?IgniteSymbol():null,first?UpdateFlash:null,first?.6f:0);
            }finally{
                volume.weight=0;
                Playing=false;
            }
            if(first && entry.playground.IsOutside){
                var panel=entry.board.Panel;
                panel.SetOpen(true);
                var library=panel.GetComponent<WordLibrary>();
                if(library)library.IntroduceLight();
            }
        }
        void UpdateFlash(float alpha){
            // During cover, raise exposure. Once playground, fade out the fully exposed volume.
            if(!Completed){exposure.postExposure.value=4*alpha;volume.weight=1;}
            else volume.weight=alpha;
        }
        void OnDestroy(){
            if(profile){foreach(var part in profile.components)Destroy(part);Destroy(profile);}
            if(daylightProfile){foreach(var part in daylightProfile.components)Destroy(part);Destroy(daylightProfile);}
            if(haze)Destroy(haze);if(rippleInk)Destroy(rippleInk);if(veilMaterial)Destroy(veilMaterial);
        }
    }
}
