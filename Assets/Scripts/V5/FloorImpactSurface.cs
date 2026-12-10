using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class FloorImpactSurface : MonoBehaviour
    {
        public PassageJourney journey;
        [Min(.1f)] public float rippleDuration=1.2f,rippleSpeed=1.6f;
        [Range(1,4)] public int ringCount=2;
        [Min(.01f)] public float ringSpacing=.34f,ringWidth=.03f;
        [Range(0,1)] public float rippleStrength=.9f;
        [Min(0)] public float thinningStartsAt=.05f;
        [Min(.1f)] public float thinningDistance=1.1f;
        [Range(.05f,1)] public float distantWidth=.18f;
        public bool contactParticles=true;
        [Header("Lighting style trial")]
        public bool steppedLighting=false;
        [Range(2,8)] public int lightSteps=4;
        [Range(0,1)] public float lightStepBlend=.9f;
        [Tooltip("Band only the dim outer light; brighter areas retain smooth lighting.")]
        [Range(.1f,.8f)] public float lightBandEdge=.45f;
        [Range(0,12)] public int particleCount=5;
        public Vector2 particleSize=new Vector2(.07f,.16f);
        [Min(.05f)] public float particleLifetime=.65f;
        public Renderer Surface {get;private set;}
        public Collider FloorCollider {get;private set;}
        public int ImpactCount {get;private set;}
        public int WallImpactCount {get;private set;}
        public bool HasWalls=>walls.Count>0;
        sealed class WallInk
        {
            public Transform surface;public Material material;public int plane;
        }
        readonly System.Collections.Generic.List<WallInk> walls=new System.Collections.Generic.List<WallInk>();
        readonly Vector4[] hits=new Vector4[16];
        int nextHit;
        Material ink;
        ParticleSystem particles;
        public void Build(Renderer surface)
        {
            Surface=surface;FloorCollider=surface.GetComponent<Collider>();
            ink=new Material(surface.sharedMaterial);Surface.sharedMaterial=ink;
            for(int i=0;i<hits.Length;i++)hits[i]=new Vector4(0,0,0,-1000);
            var go=new GameObject("Floor impact squares",typeof(ParticleSystem));go.transform.SetParent(journey.Root,false);
            particles=go.GetComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.playOnAwake=false;main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=96;main.startColor=Color.black;main.gravityModifier=0;
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.enabled=false;
            var shrink=particles.sizeOverLifetime;shrink.enabled=true;shrink.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
            renderer.mesh=surface.GetComponent<MeshFilter>().sharedMesh;renderer.sharedMaterial=journey.blackSurround;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public bool Owns(Collider collider)=>collider && collider==FloorCollider;
        public void BuildWalls(Renderer[] surfaces)
        {
            foreach(var surface in surfaces)
            {
                if(!surface)continue;
                var child=surface.transform;
                var wall=new WallInk{surface=child,material=new Material(surface.sharedMaterial),plane=child.name=="Room ceiling"?0:child.name=="Room side wall"?2:1};
                wall.material.SetFloat("_Plane",wall.plane);
                child.GetComponent<Renderer>().sharedMaterial=wall.material;walls.Add(wall);
            }
        }
        public bool ImpactWall(Collider surface,Vector3 point,Vector3 normal)
        {
            foreach(var wall in walls)
            {
                if(!surface || wall.surface!=surface.transform)continue;
                RecordImpact(point);WallImpactCount++;
                EmitSquares(point,normal);return true;
            }
            return false;
        }
        public void Impact(Vector3 worldPoint,Vector3 normal)
        {
            if(!ink)return;
            RecordImpact(worldPoint);ImpactCount++;
            EmitSquares(worldPoint,normal);
        }
        void RecordImpact(Vector3 worldPoint)
        {
            var p=journey.Root.InverseTransformPoint(worldPoint);
            // All room planes sample the same expanding 3D wave, including at seams.
            hits[nextHit]=new Vector4(p.x,p.y,p.z,Time.time);nextHit=(nextHit+1)%hits.Length;
        }
        void EmitSquares(Vector3 worldPoint,Vector3 normal)
        {
            if(journey.Brightness>.001f)EmitContactSquares(worldPoint,normal);
        }
        public void EmitContactSquares(Vector3 worldPoint,Vector3 normal)
        {
            if(!contactParticles||!particles)return;
            if(!particles.isPlaying)particles.Play();
            var orientation=Quaternion.FromToRotation(Vector3.up,normal);
            const float spreadDegrees=55f;
            for(int i=0;i<particleCount;i++)
            {
                var p=new ParticleSystem.EmitParams();p.position=worldPoint+normal*.02f;
                float axial=Random.Range(Mathf.Cos(spreadDegrees*Mathf.Deg2Rad),1f);
                float radial=Mathf.Sqrt(1f-axial*axial);
                float angle=Random.value*Mathf.PI*2f;
                var direction=new Vector3(radial*Mathf.Cos(angle),axial,radial*Mathf.Sin(angle));
                p.velocity=orientation*direction*Random.Range(.52f,.98f);
                p.startSize=Random.Range(particleSize.x,particleSize.y);p.startLifetime=particleLifetime;p.startColor=Color.black;
                p.rotation3D=Random.insideUnitSphere*180;
                particles.Emit(p,1);
            }
        }
        void LateUpdate()
        {
            if(!ink)return;
            Configure(ink,hits);
            foreach(var wall in walls)Configure(wall.material,hits);
        }
        void Configure(Material ink,Vector4[] impacts)
        {
            ink.SetMatrix("_WorldToFloor",journey.Root.worldToLocalMatrix);ink.SetVectorArray("_Impacts",impacts);
            ink.SetVector("_RoomBounds",new Vector4(journey.roomSize.x*.5f-.15f,journey.roomSize.y,journey.RoomStart+.15f,journey.roomSize.z-.3f));
            ink.SetFloat("_RoomOpeningWidth",journey.PathWidth);
            ink.SetFloat("_RoomExitWidth",journey.EndingDoor?journey.EndingDoor.MouthWidth:0);
            ink.SetFloat("_Brightness",1);
            ink.SetFloat("_RippleDuration",rippleDuration);ink.SetFloat("_RippleSpeed",rippleSpeed);
            ink.SetFloat("_RingCount",ringCount);ink.SetFloat("_RingSpacing",ringSpacing);ink.SetFloat("_RingWidth",ringWidth);ink.SetFloat("_RippleStrength",rippleStrength);
            ink.SetVector("_RippleTaper",new Vector4(thinningStartsAt,thinningDistance,distantWidth,0));
            ink.SetFloat("_LightSteps",lightSteps);ink.SetFloat("_LightStepBlend",steppedLighting?lightStepBlend:0);
            ink.SetFloat("_LightBandEdge",lightBandEdge);
        }
        void OnDestroy(){if(ink)Destroy(ink);foreach(var wall in walls)if(wall.material)Destroy(wall.material);}
    }
}
