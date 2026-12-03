using UnityEngine;
using UnityEngine.InputSystem;
using PuzzleApple.V5.Playground;

namespace PuzzleApple.V5
{
    public sealed class InstanceRecovery : MonoBehaviour
    {
        [Min(.1f)] public float holdDuration=1;
        public PlaygroundPassage passage;
        ObservationRing ring;
        PlayerLightUse pressedInstance;
        WorldDropRegion pressedRegion;
        float elapsed;
        public float Progress=>pressedRegion?Mathf.Clamp01(elapsed/holdDuration):0;
        void Start(){
            var light=passage.entry.chamberLight;
            ring=Instantiate(light.observer.ring,light.observer.ring.transform.parent);
            ring.name="Recover created lights";ring.raycastTarget=false;ring.gameObject.SetActive(false);
        }
        void LateUpdate(){
            var e=passage.entry;var p=e.player;var mouse=Mouse.current;
            var region=passage.DropRegion;
            bool available=passage.DropField && region && region.allowInstantiation && !passage.Transitioning && !e.Busy && !e.ConfirmingExit && !e.chamberLight.Collecting && p.CanInteractWithWorld && mouse!=null;
            PlayerLightUse target=null;
            if(available){
                var eye=p.view;
                if(Physics.Raycast(eye.position,eye.forward,out var hit,e.chamberLight.collectionDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    target=hit.collider.GetComponentInParent<PlayerLightUse>();
                    if(target && target.Region!=region)target=null;
                }
                Advance(target,mouse.rightButton.wasPressedThisFrame,mouse.rightButton.isPressed,mouse.rightButton.wasReleasedThisFrame,Time.unscaledDeltaTime);
            }else ResetGesture();
            ring.gameObject.SetActive(Progress>0 && elapsed>=e.chamberLight.clickDuration);
            ring.material=e.chamberLight.hoverEye.material;ring.SetState(Progress,1);
        }
        void ResetGesture(){pressedRegion=null;pressedInstance=null;elapsed=0;}
        public void Advance(PlayerLightUse target,bool pressed,bool held,bool released,float dt){
            var region=passage.DropRegion;
            if(pressed){
                ResetGesture();
                if(region && region.allowInstantiation && PlayerLightUse.AnyIn(region)){
                    pressedRegion=region;
                    pressedInstance=target;
                }
            }
            if(!pressedRegion)return;
            if(region!=pressedRegion || !region.allowInstantiation || !passage.DropField){ResetGesture();return;}
            if(target!=pressedInstance)pressedInstance=null;
            if(held || released)elapsed+=dt;
            if((held || released) && elapsed>=holdDuration){
                PlayerLightUse.RecoverRegion(region,passage.entry.player.transform.position);
                ResetGesture();return;
            }
            if(released){
                if(pressedInstance && elapsed<passage.entry.chamberLight.clickDuration)pressedInstance.Recover(0);
                ResetGesture();
            }else if(!held)ResetGesture();
        }
    }
}
