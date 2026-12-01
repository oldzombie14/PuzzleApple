using UnityEngine;
using UnityEngine.Events;

namespace PuzzleApple.V5
{
    public sealed class WallPassage : MonoBehaviour, IProgressBoundary
    {
        public ChamberLight lamp;
        public PassageJourney journey;
        public Transform[] walls;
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
        Mesh openingMesh;
        Material glow;
        Material coverInk;
        GameObject stairs;
        internal bool IsStep(Collider hit)=>stairs && hit.transform.parent==stairs.transform;
        Material stairInk;
        const float TreadDepth=.32f;
        ProgressLock revealLock;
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
            SelectedWall=Random.Range(0,walls.Length);var wall=walls[SelectedWall];
            cover=wall.GetComponent<Renderer>();wall.GetComponent<Collider>().enabled=false;
            bool x=wall.lossyScale.x<wall.lossyScale.z;
            float span=x?wall.lossyScale.z:wall.lossyScale.x;
            float tall=wall.lossyScale.y,thick=x?wall.lossyScale.x:wall.lossyScale.z;
            var outward=new Vector3(wall.position.x,0,wall.position.z).normalized;
            var root=new GameObject("Random passage - runtime").transform;root.SetParent(transform,false);
            var lockTemplate=Resources.Load<ProgressLock>("V5/PassageRevealProgressLock");
            if(journey && lockTemplate){revealLock=Instantiate(lockTemplate,root,false);revealLock.BindBoundary(this);}
            root.SetPositionAndRotation(new Vector3(wall.position.x,wall.position.y-tall*.5f,wall.position.z),Quaternion.LookRotation(outward));
            float centre=0;
            float left=centre-width*.5f,right=centre+width*.5f;
            var mat=cover.sharedMaterial;
            WallCollider(root,"Wall left",new Vector3((-span*.5f+left)*.5f,tall*.5f,0),new Vector3(left+span*.5f,tall,thick));
            WallCollider(root,"Wall right",new Vector3((right+span*.5f)*.5f,tall*.5f,0),new Vector3(span*.5f-right,tall,thick));
            WallCollider(root,"Wall below opening",new Vector3(centre,sillHeight*.5f,0),new Vector3(width,sillHeight,thick));
            float top=sillHeight+height;
            WallCollider(root,"Wall above opening",new Vector3(centre,(top+tall)*.5f,0),new Vector3(width,tall-top,thick));
            var front=new GameObject("Wall with passage",typeof(MeshFilter),typeof(MeshRenderer));
            front.transform.SetParent(root,false);
            front.transform.localPosition=Vector3.up*(tall*.5f);
            front.transform.localScale=new Vector3(span,tall,thick);
            openingMesh=OpeningWallMesh.Build(width/span,sillHeight/tall,top/tall,false,separateSill:journey!=null);
            front.GetComponent<MeshFilter>().sharedMesh=openingMesh;
            openingWall=front.GetComponent<Renderer>();
            openingWall.sharedMaterials=new[]{mat,mat};
            wallProperties=new MaterialPropertyBlock();
            Entrance=new GameObject("Passage entrance").transform;Entrance.SetParent(root,false);Entrance.localPosition=new Vector3(centre,sillHeight,0);
            BuildStairs(thick, mat);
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
            if(journey)
            {
                // The wall collider supports the sill. Give its exposed top the same light as the last tread.
                var sill=GameObject.CreatePrimitive(PrimitiveType.Quad);
                sill.name="Threshold floor";
                sill.transform.SetParent(Entrance,false);
                sill.transform.localRotation=Quaternion.Euler(90,0,0);
                sill.transform.localScale=new Vector3(width,thick,1);
                var duplicate=sill.GetComponent<Collider>();duplicate.enabled=false;Destroy(duplicate);
                var finish=sill.GetComponent<Renderer>();
                finish.sharedMaterial=stairInk;
                var paint=new MaterialPropertyBlock();
                Vector3 inside=Entrance.TransformPoint(Vector3.back*(thick*.5f+.01f));
                paint.SetVector("_NicheFillAnchor",new Vector4(inside.x,inside.y,inside.z,1));
                paint.SetFloat("_PlayableFloor",1);
                paint.SetFloat("_EdgeWidth",0);
                finish.SetPropertyBlock(paint);
                journey.Build(Entrance,width,height,thick,edgeMaterial);
            }
            else
            {
            float start=-thick*.5f+.025f;
            Block(Entrance,"Landing",new Vector3(0,-.1f,(entranceDepth+start)*.5f),new Vector3(width,.2f,entranceDepth-start),mat);
            Block(Entrance,"Passage ceiling",new Vector3(0,height+.1f,entranceDepth*.5f),new Vector3(width,.2f,entranceDepth),mat);
            Block(Entrance,"Left boundary",new Vector3(-width*.5f-.1f,height*.5f,entranceDepth*.5f),new Vector3(.2f,height,entranceDepth),mat);
            Block(Entrance,"Right boundary",new Vector3(width*.5f+.1f,height*.5f,entranceDepth*.5f),new Vector3(.2f,height,entranceDepth),mat);
            Block(Entrance,"Temporary passage end",new Vector3(0,height*.5f,entranceDepth),new Vector3(width,height,.2f),mat);
            }
            glow=new Material(edgeMaterial);

