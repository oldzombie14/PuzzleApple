using System.Collections;
using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    public sealed class PlayerInstance : PlayerLightUse
    {
        public InstanceShape Shape {get;private set;}
        public bool Recovering {get;private set;}
        OpeningLight lamp;
        OpeningLightField field;
        public bool Bind(OpeningLightField owner,OpeningLight light,InstanceShape shape,WorldDropRegion region){
            field=owner;lamp=light;Shape=shape;
            return Reserve(region);
        }
        protected override void Restore(float delay,bool immediate){
            Recovering=true;
            field.Remove(lamp);
            if(immediate){gameObject.SetActive(false);return;}
            GetComponent<LightMotion>().SetMoving(false);
            GetComponent<Collider>().enabled=false;
            lamp.enabled=false;lamp.glow.enabled=false;
            StartCoroutine(Dissolve(delay));
        }
        void OnDisable() { if (Recovering) Destroy(gameObject); }
        IEnumerator Dissolve(float delay){
            if(delay>0)yield return new WaitForSecondsRealtime(delay);
            var size=transform.localScale;float visible=lamp.RevealAmount;
            for(float t=0;t<.6f;t+=Time.unscaledDeltaTime){
                float a=1-Mathf.SmoothStep(0,1,t/.6f);
                transform.localScale=size*Mathf.Lerp(.08f,1,a);
                lamp.SetReveal(field.RevealMaterial,visible*a);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
