using UnityEngine;

namespace PuzzleApple.V5
{
    // One reversible timeline: closing samples exactly the opening poses backwards.
    public sealed class FoldingRoom : MonoBehaviour
    {
        [System.Serializable] public struct Panel
        {
            public Transform hinge;
            public Vector3 openEuler;
            [Min(0)] public float durationOverride;
        }
        public Panel[] panels;
        public Transform floorPanel;
        [Min(.1f)] public float floorFinishDuration = 3;
        public float FloorFinishProgress { get; private set; }
        const float sinkStart = .85f;
        internal const float WallBackFoldDegrees=11f;
        public float PanelCoverage
        {
            get
            {
                float t=Mathf.Clamp01(FloorFinishProgress/sinkStart);
                // Start advancing on contact, then settle to zero speed at the feet.
                return (1-t)*(1-t)*(1+.95f*t);
            }
        }
        public Collider[] movingColliders;
        public bool collideWhileOpening;
        [Min(.1f)] public float duration = 4;
        [Min(.1f)] public float openingSpeed = 1.2f;
        [Min(0)] public float sinkDepth = .35f;
        public float closedOffset = -.08f;
        [Tooltip("Contain the full player capsule while closed, independently of panel collision seams.")]
        public bool containPlayerWhileClosed = true;
        [Tooltip("Optional outer corridor half width. Side hinges slide inward while folding to stay inside it.")]
        [Min(0)] public float foldHalfWidth;
        Vector3[] hingeOrigins;
        [Tooltip("Allowed room centre XZ bounds, keeping the box inside the outer walls.")]
        public Vector2 centreMin = new Vector2(-13,-13), centreMax = new Vector2(13,13);
        public float Progress { get; private set; }
        public bool PortablePlacement {get;set;}
        public bool Animating => !Mathf.Approximately(Progress, target);
        public bool Opened => Progress >= 1;
        internal float RemainingCloseSeconds => Time.timeScale > 0 ? Progress * TotalDuration() / Time.timeScale : float.PositiveInfinity;
        float target;
        Vector3 anchor;
        Bounds closedInterior;
        void Awake()
        {
            hingeOrigins=new Vector3[panels.Length];
            for(int i=0;i<panels.Length;i++)if(panels[i].hinge)hingeOrigins[i]=panels[i].hinge.localPosition;
            anchor = transform.position - Vector3.up * closedOffset;
            Apply(); MeasureClosedInterior();
        }
        void MeasureClosedInterior()
        {
            var min=new Vector3(-3,-closedOffset,-3);var max=new Vector3(3,6-closedOffset,3);
            foreach(var collider in movingColliders)
            {
                var box=collider as BoxCollider;if(!box)continue;
                var local=new Bounds(transform.InverseTransformPoint(box.transform.TransformPoint(box.center)),Vector3.zero);
                for(int i=0;i<8;i++)
                {
                    var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    local.Encapsulate(transform.InverseTransformPoint(box.transform.TransformPoint(corner)));
                }
                var size=local.size;
                if(size.x<size.y&&size.x<size.z)
                {if(local.center.x<0)min.x=local.max.x;else max.x=local.min.x;}
                else if(size.z<size.x&&size.z<size.y)
                {if(local.center.z<0)min.z=local.max.z;else max.z=local.min.z;}
                else if(local.center.y>0)max.y=local.min.y;
            }
            closedInterior=new Bounds((min+max)*.5f,max-min);
        }
        public Vector3 ConstrainClosedMovement(CharacterController motor,Vector3 motion)
        {
            if(!containPlayerWhileClosed||target>0||Progress>0)return motion;
            var centre=motor.transform.TransformPoint(motor.center);
            var desired=transform.InverseTransformPoint(centre+motion);
            var scale=transform.lossyScale;var playerScale=motor.transform.lossyScale;
            float radius=(motor.radius+motor.skinWidth)*Mathf.Max(Mathf.Abs(playerScale.x),Mathf.Abs(playerScale.z));
            var extent=new Vector3(radius/Mathf.Abs(scale.x),(motor.height*.5f+motor.skinWidth)*Mathf.Abs(playerScale.y/scale.y),radius/Mathf.Abs(scale.z));
            var min=closedInterior.min+extent;var max=closedInterior.max-extent;
            // Leave room for the controller's downward skin-width probe; clamping at
            // its resting height would make isGrounded false and suppress jumping.
            min.y-=2*motor.skinWidth*Mathf.Abs(playerScale.y/scale.y)+.01f;
            for(int axis=0;axis<3;axis++)desired[axis]=Mathf.Clamp(desired[axis],min[axis],Mathf.Max(min[axis],max[axis]));
            return transform.TransformPoint(desired)-centre;
        }
        public Transform SinkFocus {get; private set;}
        public Vector3 SinkCentre {get; private set;}
        public void Open(Transform player=null)
        {
            SinkFocus=player;
            target=1;
            SetCollision(collideWhileOpening);
        }
        public void SetFullyOpen()
        {
            Progress=target=1;
            Apply();
            SetCollision(false);
        }
        public void HoldCurrentPose(){target=Progress;SetCollision(Progress<=0||collideWhileOpening&&!Opened);}
        public void CloseInPlace(Vector3 feet)
        {
            SinkFocus=null;SinkCentre=feet;target=0;SetCollision(false);Apply();
        }
        public void CloseAt(Vector3 feet)
        {
            if (Opened) { SinkFocus=null; SinkCentre=feet; }
            // Reposition only while hidden below the floor; never teleport the player.
            if (Progress >= 1) anchor = PortablePlacement?feet:new Vector3(Mathf.Clamp(feet.x,centreMin.x,centreMax.x),
                feet.y,Mathf.Clamp(feet.z,centreMin.y,centreMax.y));
            target = 0; SetCollision(false); Apply();
        }
        void Update()
        {
            if (!Animating) return;
            float speed = target > Progress ? openingSpeed : 1f;
            Progress = Mathf.MoveTowards(Progress, target, speed * Time.deltaTime / TotalDuration());
            if (!Animating) Progress = target;
            Apply();
            if (!Animating) SetCollision(Progress <= 0);
        }
        float TotalDuration() => HingeDuration() + (floorPanel ? floorFinishDuration : 0);
        float HingeDuration()
        {
            float total = Mathf.Max(.1f, duration);
            foreach (var p in panels) total = Mathf.Max(total, p.durationOverride);
            return total;
        }
        void Apply()
        {
            if (FloorFinishProgress==0) SinkCentre=SinkFocus?SinkFocus.position:transform.position;
            float hingeDuration=HingeDuration();
            float finishDuration=floorPanel?floorFinishDuration:0;
            float time=Progress*(hingeDuration+finishDuration);
            FloorFinishProgress=Mathf.InverseLerp(hingeDuration,hingeDuration+finishDuration,time);
            float immersion=1-PanelCoverage;
            for(int index=0;index<panels.Length;index++)
            {
                var p=panels[index];
                if (!p.hinge) continue;
                if(hingeOrigins!=null)p.hinge.localPosition=hingeOrigins[index];
                // Wall hinges attach to the base; the lid hinge travels with its supporting wall.
                bool wall=p.hinge.parent==transform;
                float span=Mathf.Max(.1f,p.durationOverride>0?p.durationOverride:duration);
                float t=Mathf.InverseLerp(wall?.16f*span:0,wall?span:.72f*span,time);
                float eased;
                if(wall) eased=t*t*(2.4f-1.4f*t);
                else
                {
                    float remaining=1-Mathf.SmoothStep(0,1,t);
                    eased=1-remaining*remaining;
                }
                // The lid follows its supporting wall so their world-space tilt agrees.
                float backFold=wall?immersion*WallBackFoldDegrees:0;
                p.hinge.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(p.openEuler), eased)
                    * Quaternion.AngleAxis(backFold,p.openEuler.normalized);
                if(foldHalfWidth>0 && wall && Mathf.Abs(p.openEuler.x)>0){
                    float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                    foreach(var r in p.hinge.GetComponentsInChildren<MeshRenderer>()){
                        var b=r.bounds;
                        lo=Mathf.Min(lo,transform.InverseTransformPoint(b.min).z);
                        hi=Mathf.Max(hi,transform.InverseTransformPoint(b.max).z);
                    }
                    float shift=lo < -foldHalfWidth?-foldHalfWidth-lo:hi>foldHalfWidth?foldHalfWidth-hi:0;
                    p.hinge.localPosition+=Vector3.forward*shift;
                }
            }
            float drop=floorPanel?Mathf.InverseLerp(sinkStart,1,FloorFinishProgress):Progress;
            transform.position=anchor+Vector3.up*(closedOffset-sinkDepth*Mathf.SmoothStep(0,1,drop));
        }
        void SetCollision(bool value) { foreach (var c in movingColliders) if(c) c.enabled = value; }
    }
}
