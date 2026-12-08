using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PuzzleApple.V5.Playground
{
    // V4 lamp appearance and physics; this level creates records only on a world drop.
    public sealed class OpeningLightField : MonoBehaviour
    {
        public OpeningLight stateSource;
        public Collider ground;
        public Transform observer;
        public Vector2 clearanceRange=new Vector2(.15f,.8f);
        public float revealDuration=.65f;
        public int maxPointLights=6;
        public float pointLightDistance=14;
        public RoomLightStyle indoorStyle;
        internal static OpeningLightField CreateIndoor(Transform parent,Collider floor,WorldEntry entry)
        {
            var root=new GameObject("Chamber lamps").transform;
            root.SetParent(parent,true);
            root.localPosition=Vector3.zero;
            var field=root.gameObject.AddComponent<OpeningLightField>();
            var master=Instantiate(LampPrefabs.Default.cube,root,false);
            master.Place("Lamp appearance",Vector3.zero,1,entry.journey.lampMaterial);
            master.surface.enabled=false;
            master.glow.enabled=false;
            master.GetComponent<Collider>().enabled=false;
            field.stateSource=master.gameObject.AddComponent<OpeningLight>();
            field.ground=floor;
            field.observer=entry.player.view;
            field.indoorStyle=entry.journey.LightStyle;
            return field;
        }
        public IEnumerable<OpeningLight> ActiveLamps=>lamps;
        public int ActiveCount=>lamps.Count;
        internal event System.Action<OpeningLight> LampAdded;
        public bool AnyEmitting=>lamps.Exists(lamp=>lamp && lamp.isActiveAndEnabled && lamp.EmitsLight);
        readonly List<OpeningLight> lamps=new List<OpeningLight>();
        WorldEntry owner;
        System.Func<PassageJourney.LightSpace> sentenceSpaces;
        SentenceStateOutput sentenceOutput;
        public void BindSentenceOutput(WorldEntry entry, System.Func<PassageJourney.LightSpace> spaces, SentenceStateOutput output)
        {
            owner = entry; sentenceSpaces = spaces; sentenceOutput = output;
            foreach (var lamp in lamps) if (lamp) RegisterSentenceSubject(lamp);
        }
        void RegisterSentenceSubject(OpeningLight lamp)
        {
            if (owner)
                SentenceSceneBindings.BindLightSubject(owner.Entities, lamp, sentenceSpaces, () => lamp.Brightness * lamp.RevealAmount, sentenceOutput);
        }
        Material revealMaterial;
        public Material RevealMaterial=>revealMaterial;
        public int PlayerCount=>lamps.Count(l=>l && l.TryGetComponent<PlayerInstance>(out _));
        public void Remove(OpeningLight lamp)=>lamps.Remove(lamp);
        // Player-created lights share a world-space tip-to-tip diameter, including the tilted cube.
        public const float CreatedDiameter=.60f;
        bool moving;
        public void SetMoving(bool value)
        {
            moving=value;
            foreach(var lamp in lamps)if(lamp)
            {
                lamp.GetComponent<LightMotion>().SetMoving(value);
            }
        }
        internal static Material CreateRevealMaterial(Material source)
        {
            var material = new Material(source);
            material.SetFloat("_Surface",1);
            material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType","Transparent");
            material.renderQueue=(int)RenderQueue.Transparent;
            return material;
        }
        public OpeningLight Spawn(Vector3 position,float transferredScale=0,InstanceShape shape=InstanceShape.Cube,WorldDropRegion creator=null)
        {
            if(!stateSource||!stateSource.AppearanceMaterial || creator && (!owner || !owner.LightUnderstood || PlayerInstance.Remaining<=0))return null;
            if(!revealMaterial)
                revealMaterial=CreateRevealMaterial(stateSource.AppearanceMaterial);
            // Created-lamp prefabs start inactive so Awake sees the chosen appearance source.
            var lamp=Instantiate(LampPrefabs.Default.Created(shape), transform, false);
            var go=lamp.gameObject;
            var body=go.GetComponent<LampBody>();
            go.name="Created "+shape+" light";
            go.transform.position=position;
            if(shape==InstanceShape.Cube)go.transform.rotation=Quaternion.FromToRotation(new Vector3(1,-1,1),Vector3.down);
            float scale=creator?CreatedDiameter:transferredScale>0?transferredScale:body.SampleDiameter();
            if(creator && shape==InstanceShape.Cube)scale/=Mathf.Sqrt(3);
            go.transform.localScale=Vector3.one*scale;
            lamp.appearanceSource=stateSource;
            lamp.glow.range=OpeningLight.PlaygroundPointRange;
            lamp.glow.intensity=lamp.localOutput;
            if(indoorStyle){
                lamp.localOutput=indoorStyle.LampIntensity(scale);
                lamp.glow.range=indoorStyle.LampRange(lamp.localOutput);
            }
            var motion=go.GetComponent<LightMotion>();
            if(transferredScale<=0)lamp.BeginReveal(revealMaterial,Time.time,revealDuration);
            go.SetActive(true);motion.SetMoving(moving);
            if(moving){var d=motion.Direction;d.y=Mathf.Max(.25f,Mathf.Abs(d.y));motion.RestoreDirection(d);}
            if(observer)Physics.IgnoreCollision(go.GetComponent<Collider>(),observer.GetComponentInParent<CharacterController>(),true);
            if(creator && !go.AddComponent<PlayerInstance>().Bind(this,lamp,shape,creator)){
                go.SetActive(false);Destroy(go);return null;
            }
            lamps.Add(lamp);RegisterSentenceSubject(lamp);
            LampAdded?.Invoke(lamp);
            return lamp;
        }
        void LateUpdate()
        {
            lamps.RemoveAll(l=>!l);
            if(!observer)return;
            lamps.Sort((a,b)=>(a.transform.position-observer.position).sqrMagnitude.CompareTo((b.transform.position-observer.position).sqrMagnitude));
            for(int i=0;i<lamps.Count;i++)lamps[i].illuminate=i<maxPointLights&&(lamps[i].transform.position-observer.position).sqrMagnitude<pointLightDistance*pointLightDistance;
        }
        void OnDestroy(){if(revealMaterial)Destroy(revealMaterial);}
    }
}
