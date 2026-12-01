using System.Collections;
using System.Collections.Generic;
using PuzzleApple.V5.Cognition;
using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class ChargeDoor : IlluminatedChargeDoor, IProgressBoundary, ISentenceOutputState<ChargeDoor.LiftState>
    {
        [Min(.1f)] public float width=3.6f,height=3.8f;
        [Min(.01f)] public float chargeRate=.19f,decayRate=.12f,bonus=1.5f;
        [Min(.1f)] public float riseSeconds=2.2f,lowerSeconds=1.6f,warningSeconds=.4f,fallSeconds=.5f;
        public AudioClip strainClip,slamClip;
        public ObservationLesson lesson;
        [Header("Energy sources")]
        [Range(0,1)] public float baseEnergy=.005f,doorCapacity=.4f,dockedCapacity=.595f,passingCapacity=.1f;
        [Range(0,1)] public float incompleteLimit=.95f;
        [Min(.1f)] public float passingRadius=4,doorEmission=1.5f,colorFadeSeconds=1.5f;
        [Min(0)] public float railGap=.22f;
        public Color fullWarmColor=new Color(1,.90f,.85f);
        public Transform Leaf {get;private set;}
        LiftState travel = new LiftState {fallTime = -1};
        public float Lift
        {
            get => travel.lift;
            private set { if (travel.lift == value) return; travel.lift = value; BoundaryChanged?.Invoke(); }
        }
        public float BoundaryProgress => Lift;
        public bool AllowsConnection => Lift > 0;
        public event System.Action BoundaryChanged;
        public float TotalEnergy {get;private set;}
        public float DoorEnergy=>doorEnergy;
        public float DockedEnergy=>dockedEnergy;
        public float PassingEnergy=>passingEnergy;
        public float Warmth=>appearance?.Warmth ?? 0;
        public float PassingHint=>Mathf.Max(proximityHint[0],Mathf.Max(proximityHint[1],proximityHint[2]));
        public bool Charged=>TotalEnergy>=.99999f;
        public bool Falling=>travel.fallTime>=0;
        public bool Stunned {get;private set;}
        public float NicheBloomWeight(Transform eye) =>
            NicheBloomWeight(eye,transform.TransformPoint(new Vector3(0,height*.5f,LeafZ)));
        internal static float NicheBloomWeight(Transform eye,Vector3 centre)
        {
            var toDoor=centre-eye.position;
            float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,14,toDoor.magnitude));
            float facing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.75f,Vector3.Dot(eye.forward,toDoor.normalized)));
            return Mathf.Lerp(1,.12f,facing*Mathf.Lerp(.85f,1,near));
        }
        float doorEnergy,dockedEnergy,passingEnergy,fullLimit;
        readonly float[] proximityHint=new float[3];
        readonly float[] nextHint=new float[3];
        Renderer passageFloor;
        ChargeDoorAppearance appearance;
        Material inscription;
        ProgressLock gate;
        PassageJourney journey;
        AudioSource audioSource;
        [System.Serializable]
        public struct LiftState
        {
            public float lift, fallTime, fallFrom;
        }
        public LiftState CaptureState() => travel;
        public bool TryRestoreState(LiftState state)
        {
            if (!Leaf || Stunned || !(state.lift >= 0 && state.lift <= 1) ||
                !(state.fallFrom >= 0 && state.fallFrom <= 1)) return false;
            bool falling = state.fallTime >= 0;
            if (falling ? !(state.fallTime < warningSeconds + fallSeconds && state.lift > 0 && state.lift <= state.fallFrom)
                        : state.fallTime != -1 || state.lift > 0 && !Charged) return false;
            float next = falling ? state.lift : Mathf.SmoothStep(0, 1, state.lift);
            if (next < SlabFraction && PlayerInDescent(SlabFraction, next)) return false;
            if (falling || Falling) flash = falling ? Mathf.Max(0, warningSeconds - state.fallTime) : 0;
            travel.fallFrom = state.fallFrom;
            travel.fallTime = state.fallTime;
            Lift = state.lift;
            appearance.SetRise((height+OpenClearance)*next);
            Physics.SyncTransforms();
            return true;
        }
        float flash,glyphGlow;
        public Vector3 RoomLanding=>transform.TransformPoint(new Vector3(0,.08f,-2));
        public Vector3 StairLanding=>transform.TransformPoint(new Vector3(0,.12f,2.35f));
        // The collider follows the complete lift. Only the part below the pocket mouth
        // is exposed, including in depth, reflection and shadow passes.
        internal sealed class RetractingSlab
        {
            readonly Mesh mesh;
            readonly Renderer renderer;
            readonly Vector3[] vertices;
            readonly bool[] upper;
            readonly float height;
            float lastRise;
            public RetractingSlab(Renderer surface)
            {
                renderer=surface;
                height=surface.transform.localScale.y;
                mesh=surface.GetComponent<MeshFilter>().mesh;
                mesh.MarkDynamic();
                vertices=mesh.vertices;
                upper=System.Array.ConvertAll(vertices,v=>v.y>0);
            }
            public void SetRise(float rise)
            {
                if(rise==lastRise)return;
                lastRise=rise;
                renderer.enabled=rise<height;
                if(!renderer.enabled)return;
                float top=.5f-rise/height;
                for(int i=0;i<vertices.Length;i++)if(upper[i])vertices[i].y=top;
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
            }
            public void Dispose()=>Destroy(mesh);
        }
        internal const float OpenClearance=.012f;
        internal const float WallHalfDepth=PassageJourney.RoomWallThickness*.5f,LeafDepth=.22f,RailWidth=.055f;
        public float MouthWidth=>width;
        public float MouthHeight=>height;
        internal const float SlabCentre=0;
        public float LeafZ=>SlabCentre;
        internal float PocketBorder=>railGap+RailWidth;
        internal float StripCentreOffset(float stripWidth)=>railGap+stripWidth*.5f;
        public bool Owns(Collider hit)=>appearance!=null && appearance.Owns(hit);
        internal bool IsDoorwayFloor(Collider hit)=>passageFloor && hit.transform==passageFloor.transform;
        public bool OnStairSide(Vector3 local)=>local.z>=journey.RoomStart+journey.roomSize.z && local.z<journey.RoomStart+journey.roomSize.z+(journey.Ascent?journey.Ascent.TopZ+4:4) && Mathf.Abs(local.x)<=width;
        public bool Paused=>!journey.enabled || !journey.entry.room.Opened || journey.entry.ConfirmingExit ||
            journey.entry.portableClosure&&journey.entry.portableClosure.Isolated;
        public bool LessonAcquired=>lesson && journey.entry.board.State.HasAcquired(lesson.acquisitionId);
        public PassageJourney.LightSpace ControlSpaces=>gate ? gate.BoundarySpaces : 0;
        public bool TryCollectLesson(){
            if(!lesson || LessonAcquired || journey.entry.chamberLight.Collecting)return false;
            journey.entry.chamberLight.CollectObservation(lesson,showWord:false);return true;
        }

        public void Build(PassageJourney owner)
        {
            journey=owner;
            gate=GetComponent<ProgressLock>();
            if(!lesson)lesson=Resources.Load<ObservationLesson>("V5/ChargeDoorLesson");
            // The world already supplies the lit door before its room joins the sentence scope.
            doorEnergy=doorCapacity;
            fullLimit=incompleteLimit;
            TotalEnergy=Mathf.Clamp(baseEnergy+doorEnergy,baseEnergy,fullLimit);
            transform.SetParent(owner.Root,false);
            transform.localPosition=Vector3.forward*(owner.RoomStart+owner.roomSize.z);
            inscription=new Material(Resources.Load<Shader>("V5/DoorInscription"));
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;audioSource.spatialBlend=1;
            appearance=new ChargeDoorAppearance(transform,owner,"Charge door slab",owner.LightStyle.LampIntensity(.25f));
            float run=WhiteAscent.StairStart;
            passageFloor=Block("Doorway floor",new Vector3(0,-.15f,run*.5f),new Vector3(MouthWidth,.3f,run),owner.roomMaterial,true).GetComponent<Renderer>();
            Leaf=appearance.Slab.transform;
            BuildInscriptions(transform,Leaf,width,height,owner.entry.board.Catalog,inscription);
            Draw();
        }
        internal static void BuildInscriptions(Transform parent,Transform slab,float width,float height,
            CognitionCatalog catalog,Material inscription)
        {
            var ink=new MaterialPropertyBlock();
            inscription.SetFloat("_PocketTop",parent.TransformPoint(Vector3.up*height).y);
            float scale=Mathf.Min(width/3.6f,height/3.8f);
            var words=new[]{"light","move","door"};
            var back=new GameObject("Stair-side inscriptions").transform;
            back.SetParent(slab,false);
            for(int side=0;side<2;side++){
                var facing=Quaternion.Euler(0,side*180,0);
                for(int i=0;i<words.Length;i++){
                    var mark=GameObject.CreatePrimitive(PrimitiveType.Quad);
                    mark.name="Carved "+words[i];
                    mark.layer=slab.gameObject.layer;
                    mark.transform.SetParent(parent,false);
                    mark.transform.localRotation=facing;
                    mark.transform.localPosition=Vector3.forward*SlabCentre+facing*new Vector3((i-1)*.93f*scale,height*.52f,-LeafDepth*.5f-.003f);
                    mark.transform.localScale=Vector3.one*(.78f*scale);
                    mark.transform.SetParent(side==0?slab:back,true);
                    var col=mark.GetComponent<Collider>();col.enabled=false;Destroy(col);
                    var glyph=mark.GetComponent<Renderer>();glyph.sharedMaterial=inscription;
                    glyph.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    ink.SetTexture("_MainTex",catalog.Word(words[i]).Symbol.texture);
                    glyph.SetPropertyBlock(ink);
                }
            }
        }


        public void BindFloor(Renderer floor)
        {
            Vector3 sample=transform.TransformPoint(new Vector3(0,height*.5f,-.3f));
            passageFloor.gameObject.layer=floor.gameObject.layer;
            BindFinish(passageFloor,floor.sharedMaterial,sample);
            var ink=new MaterialPropertyBlock();
            passageFloor.GetPropertyBlock(ink);
            ink.SetFloat("_PlayableFloor",1);
            passageFloor.SetPropertyBlock(ink);
        }
        internal static void BindFinish(Renderer piece,Material material,Vector3 sample)
        {
            piece.sharedMaterial=material;
            var properties=new MaterialPropertyBlock();
            properties.SetVector("_NicheFillAnchor",new Vector4(sample.x,sample.y,sample.z,1));
            properties.SetFloat("_EdgeWidth",0);
            piece.SetPropertyBlock(properties);
        }
        public Transform Block(string label,Vector3 position,Vector3 size,Material mat,bool solid)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=label;
            g.transform.SetParent(transform,false);g.transform.localPosition=position;g.transform.localScale=size;
            g.GetComponent<Renderer>().sharedMaterial=mat;
            if(!solid){var col=g.GetComponent<Collider>();col.enabled=false;Destroy(col);}
            return g.transform;
        }
        public Vector3 Slot(int index,int count)
        {
            // Distribute the perimeter by arc length, starting at the left foot.
            float slotX=MouthWidth*.5f+StripCentreOffset(RailWidth);
            float arc=(index+.5f)/Mathf.Max(1,count)*(MouthHeight*2+2*slotX);
            Vector3 p=arc<MouthHeight?new Vector3(-slotX-.35f,arc,-.67f):
                arc<MouthHeight+2*slotX?new Vector3(arc-MouthHeight-slotX,MouthHeight+railGap+.20f,-.67f):
                new Vector3(slotX+.35f,2*MouthHeight+2*slotX-arc,-.67f);
            return transform.TransformPoint(p);
        }
        float DistanceToRail(Vector3 p,int rail){
            float railX=width*.5f+StripCentreOffset(RailWidth);
            float railHeight=height+railGap;
            var closest=rail==1?new Vector3(Mathf.Clamp(p.x,-railX,railX),railHeight,-WallHalfDepth):
                new Vector3(rail==0?-railX:railX,Mathf.Clamp(p.y,0,railHeight),-WallHalfDepth);
            return Vector3.Distance(closest,p);
        }
        internal float DistanceToNearestRail(Vector3 local,out int nearest)
        {
            nearest=0;
            float distance=DistanceToRail(local,0);
            for(int rail=1;rail<3;rail++){
                float next=DistanceToRail(local,rail);
                if(next<distance){distance=next;nearest=rail;}
            }
            return distance;
        }
        void Charge(float dt){
            var runtime=journey.entry.sentenceRuntime;
            const PassageJourney.LightSpace room=PassageJourney.LightSpace.FarRoom;
            bool held=LightHeld;
            if(!InSentenceRegion)return;
            float gain=chargeRate*(runtime.HasIntent(SentenceAction.Illuminate,SentenceCapabilityCatalog.Default.light,room)?bonus:1);
            float dockedPower=0,passing=0;
            System.Array.Clear(nextHint,0,nextHint.Length);
            foreach(var lamp in journey.Lamps){
                if(!lamp)continue;
                if(lamp.Docked){if(lamp.AtChargeDoor)dockedPower+=lamp.ChargePower;continue;}
                var p=transform.InverseTransformPoint(lamp.transform.position);
                float distance=DistanceToNearestRail(p,out int nearest);
                float influence=Mathf.Clamp01(1-distance/passingRadius)*journey.Brightness;
                passing+=influence;nextHint[nearest]=Mathf.Max(nextHint[nearest],influence);
            }
            float fraction=Mathf.Clamp01(dockedPower/Mathf.Max(.0001f,journey.ChargePowerRequired));
            float dockTarget=dockedCapacity*fraction*journey.Brightness;
            float passTarget=passingCapacity*Mathf.Clamp01(passing);
            float Approach(float current,float target)=>Mathf.MoveTowards(current,target,dt*(target>current?gain:decayRate));
            doorEnergy=Approach(doorEnergy,held?doorCapacity:0);
            dockedEnergy=Approach(dockedEnergy,dockTarget);passingEnergy=Approach(passingEnergy,passTarget);
            for(int i=0;i<3;i++)proximityHint[i]=Mathf.MoveTowards(proximityHint[i],nextHint[i],dt/.8f);
            bool full=held && fraction>=.99999f && journey.Brightness>=.999f;
            // Lifting the incomplete cap must not reveal accumulated energy in a single frame.
            fullLimit=Approach(fullLimit,full ? 1 : incompleteLimit);
            TotalEnergy=Mathf.Clamp(baseEnergy+doorEnergy+dockedEnergy+passingEnergy,baseEnergy,fullLimit);
        }
        internal static float FadeGlow(float current,bool powered,float dt) =>
            Mathf.MoveTowards(current,powered ? 1 : 0,dt/.8f);

        void Update(){
            if(!Leaf || Paused)return;
            AdvanceGlow();
            if(Time.deltaTime<=0){Draw();return;}
            float dt=Time.deltaTime;
            Charge(dt);
            flash=Mathf.Max(0,flash-dt);
            float before=SlabFraction;
            if(!Charged && Lift>0 && !Falling){
                travel.fallTime=0;travel.fallFrom=before;
                flash=warningSeconds;
                if(strainClip)audioSource.PlayOneShot(strainClip);
            }
            if(Falling){
                travel.fallTime+=dt;
                float t=Mathf.Clamp01((travel.fallTime-warningSeconds)/fallSeconds);
                Lift=Mathf.Max(0,travel.fallFrom*(1-t*t)-Mathf.Min(travel.fallFrom,.008f)*Mathf.Clamp01(travel.fallTime/warningSeconds));
                if(t>=1 || Lift<=0){Lift=0;travel.fallTime=-1;}
            }else if(Charged){
                var feet=transform.InverseTransformPoint(journey.entry.player.transform.position);
                feet.z-=LeafZ;
                bool near=PassageEntranceDoor.WithinSensor(feet,width,height,journey.sensorRange,journey.sensorRange);
                Lift=Mathf.MoveTowards(Lift,near?1:0,dt/(near?riseSeconds:lowerSeconds));
            }
            appearance.SetRise((height+OpenClearance)*SlabFraction);
            if(before>SlabFraction){
                CheckImpact(before);
                if(Lift==0){
                    if(journey.floorSurface)journey.floorSurface.Impact(transform.TransformPoint(Vector3.zero),Vector3.up);
                    if(slamClip)audioSource.PlayOneShot(slamClip);
                }
            }
            Draw();
        }
        void Draw(){
            var rt=journey.entry.sentenceRuntime;
            // The engraving remains visible below its gradually illuminated surface.
            inscription.SetFloat("_ExposureGain",rt?Mathf.Pow(2,-rt.WorldExposure):1);
            bool warm=Charged && rt && rt.HasIntent(SentenceAction.Illuminate,SentenceCapabilityCatalog.Default.light,PassageJourney.LightSpace.FarRoom);
            appearance.Draw(Mathf.Max(flash>0?.015f:0,TotalEnergy),DoorGlow,rt?rt.LampBoost(PassageJourney.LightSpace.FarRoom):1,
                warm,flash>0,proximityHint);
            var color=Color.Lerp(Color.white,fullWarmColor,Warmth);
            glyphGlow=Mathf.MoveTowards(glyphGlow,Charged?1:0,Time.unscaledDeltaTime/.8f);
            inscription.SetColor("_GlyphEmission",color*(.3f*glyphGlow));
        }
        internal void DrawChargeTrack(Transform[] fills,Transform[] grooves,float width,float height,float charge)
        {
            float railX=width*.5f+StripCentreOffset(RailWidth);
            float railHeight=height+railGap;
            float topWidth=2*railX+RailWidth;
            float remaining=charge*(2*railHeight+topWidth);
            for(int i=0;i<fills.Length;i++){
                float length=i==1?topWidth:railHeight;
                float t=Mathf.Clamp01(remaining/length);
                DrawRail(fills[i],i,0,t,railX,railHeight);
                DrawRail(grooves[i],i,t,1,railX,railHeight);
                remaining-=length;
            }
        }
        internal static void DrawRail(Transform strip,int index,float from,float to,float railX,float railHeight)
        {
            bool vertical=index!=1;
            float length=vertical?railHeight:2*railX+RailWidth;
            float span=(to-from)*length;
            strip.gameObject.SetActive(span>.00001f);
            if(span<=.00001f)return;
            float mid=(from+to)*.5f;
            float x=vertical?(index==0?-railX:railX):(mid-.5f)*length;
            float y=vertical?(index==0?mid:1-mid)*length:railHeight+RailWidth*.5f;
            strip.localPosition=new Vector3(x,y,-WallHalfDepth-.003f);
            strip.localScale=vertical?new Vector3(RailWidth,span,1):new Vector3(span,RailWidth,1);
        }
        float SlabFraction=>Falling?Lift:Mathf.SmoothStep(0,1,Lift);
        void CheckImpact(float before){
            if (Stunned || !PlayerInDescent(before, SlabFraction)) return;
            bool stairs = transform.InverseTransformPoint(journey.entry.player.GetComponent<CharacterController>().bounds.center).z > LeafZ;
            StartCoroutine(Stun(stairs));
        }
        bool PlayerInDescent(float before, float next)
        {
            var player=journey.entry.player;
            var capsule=player.GetComponent<CharacterController>();
            var centre=transform.InverseTransformPoint(capsule.bounds.center);
            float head=centre.y+capsule.bounds.extents.y;
            return Mathf.Abs(centre.x)<=width*.5f+capsule.radius && Mathf.Abs(centre.z-LeafZ)<=.2f+capsule.radius &&
                head>=next*(height+OpenClearance) && centre.y-capsule.bounds.extents.y<=before*(height+OpenClearance);
        }
        public void RecoverFromFall(){if(!Stunned)StartCoroutine(Stun(false,false));}
        IEnumerator Stun(bool stairs,bool impact=true){
            Stunned=true;
            var e=journey.entry;var p=e.player;var panel=e.board.Panel;
            bool move=p.MovementLocked,look=p.CinematicLocked,input=panel.InputBlocked;
            var output=e.chamberLight.GetComponent<ReticleBackground>();
            p.MovementLocked=p.CinematicLocked=panel.InputBlocked=true;
            var start=p.view.rotation;var up=Quaternion.AngleAxis(-35,p.view.right)*start;
            try{
                for(float t=0;t<.38f;t+=Time.unscaledDeltaTime){
                    if(impact)p.view.rotation=Quaternion.Slerp(start,up,Mathf.Clamp01(t/.3f));
                    output.WorldVisibility=1-Mathf.SmoothStep(0,1,t/.38f);yield return null;
                }
                output.WorldVisibility=0;
                p.Teleport(stairs?StairLanding:RoomLanding,transform.rotation);
                yield return null;
                for(float t=0;t<.5f;t+=Time.unscaledDeltaTime){output.WorldVisibility=Mathf.SmoothStep(0,1,t/.5f);yield return null;}
            }finally{output.WorldVisibility=1;p.MovementLocked=move;p.CinematicLocked=look;panel.InputBlocked=input;p.SuppressInteractionThisFrame();Stunned=false;}
        }
        void OnDestroy(){appearance?.Dispose();if(inscription)Destroy(inscription);}
    }
}
