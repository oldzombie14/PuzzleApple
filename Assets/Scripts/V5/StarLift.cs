using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using PuzzleApple.V5.Cognition;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    [DefaultExecutionOrder(-100)]
    public sealed class StarLift : MonoBehaviour, ISwitchableLight
    {
        [Min(6)] public float whiteLayerHeight=13;
        [Min(.5f)] public float starSpeed=1.7f, driftSpeed=1.9f;
        [Min(.1f)] public float fadeSeconds=.75f, departureDelay=.85f, accelerationSeconds=1.3f;
        [Min(.2f)] public float clearDistance=2.8f, refreshDelay=.55f;
        [Min(2)] public float driftRange=7;
        public Texture2D inscription;
        Vector3 deckSize;
        Vector3 dock;
        Transform starColumn;
        sealed class Deck
        {
            public Renderer surface;
            public BoxCollider solid;
            public Vector3 heading;
            public float age, speed, travelled, fade, turnIn;
            public bool retiring;
        }
        struct Star
        {
            public Transform body;
            public float speed, pickRadius;
        }
        readonly List<Deck> decks=new List<Deck>();
        readonly List<Star> stars=new List<Star>();
        ChapterLesson lesson;
        PlaygroundPassage passage;
        FirstPersonController player;
        Material ink, starMaterial, trailMaterial, inscriptionMaterial, solidPlatform, fadingPlatform;
        Mesh wakeMesh, starMesh;
        Material arrivalMaterial;
        ParticleSystem arrivalHalos;
        ParticleSystem.Particle[] haloParticles;
        Transform constellation;
        MaterialPropertyBlock props;
        SentenceMotionOutput floorMotion;
        SentenceStateOutput starLight;
        float targetBrightness = 1;
        public float Brightness { get; private set; } = 1;
        bool ISwitchableLight.WouldChange(bool on) => Brightness != (on ? 1 : 0);
        bool ISwitchableLight.Settling(bool on) => targetBrightness == (on ? 1 : 0) && Brightness != targetBrightness;
        void ISwitchableLight.SetOn(bool on) => targetBrightness = on ? 1 : 0;
        void ISwitchableLight.Hold() => targetBrightness = Brightness;
        Deck newest;
        float emptyTime, fallTime, trailEmission;
        StarGlowStyle starStyle;
        bool lostRide;
        const float FullRideTrailPixels = 12f; // At 1080p and normal ascent speed.
        float rideTrailPixels;
        public bool IsDeck(Collider c)=>decks.Exists(d=>d.solid==c);
        internal void Build(ChapterLesson owner,PlaygroundPassage route)
        {
            lesson=owner;passage=route;player=route.entry.player;
            var e=route.entry;
            var floor=(BoxCollider)owner.Ground;
            var edge=floor.transform.TransformPoint(floor.center+Vector3.right*(floor.size.x*.5f));
            var rail=e.journey.Platform.Deck.transform.localScale;
            deckSize=new Vector3(rail.z,rail.y,rail.x);
            dock=new Vector3(transform.InverseTransformPoint(edge).x+e.journey.platformDockGap+deckSize.x*.5f,-deckSize.y*.5f,0);
            var c=SentenceCapabilityCatalog.Default;
            starLight=SentenceSceneBindings.BindLight(e.Entities,this,this,()=>Space.Starfield,()=>Brightness);
            floorMotion=SentenceMotionOutput.Bind(e.Entities,this,()=>Space.Starfield,c.position,
                m=>m==SentenceMotion.Floor,(m,g)=>m==SentenceMotion.Floor || Brightness>0,
                legacyMotion:g=>g.Signal==CognitionSignal.FloorMirrorLight ? SentenceMotion.FloorToLight : default);
            floorMotion.BindIllumination(SentenceMotion.Floor,()=>e.sentenceRuntime.Emits(c.floor,Space.Starfield));
            solidPlatform=e.journey.whitePath;
            fadingPlatform=new Material(solidPlatform);
            fadingPlatform.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            fadingPlatform.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            fadingPlatform.SetFloat("_ZWrite",0);
            fadingPlatform.renderQueue=(int)RenderQueue.Transparent;
            starColumn.localPosition=Vector3.right*dock.x;
            constellation.localPosition+=Vector3.right*(owner.HalfSize-3);
            starColumn.gameObject.SetActive(false);
            constellation.gameObject.SetActive(false);
            SpawnDeck(true);
        }
        const float AfterimageLength=1.06f;

        // UV0 supplies size, offset and brightness for each impression, including the
        // unmodified star. All impressions share one mesh and one max-blended draw.
        static Mesh BuildAfterimages(Mesh diamond,Bounds bounds)
        {
            const int steps=28;
            var shape=diamond.vertices;
            var indices=diamond.triangles;
            var vertices=new List<Vector3>(steps*shape.Length);
            var layers=new List<Vector4>(steps*shape.Length);
            var triangles=new List<int>(steps*indices.Length);
            for(int i=0;i<steps;i++){
                float u=(float)i/steps;
                var layer=i==0?new Vector4(1,1,0,1):new Vector4(
                    .13f+.82f*Mathf.Pow(1-u,1.95f),Mathf.Lerp(1,.26f,u),
                    -diamond.bounds.size.y*AfterimageLength*u,.37f*Mathf.Exp(-2.6f*u)*(1-Mathf.SmoothStep(0,1,u)));
                foreach(int index in indices)triangles.Add(vertices.Count+index);
                vertices.AddRange(shape);
                for(int v=0;v<shape.Length;v++)layers.Add(layer);
            }
            var result=new Mesh{name="Rising diamond and short afterglow"};
            result.SetVertices(vertices);result.SetUVs(0,layers);result.SetTriangles(triangles,0);
            result.bounds=bounds;
            return result;
        }

        internal IEnumerator PrepareStars(WorldEntry e,Material lessonInk)
        {
            ink=lessonInk;
            props=new MaterialPropertyBlock();
            starColumn=ChapterLesson.Child(transform,"Rising stars",Vector3.zero);
            var template=Resources.Load<GameObject>("V5/CorridorStar");
            var mesh=template.GetComponent<MeshFilter>().sharedMesh;
            var sign=GameObject.CreatePrimitive(PrimitiveType.Quad);
            constellation=sign.transform;
            sign.name="Constellation floor mirror light";
            sign.transform.SetParent(transform,false);
            sign.transform.localPosition=new Vector3(29,5.6f,0);
            sign.transform.localRotation=Quaternion.Euler(0,90,0);
            // Extend the transparent canvas so the highest stars can leave a full screen-space trail.
            const float canvasPadding=1.5f;
            sign.transform.localScale=new Vector3(19.2f,4.8f*canvasPadding,1);
            sign.GetComponent<Collider>().enabled=false;
            inscriptionMaterial=new Material(ink);
            inscriptionMaterial.SetFloat("_Twinkle",1);
            inscriptionMaterial.SetTexture("_BaseMap",inscription);
            inscriptionMaterial.SetTextureScale("_BaseMap",new Vector2(1,canvasPadding));
            inscriptionMaterial.SetTextureOffset("_BaseMap",new Vector2(0,(1-canvasPadding)*.5f));
            sign.GetComponent<Renderer>().sharedMaterial=inscriptionMaterial;
            var quad=sign.GetComponent<MeshFilter>().sharedMesh;
            // Begin inside the diamond so all three strokes emerge through its lower half.
            wakeMesh=Instantiate(quad);
            wakeMesh.name="Star wake canvas";
            var vertices=wakeMesh.vertices;
            float height=mesh.bounds.size.y;
            for(int i=0;i<vertices.Length;i++){
                vertices[i].x*=height*.80f;
                vertices[i].y=mesh.bounds.min.y+height*((vertices[i].y-.5f)*9+.46f);
            }
            wakeMesh.vertices=vertices;wakeMesh.RecalculateBounds();
            starStyle=e.journey.Stars.glowStyle;
            starMaterial=StarGlowStyle.CreateSoftStarMaterial();
            starMaterial.EnableKeyword("_STAR_AFTERIMAGE");
            starMaterial.SetFloat("_HaloRadius",Mathf.Max(1f,starStyle.haloRadius));
            starMaterial.SetFloat("_HaloIntensity",starStyle.haloOpacity);
            var starBounds=starStyle.SoftStarBounds(mesh.bounds);
            starBounds.Encapsulate(starBounds.min - Vector3.up*(height*AfterimageLength));
            starMesh=BuildAfterimages(mesh,starBounds);
            trailMaterial=new Material(ink);
            trailMaterial.SetFloat("_DrawWake",1);
            trailMaterial.renderQueue=starMaterial.renderQueue-1;
            var style=StarGlowStyle.Load();
            trailEmission=style?style.emission:1;
            var layout=new System.Random(1451);
            float Between(float a,float b)=>Mathf.Lerp(a,b,(float)layout.NextDouble());
            void Place(Vector3 p,float size,float speed,float tone){
                var star=Instantiate(template,starColumn,false).transform;
                star.name="Rising star";
                star.localPosition=p;
                star.GetComponent<MeshFilter>().sharedMesh=starMesh;
                var renderer=star.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=starMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                props.Clear();props.SetColor("_BaseColor",new Color(0,0,0,tone));renderer.SetPropertyBlock(props);
                star.localScale=Vector3.one*(size/height);
                var wake=ChapterLesson.Child(star,"Star wake",Vector3.zero);
                wake.gameObject.AddComponent<MeshFilter>().sharedMesh=wakeMesh;
                var strokes=wake.gameObject.AddComponent<MeshRenderer>();
                strokes.sharedMaterial=trailMaterial;strokes.shadowCastingMode=ShadowCastingMode.Off;
                props.Clear();props.SetFloat("_Intensity",tone);props.SetFloat("_WakeEnd",Between(.66f,1));
                props.SetFloat("_StrokeSeed",Between(1,99));strokes.SetPropertyBlock(props);
                stars.Add(new Star{body=star,speed=speed,pickRadius=Mathf.Max(.22f,size*.5f)});
            }
            // Cover the full sky at three depths. Jitter azimuth and height independently;
            // occasional smaller companions share a speed so their loose spacing survives the ride.
            double sliceStart=Time.realtimeSinceStartupAsDouble;
            for(int layer=0;layer<3;layer++){
                int count=27+layer*15;
                float offset=Between(0,1);
                for(int i=0;i<count;i++){
                    float angle=(offset+(i+Between(-.42f,.42f))/count)*2*Mathf.PI;
                    float distance=Between(9+layer*9,17+layer*14);
                    float y=Mathf.Repeat(offset+i*.618034f+Between(-.09f,.09f),1)*52-17;
                    var p=new Vector3(Mathf.Cos(angle)*distance,y,Mathf.Sin(angle)*distance);
                    float size=Mathf.Lerp(.34f,1.04f,Mathf.Pow(Between(0,1),1.25f))*(1+.12f*layer);
                    float speed=starSpeed*Between(.79f,2.38f);
                    Place(p,size,speed,Between(.57f,1));
                    if(i%11==4)Place(p+new Vector3(Between(-1.4f,1.4f),Between(1.2f,2.8f),Between(1,2.2f)),
                        size*.69f,speed,Between(.40f,.68f));
                    if(Time.realtimeSinceStartupAsDouble-sliceStart>=.002){
                        yield return null;
                        sliceStart=Time.realtimeSinceStartupAsDouble;
                    }
                }
            }
            // A staggered foreground beside the dock. Each set keeps its vertical spacing
            // as it cycles, so stars still pass close after the player waits or rides up.
            for(int band=0;band<3;band++){
                float phase=Between(0,1);
                float speed=starSpeed*(1.23f+.36f*band);
                for(int i=0;i<10;i++){
                    float distance=Between(2.8f+band*.5f,4.1f+band*1.25f);
                    float angle=Between(27,100)*Mathf.Deg2Rad*((i+band)%2==0?1:-1);
                    float y=Mathf.Repeat(phase+(i+Between(-.25f,.25f))*.1f,1)*52-17;
                    var p=new Vector3(Mathf.Cos(angle)*distance,y,Mathf.Sin(angle)*distance);
                    Place(p,Between(.26f,.54f),speed,Between(.72f,1));
                    if(Time.realtimeSinceStartupAsDouble-sliceStart>=.002){
                        yield return null;
                        sliceStart=Time.realtimeSinceStartupAsDouble;
                    }
                }
            }
            var haloRoot=ChapterLesson.Child(starColumn,"Arrival halos",Vector3.zero);
            arrivalHalos=haloRoot.gameObject.AddComponent<ParticleSystem>();
            arrivalHalos.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=arrivalHalos.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.simulationSpeed=0;
            main.maxParticles=stars.Count;
            var emission=arrivalHalos.emission;emission.enabled=false;
            var haloRenderer=arrivalHalos.GetComponent<ParticleSystemRenderer>();
            haloRenderer.renderMode=ParticleSystemRenderMode.Billboard;
            haloRenderer.maxParticleSize=1.5f;
            arrivalMaterial=new Material(Resources.Load<Shader>("V5/LiftArrivalHalo"));
            arrivalMaterial.renderQueue=starMaterial.renderQueue-2;
            haloRenderer.sharedMaterial=arrivalMaterial;
            haloParticles=new ParticleSystem.Particle[stars.Count];
        }
        void DrawArrivalHalos(float arrival,float light)
        {
            if(arrival<=0 || light<=0){
                if(arrivalHalos.isPlaying)arrivalHalos.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if(!arrivalHalos.isPlaying)arrivalHalos.Play(false);
            float spread=Mathf.SmoothStep(0,1,arrival);
            arrivalMaterial.SetFloat("_Opacity",.28f*spread*Mathf.Clamp01(light));
            int count=0;
            foreach(var star in stars){
                float distance=Vector3.Distance(star.body.position,player.view.position);
                float proximity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,30,distance));
                if(proximity<=0)continue;
                haloParticles[count++]=new ParticleSystem.Particle{
                    position=star.body.localPosition,
                    startSize=Mathf.Lerp(.6f,13f,spread)*Mathf.Lerp(.55f,1,proximity),
                    startColor=new Color(1,1,1,proximity),
                    startLifetime=1,remainingLifetime=1
                };
            }
            arrivalHalos.SetParticles(haloParticles,count);
        }
        public bool Pick(Ray ray,float reach,out Renderer picked)
        {
            picked=null;
            if(Physics.Raycast(ray,out var wall,reach,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))reach=wall.distance;
            foreach(var star in stars){
                var offset=star.body.position-ray.origin;
                float depth=Vector3.Dot(offset,ray.direction);
                if(depth<=0 || depth>=reach)continue;
                if((offset-ray.direction*depth).sqrMagnitude>star.pickRadius*star.pickRadius)continue;
                reach=depth;picked=star.body.GetComponent<Renderer>();
            }
            return picked && Brightness>0;
        }
        void SpawnDeck(bool ready=false)
        {
            var surface=ChapterLesson.Block(transform,"Starfield floor",dock,deckSize,solidPlatform);
            var deck=new Deck{surface=surface,solid=surface.GetComponent<BoxCollider>(),heading=Random.onUnitSphere,
                age=ready?fadeSeconds:0};
            deck.heading.x=Mathf.Abs(deck.heading.x);
            decks.Add(deck);newest=deck;emptyTime=0;
            Draw(deck,ready?1:0);
        }
        void Draw(Deck deck,float visibility)
        {
            var material=visibility>=1?solidPlatform:fadingPlatform;
            if(deck.surface.sharedMaterial!=material)deck.surface.sharedMaterial=material;
            var color=Color.white;
            color.a=visibility;
            props.Clear();props.SetColor("_BaseColor",color);
            props.SetFloat("_CorridorPureWhite",1);
            props.SetFloat("_PlayableFloor",2);
            props.SetFloat("_FloorSentenceRegion",IlluminationEffects.Index(Space.Starfield));
            props.SetFloat("_Dissolve",1-visibility);
            deck.surface.SetPropertyBlock(props);
        }
        public void Respawn()
        {
            if(newest==null || newest.retiring || Vector3.Distance(newest.surface.transform.localPosition,dock)>.45f)
                SpawnDeck();
            newest.age=0;newest.speed=0;fallTime=0;lostRide=false;
            player.Teleport(transform.TransformPoint(dock+Vector3.up*deckSize.y),transform.rotation*Quaternion.Euler(0,90,0));
        }
        void UpdateRideTrail(float upwardSpeed)
        {
            float target=FullRideTrailPixels*Mathf.Clamp01(upwardSpeed/starSpeed);
            float next=Mathf.MoveTowards(rideTrailPixels,target,FullRideTrailPixels*Time.unscaledDeltaTime/.16f);
            if(next==rideTrailPixels)return;
            rideTrailPixels=next;
            inscriptionMaterial.SetFloat("_RideTrailPixels",next);
        }
        void OnDisable()
        {
            rideTrailPixels=0;
            if(inscriptionMaterial)inscriptionMaterial.SetFloat("_RideTrailPixels",0);
        }
        void Update()
        {
            if(starLight!=null && Brightness!=targetBrightness)
                Brightness=RoomLighting.AdvanceLevel(Brightness,targetBrightness,
                    Time.unscaledDeltaTime/Mathf.Max(.01f,lesson.Field.stateSource.transitionDuration),starLight.FinishFraction);
            if(!lesson || !passage.InLesson || passage.Transitioning || passage.entry.Busy){
                UpdateRideTrail(0);
                return;
            }
            float dt=Time.deltaTime;
            float eyeHeight=transform.InverseTransformPoint(player.view.position).y;
            bool skyVisible=lesson.InStarfield || lesson.Openness>0;
            if(starColumn.gameObject.activeSelf!=skyVisible){
                starColumn.gameObject.SetActive(skyVisible);
                constellation.gameObject.SetActive(skyVisible);
            }
            float arrival=lesson.InStarfield ? Mathf.InverseLerp(whiteLayerHeight-5,whiteLayerHeight,eyeHeight-player.view.localPosition.y) : 0;
            passage.Transitions.PreviewWhite(passage.entry,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.99f,arrival)));
            bool rise=floorMotion.HasMotion(SentenceMotion.FloorToLight) && Brightness>0;
            bool wander=floorMotion.HasMotion(SentenceMotion.Floor);
            // Closed geometry hides the sky but also prevents an playground floor command
            // from exhausting the dock before the charge door is first opened.
            if(lesson.Openness>0 || lesson.InStarfield)unlocked=true;
            float lampLevel=Brightness*passage.entry.sentenceRuntime.LampBoost(Space.Starfield);
            // Match the colour-space conversion of CorridorStars' MaterialPropertyBlock.SetColor.
            var emission=Color.white*(starStyle.emission*lampLevel);
            starMaterial.SetVector("_EmissionColor",QualitySettings.activeColorSpace==ColorSpace.Linear?emission.linear:emission);
            float brightness=trailEmission*lampLevel;
            trailMaterial.SetColor("_BaseColor",new Color(brightness,brightness,brightness,Brightness));
            foreach(var star in stars){
                var p=star.body.localPosition;
                p.y+=dt*star.speed;
                if(p.y>=35)p.y=Mathf.Repeat(p.y+17,52)-17;
                star.body.localPosition=p;
                // The ChapterOne diamond is flat. Keep its vertical axis upright as the observer moves.
                var facing=Vector3.ProjectOnPlane(star.body.position-player.view.position,Vector3.up);
                if(facing.sqrMagnitude>.0001f)star.body.rotation=Quaternion.LookRotation(facing);
            }
            DrawArrivalHalos(arrival,lampLevel);
            if(!unlocked)return;
            float riderRiseSpeed=0;
            for(int i=decks.Count-1;i>=0;i--){
                var deck=decks[i];
                riderRiseSpeed=Mathf.Max(riderRiseSpeed,Tick(deck,rise,wander,dt));
                if(deck.retiring && deck.fade>=1){Destroy(deck.surface.gameObject);decks.RemoveAt(i);}
            }
            UpdateRideTrail(riderRiseSpeed);
            if(newest==null || newest.retiring || Vector3.Distance(newest.surface.transform.localPosition,dock)>clearDistance){
                emptyTime+=dt;
                if(emptyTime>=refreshDelay)SpawnDeck();
            }else emptyTime=0;
            // A failed ride can end well above the dock. Count the visible fall from release.
            if(lostRide && player.VerticalVelocity<0)fallTime+=dt;
            float y=transform.InverseTransformPoint(player.transform.position).y;
            if(y < -3.8f || fallTime>=1.65f)passage.FinishLesson(false);
        }
        bool unlocked;
        // Returns the vertical speed this board imparted to the rider this frame.
        float Tick(Deck deck,bool rise,bool wander,float dt)
        {
            deck.age+=dt;
            var t=deck.surface.transform;
            var position=t.localPosition;
            bool rider=player.StandingOn(deck.solid);
            if(rider && !deck.retiring && passage.entry.TryEndExhibitionAtPlatform())return 0;
            if(rider && !deck.retiring){lostRide=false;fallTime=0;}
            if(deck.retiring){
                deck.fade=Mathf.Min(1,deck.fade+dt/fadeSeconds);
                Draw(deck,1-deck.fade);
                if(deck.fade>=1){if(rider)lostRide=true;deck.solid.enabled=false;}
                return 0;
            }
            Draw(deck,Mathf.Clamp01(deck.age/fadeSeconds));
            if(deck.age<fadeSeconds+departureDelay || !rise && !wander){deck.speed=0;return 0;}
            deck.speed=Mathf.MoveTowards(deck.speed,1,dt/accelerationSeconds);
            Vector3 delta;
            if(rise){
                delta=Vector3.up*(starSpeed*deck.speed*dt);
            }else{
                deck.turnIn-=dt;
                if(deck.turnIn<=0){
                    deck.heading=(deck.heading+Random.insideUnitSphere*.42f).normalized;
                    deck.turnIn=Random.Range(.45f,1.15f);
                }
                // Reflect the drifting board away from the doorway and the lower sky boundary.
                if(position.x<=dock.x && deck.heading.x<0)deck.heading.x=-deck.heading.x;
                if(position.y<dock.y-.4f && deck.heading.y<0)deck.heading.y=-deck.heading.y;
                if(Mathf.Abs(position.z)>4 && position.z*deck.heading.z>0)deck.heading.z=-deck.heading.z;
                delta=deck.heading*(driftSpeed*deck.speed*dt);
                deck.travelled+=delta.magnitude;
            }
            var travel=transform.TransformVector(delta);
            player.CarryOn(deck.solid,travel);
            t.localPosition=position+delta;
            Physics.SyncTransforms();
            if(rise && t.localPosition.y>=whiteLayerHeight){
                if(rider)passage.FinishLesson(true);
                else deck.retiring=true;
            }else if(!rise && (deck.travelled>=driftRange || t.localPosition.y>=whiteLayerHeight-3))
                deck.retiring=true;
            return rider && Time.unscaledDeltaTime>0 ? travel.y/Time.unscaledDeltaTime : 0;
        }
        void OnDestroy()
        {
            if(arrivalMaterial)Destroy(arrivalMaterial);
            if(wakeMesh)Destroy(wakeMesh);
            if(starMesh)Destroy(starMesh);
            if(inscriptionMaterial)Destroy(inscriptionMaterial);
            if(trailMaterial)Destroy(trailMaterial);
            if(fadingPlatform)Destroy(fadingPlatform);
            if(starMaterial)Destroy(starMaterial);
        }
    }
}
