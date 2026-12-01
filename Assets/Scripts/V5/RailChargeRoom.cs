using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class RailChargeRoom : MonoBehaviour, ISwitchableLight, ISentenceOutputState<EmissionState>
    {
        public const float Depth = 13, TrackDepth = 7;
        Vector3 roomMin, roomMax;
        PassageJourney journey;
        Renderer cube;
        Mesh bracketMesh;
        Light lamp;
        bool targetOn, changing;
        MaterialPropertyBlock ink;
        readonly System.Collections.Generic.HashSet<Collider> floors = new System.Collections.Generic.HashSet<Collider>();
        internal SentenceStateOutput LightOutput;
        internal Material Surface => journey.roomMaterial;
        public float Brightness { get; private set; }
        public bool IsLit(Collider hit) => Brightness > 0 && hit && hit.transform == cube.transform;
        public bool IsFloor(Collider hit) => floors.Contains(hit);
        public Vector3 SafeLanding => journey.Root.TransformPoint(new Vector3(journey.PathWidth * .5f + 1.15f, .08f, journey.GarageStart + 3));

        public void Build(PassageJourney owner, float openingHeight)
        {
            journey = owner;
            ink = new MaterialPropertyBlock();
            float start = owner.GarageStart, end = start + Depth, centre = (start + end) * .5f;
            float holeWidth = owner.PathWidth;
            const float wallDepth=PassageJourney.RoomWallThickness, halfWall=wallDepth*.5f;
            float width = Mathf.Max(11, holeWidth + 6), height = Mathf.Max(7, openingHeight + 2.5f);
            Vector3 a = owner.Root.TransformPoint(new Vector3(-width * .5f + halfWall, 0, start + halfWall));
            Vector3 b = owner.Root.TransformPoint(new Vector3(width * .5f - halfWall, height, end - halfWall));
            roomMin = Vector3.Min(a, b);
            roomMax = Vector3.Max(a, b);
            float wing = (width - holeWidth) * .5f;
            foreach (int side in new[] { -1, 1 }) {
                Floor("Rail room bank", side * (holeWidth + wing) * .5f, centre, wing, Depth + wallDepth);
                Shell("Rail room side", new Vector3(side * width * .5f, height * .5f, centre),
                    new Vector3(wallDepth, height, Depth), Vector3.left * side);
            }
            Floor("Rail room landing", 0, (start + TrackDepth + end + halfWall) * .5f, holeWidth, Depth + halfWall - TrackDepth);
            Shell("Rail room ceiling", new Vector3(0, height + .15f, centre), new Vector3(width, .3f, Depth), Vector3.down);
            foreach (float z in new[] { start, end }) {
                Vector3 inward = z == start ? Vector3.forward : Vector3.back;
                var wall=owner.Block("Rail room end wall",new Vector3(0,height*.5f,z),
                    new Vector3(width,height,wallDepth),Surface);
                wall.gameObject.layer=29;
                owner.FitDoorWall(wall,holeWidth,openingHeight,inward,owner.EndingDoor.PocketBorder);
                ApplyShellFinish(wall,inward);
            }
            RoomLightBalance.Create(owner.Root, "Rail room light balance", new Vector3(0, height * .5f, centre),
                new Vector3(width, height, Depth), owner.LightStyle).reflectance=.7f;
            float armY = openingHeight + 1.35f;
            const float armLength=.94f, tube=.10f, drop=.40f;
            float lampZ=end-halfWall-armLength+tube*.5f;
            var bracket=owner.Block("Lamp bracket",new Vector3(0,armY+(tube-drop)*.5f,end-halfWall-armLength*.5f),
                new Vector3(tube,drop,armLength),Surface);
            float innerY=.5f-tube/drop,innerZ=-.5f+tube/armLength;
            bracketMesh=BentArm(innerY,innerZ);
            bracket.GetComponent<MeshFilter>().sharedMesh=bracketMesh;
            var solid=bracket.GetComponent<BoxCollider>();
            solid.center=Vector3.up*((.5f+innerY)*.5f);
            solid.size=new Vector3(1,.5f-innerY,1);
            var hanger=bracket.gameObject.AddComponent<BoxCollider>();
            hanger.center=new Vector3(0,(innerY-.5f)*.5f,(innerZ-.5f)*.5f);
            hanger.size=new Vector3(1,innerY+.5f,innerZ+.5f);
            ink.Clear();
            ink.SetVector("_BracketNotch",new Vector4(innerY,innerZ,0,1));
            bracket.SetPropertyBlock(ink);
            var body = Instantiate(LampPrefabs.Default.cube, owner.Root, false);
            body.Place("Wall-mounted cube light", new Vector3(0,armY+tube*.5f-drop-.31f,lampZ), .62f, owner.lampMaterial);
            cube=body.surface;
            cube.gameObject.layer=29;
            lamp=body.glow;
            ApplyLevel(0);

        }

        static Mesh BentArm(float innerY,float innerZ)
        {
            // Extrude the complete L profile, with no face inside the bend.
            var profile=new[]{new Vector2(.5f,.5f),new Vector2(.5f,-.5f),new Vector2(-.5f,-.5f),
                new Vector2(-.5f,innerZ),new Vector2(innerY,innerZ),new Vector2(innerY,.5f)};
            var verts=new System.Collections.Generic.List<Vector3>();
            var triangles=new System.Collections.Generic.List<int>();
            Vector3 Vertex(int i,float x)=>new Vector3(x,profile[i].x,profile[i].y);
            int[] cap={0,1,4,0,4,5,1,2,3,1,3,4};
            foreach(float side in new[]{-.5f,.5f}){
                int first=verts.Count;
                for(int i=0;i<profile.Length;i++)verts.Add(Vertex(i,side));
                for(int i=0;i<cap.Length;i+=3)for(int j=0;j<3;j++)
                    triangles.Add(first+cap[i+(side<0?j:2-j)]);
            }
            for(int i=0;i<profile.Length;i++){
                int next=(i+1)%profile.Length,first=verts.Count;
                verts.Add(Vertex(i,-.5f));verts.Add(Vertex(i,.5f));verts.Add(Vertex(next,.5f));verts.Add(Vertex(next,-.5f));
                triangles.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
            }
            var mesh=new Mesh{name="Continuous bent lamp support"};
            mesh.SetVertices(verts);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();
            return mesh;
        }
        void OnDestroy(){if(bracketMesh)Destroy(bracketMesh);}
        void ApplyShellFinish(Renderer surface, Vector3 inward)
        {
            surface.GetPropertyBlock(ink);
            ink.SetVector("_RoomShellInward", inward);
            ink.SetFloat("_UseInkRoomBounds", 1);
            ink.SetVector("_InkRoomMin", roomMin);
            ink.SetVector("_InkRoomMax", roomMax);
            surface.SetPropertyBlock(ink);
        }

        void Shell(string name, Vector3 position, Vector3 size, Vector3 inward)
        {
            var wall=journey.Block(name, position, size, Surface);
            wall.gameObject.layer=29;
            ApplyShellFinish(wall, inward);
        }

        void Floor(string name, float x, float z, float width, float depth)
        {
            var floor = journey.Block(name, new Vector3(x,-.15f,z), new Vector3(width,.3f,depth), Surface);
            floor.gameObject.layer = 29;
            ink.Clear();
            ink.SetFloat("_PlayableFloor", 1);
            Vector3 axis = journey.Root.right;
            ink.SetVector("_InkDoorway", new Vector4(axis.x, axis.y, axis.z, journey.PathWidth * .5f));
            floor.SetPropertyBlock(ink);
            ApplyShellFinish(floor, Vector3.up);
            floors.Add(floor.GetComponent<Collider>());
        }

        void ApplyLevel(float level)
        {
            Brightness = level;
            float boost = journey.entry.sentenceRuntime ? journey.entry.sentenceRuntime.LampBoost(PassageJourney.LightSpace.RailRoom) : 1;
            ink.Clear();
            ink.SetColor("_BaseColor", Color.Lerp(Color.gray * .24f, Color.white, level));
            ink.SetColor("_EmissionColor", Color.white * (level * boost * 1.4f));
            cube.SetPropertyBlock(ink);
            float output = PassageEntranceDoor.GarageSpill(journey.LightStyle) * .32f;
            lamp.intensity = output * level * boost;
            lamp.range = journey.LightStyle.LampRange(output * boost);
        }
        void Update()
        {
            if (!journey || !journey.enabled) return;
            float next = changing ? RoomLighting.AdvanceLevel(Brightness, targetOn ? 1 : 0,
                Time.unscaledDeltaTime / Mathf.Max(.01f, journey.lightFadeDuration), LightOutput?.FinishFraction ?? 0) : Brightness;
            ApplyLevel(next);
            if (!Settling(targetOn)) changing = false;
        }
        public bool WouldChange(bool on) => Settling(on);
        public bool Settling(bool on) => Brightness != (on ? 1 : 0);
        public void SetOn(bool on) { targetOn = on; changing = true; }
        public void Hold() => changing = false;
        public EmissionState CaptureState() => new EmissionState(Brightness);
        public bool TryRestoreState(EmissionState state)
        {
            if (!cube || !state.Valid) return false;
            Hold();
            ApplyLevel(state.brightness);
            return true;
        }
    }
}