            AddOpenFrameFace(Entrance,glow,-thick*.5f-edgeInset,width,height,FilamentWidth*.5f);
            if(journey)
            {
                var returnOutline=new GameObject("Return entrance outline").transform;
                returnOutline.SetParent(journey.Root,false);
                returnGlow=new Material(edgeMaterial);returnGlow.SetFloat("_Visibility",1);
                returnGlow.SetColor("_Color",new Color(2.4f,2.4f,2.4f,1));
                AddOpenFrameFace(returnOutline,returnGlow,thick*.5f+.07f,width,height,FilamentWidth*.5f);
                returnGlow.renderQueue=coverInk.renderQueue-1;
            }
        }
        void BuildStairs(float wallThickness, Material surface)
        {
            stairs = new GameObject("Entrance stairs");
            stairs.transform.SetParent(Entrance, false);
            stairInk = new Material(surface);
            stairInk.SetFloat("_PlayableFloor",1);
            stairInk.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            stairInk.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            stairInk.SetFloat("_ZWrite", 0);
            stairInk.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            int count = Mathf.CeilToInt(sillHeight / .2f);
            if(journey){
                BindStairBlend(stairInk,wallThickness);
                stairInk.SetFloat("_CorridorPureWhite",journey.pureWhiteCorridor?1:0);
                stairInk.SetFloat("_CorridorFill",journey.whitePath.GetFloat("_CorridorFill"));
            }
            for (int i = 0; i < count; i++)
            {
                float top = sillHeight * (i + 1) / count;
                float z = -wallThickness * .5f - (count - i - .5f) * TreadDepth;
                var step = Block(stairs.transform, "Tread " + (i + 1),
                    new Vector3(0, -sillHeight + top * .5f, z), new Vector3(width, top, TreadDepth), stairInk);
                if(i==count-1){
                    var paint=new MaterialPropertyBlock();
                    paint.SetFloat("_JoinedTread",1);
                    step.SetPropertyBlock(paint);
                }
            }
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

        internal static void AddOpenFrameFace(Transform parent,Material material,float depth,float width,float height,float sideInset=0)
        {
            foreach(float sign in new[]{-1f,1f})
                CreateFilament(parent,material,"Passage upright",new Vector3(sign*(width*.5f-sideInset),height*.5f,depth),height);
            var head=CreateFilament(parent,material,"Passage crossbar",new Vector3(0,height-FilamentWidth*.5f,depth),width);
            head.transform.localRotation=Quaternion.Euler(0,0,90);
        }
        internal const float FilamentWidth=.1f;
        public static Renderer CreateFilament(Transform parent,Material material,string name,Vector3 position,float length)
        {
            // A single plane gives one unambiguous UV flow axis, without cube-face repeats.
            var obj=GameObject.CreatePrimitive(PrimitiveType.Quad);obj.name=name;
            obj.transform.SetParent(parent,false);obj.transform.localPosition=position;
            obj.transform.localScale=new Vector3(FilamentWidth,length,1);
            obj.GetComponent<Collider>().enabled=false;Destroy(obj.GetComponent<Collider>());
            var renderer=obj.GetComponent<Renderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return renderer;
        }
        static Renderer Block(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale=size;
            var renderer=obj.GetComponent<Renderer>();renderer.sharedMaterial=material;return renderer;
        }
        static void WallCollider(Transform parent,string name,Vector3 position,Vector3 size)
        {
            var obj=new GameObject(name,typeof(BoxCollider));
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=position;
            obj.transform.localScale=size;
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
        void OnDestroy(){if(glow)Destroy(glow);if(returnGlow)Destroy(returnGlow);if(coverInk)Destroy(coverInk);if(openingMesh)Destroy(openingMesh);if(stairInk)Destroy(stairInk);}
    }
}
