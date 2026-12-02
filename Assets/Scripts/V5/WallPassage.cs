using UnityEngine;
using UnityEngine.Events;

namespace PuzzleApple.V5
{
    public sealed class WallPassage : MonoBehaviour, IProgressBoundary
    {
        public ChamberLight lamp;
        public PassageJourney journey;
        public Transform[] walls;
        public Transform exitWall;
        public Material edgeMaterial;
        [Min(.8f)] public float width=3.6f,height=3.8f;
        [Min(.01f)] public float edgeInset=.06f;
        [Min(.1f)] public float sillHeight=.95f;
        [Min(1)] public float entranceDepth=3;
        public UnityEvent reachedEntrance=new UnityEvent();
        public bool ReachedEntrance {get;private set;}
        public int SelectedWall {get;private set;}
        public Transform Entrance {get;private set;}
        Renderer cover;
        MaterialPropertyBlock wallProperties;
        Renderer openingWall;
        Material glow;
        Material coverInk;
        GameObject stairs;
        internal bool IsStep(Collider hit)=>stairs && hit.transform.parent==stairs.transform;
        Material stairInk;
        const float TreadDepth=.32f;
        ProgressLock revealLock;
        public ProgressLock RevealLock => revealLock;
        public bool Revealed=>revealLock && revealLock.Unlocked;
        public float LightReveal=>1-Mathf.SmoothStep(0,1,lamp.Brightness);
        public float BoundaryProgress => LightReveal;
        public bool AllowsConnection => true;
        public event System.Action BoundaryChanged
        {
            add { lamp.BrightnessChanged += value; }
            remove { if (lamp) lamp.BrightnessChanged -= value; }
        }
        public float Reveal=>Revealed || journey&&journey.ViewBeyondChamber?1:LightReveal;
        Material returnGlow;
        void Start()
        {
            var wall=exitWall ? exitWall : walls[0];
            SelectedWall=System.Array.IndexOf(walls,wall);
            var layout=journey.GetComponentInChildren<ChapterOneLayout>();
            layout.Prepare();
            cover=wall.GetComponent<Renderer>();
            wall.GetComponent<Collider>().enabled=false;
            var mat=cover.sharedMaterial;
            float thick=Mathf.Min(wall.lossyScale.x,wall.lossyScale.z);
            Entrance=layout.entrance;
            openingWall=layout.openingWall;
            stairs=layout.entranceStairs.gameObject;
            wallProperties=new MaterialPropertyBlock();
            stairInk=layout.Animate(layout.entranceFinish.sharedMaterial);
            glow=layout.Animate(layout.entranceOutline.sharedMaterial);
            returnGlow=layout.Animate(layout.returnOutline.sharedMaterial);
            revealLock=layout.revealLock;
            revealLock.BindBoundary(this);
            // Solid wall sections keep their depth and shadows. Only the aperture fades,
            // after the opaque exterior has rendered, so the path appears continuously.
            coverInk=new Material(mat);
            coverInk.SetFloat("_PassageCover",1);
            coverInk.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            coverInk.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            coverInk.SetFloat("_ZWrite",0);
            // Composite the aperture over corridor stars even when their renderer
            // centres sort nearer than the centre of the full wall.
            coverInk.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent+1;
            coverInk.SetShaderPassEnabled("DepthOnly",false);
            coverInk.SetShaderPassEnabled("DepthNormals",false);
            cover.sharedMaterial=coverInk;
            cover.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            journey.Bind(layout,this,thick);
            BindStairBlend(stairInk,thick);
            UpdateStairs();
        }

        internal void BindStairBlend(Material surface,float wallThickness)
        {
            float flight=Mathf.CeilToInt(sillHeight/.2f)*TreadDepth;
            var axis=Entrance.forward;
            var foot=Entrance.position-axis*(wallThickness*.5f+flight);
            surface.SetVector("_StairBlendAxis",new Vector4(axis.x,axis.y,axis.z,-Vector3.Dot(axis,foot)));
            surface.SetFloat("_StairBlendLength",flight+wallThickness+journey.doorwayFloorBlendLength);
            var inside=Entrance.position-axis*(wallThickness*.5f+.01f);
            surface.SetVector("_StairRoomSample",new Vector4(inside.x,inside.y,inside.z,1));
        }

        void UpdateStairs()
        {
            // Once revealed, the entrance and its walking access remain available after relighting.
            float dissolve = Revealed?0:1-LightReveal;
            stairInk.SetFloat("_Dissolve", dissolve);
            if(journey && journey.Stars)stairInk.SetFloat("_CorridorLight",journey.FirstPathLight);
            if (stairs.activeSelf != (dissolve < 1)) stairs.SetActive(dissolve < 1);
        }

        void Update()
        {
            if(!cover)return;
            UpdateStairs();
            float darkness=Reveal;
            cover.GetPropertyBlock(wallProperties);
            wallProperties.SetVector("_PassageOrigin",Entrance.position);
            wallProperties.SetVector("_PassageRight",Entrance.right);
            wallProperties.SetVector("_PassageUp",Entrance.up);
            wallProperties.SetVector("_PassageSize",new Vector4(width,height,0,0));
            wallProperties.SetFloat("_PassageOpacity",1-darkness);
            cover.SetPropertyBlock(wallProperties);
            // Sections use their own local inward normal and must never inherit the cover mask.
            wallProperties.SetVector("_RoomShellInward",Vector3.back);
            openingWall.SetPropertyBlock(wallProperties);
            cover.enabled=darkness<1;
            float corridorGlow=journey&&journey.Stars?Mathf.Lerp(.09f,1,journey.Stars.Brightness):1;
            glow.SetFloat("_Visibility",darkness*corridorGlow);
            if(returnGlow)returnGlow.SetFloat("_Visibility",corridorGlow);
            var p=Entrance.InverseTransformPoint(lamp.entry.player.transform.position);
            if(!ReachedEntrance&&Mathf.Abs(p.x)<width*.5f&&p.z>.35f&&p.z<entranceDepth&&p.y>-.2f&&p.y<height)
            {ReachedEntrance=true;reachedEntrance.Invoke();}
        }
        void OnDestroy(){if(coverInk)Destroy(coverInk);}
    }
}
