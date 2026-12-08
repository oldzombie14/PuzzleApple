using UnityEngine;

namespace PuzzleApple.V5
{
    [DefaultExecutionOrder(-50)]
    public sealed class BehaviourObserver : MonoBehaviour
    {
        public WorldEntry entry;
        public ObservableBehaviour[] targets=new ObservableBehaviour[0];
        public ObservationRing ring;
        [Min(.1f)] public float range=40;
        [Range(0,6)] public float trackingSlackDegrees=2.5f;
        [Range(.1f,1)] public float moveObservationSpeed=.35f;
        [Min(.1f)] public float wallRingRadius=2.1f;
        [Min(0)] public float wallRingClearance=2.4f;
        public ObservableBehaviour Target {get;private set;}
        public float Progress {get;private set;}
        bool WordOnly => Target.wordOnly || (Target == entry.journey.movementObservation && !entry.journey.LampsLit) ||
            (Target==sphereObservation && trackedMember is Collider member && !ObservedSphereRoom.IsLit(member));
        MoveTutorialRoom ObservedSphereRoom => entry.journey.InDarkRoom ? entry.journey.DarkRoom : entry.journey.Tutorial;
        public bool Known => Target && (entry.board.State.HasAcquired(Target.lesson.acquisitionId) ||
            WordOnly && entry.board.State.Knows(Target.lesson.verb.Id));
        internal bool MoveLearned => entry.board.State.Knows("move");
        float HoldDuration(bool known) => Mathf.Max(.1f,known && Target.lesson.knownHoldDuration>0
            ? Target.lesson.knownHoldDuration : Target.lesson.holdDuration);
        public bool Showing=>Target&&(FinishingMove || CanObserve);
        bool completedHold;
        float observationSpeed=1;
        const float MoveWaveTailSeconds=.12f;
        const float MoveSpeedRecoverySeconds=.12f;
        double moveWordAt;
        internal bool FinishingMove => moveWordAt>Time.unscaledTimeAsDouble;
        internal float MoveWaveProgress { get; private set; }
        Renderer markedWall;
        bool firstLearnedMoveInTutorial;
        MaterialPropertyBlock markProperties;
        float lastWallProgress=-1, lastWallOpacity=-1;

        internal void BindWallMark(Renderer wall,Renderer blocker)
        {
            markedWall=wall;
            markProperties=new MaterialPropertyBlock();
            wall.GetPropertyBlock(markProperties);
            var t=wall.transform;
            var center=blocker.bounds.center+Vector3.up*(blocker.bounds.extents.y+wallRingRadius+wallRingClearance);
            var local=t.InverseTransformPoint(center);
            markProperties.SetVector("_ObservationMark",new Vector4(local.x,local.y,
                t.TransformVector(Vector3.right).magnitude/wallRingRadius,t.TransformVector(Vector3.up).magnitude/wallRingRadius));
            markProperties.SetVector("_ObservationArc",new Vector4(ring.topGap*Mathf.Deg2Rad*.5f,
                ring.thickness/(2*ring.radius),ring.progressThickness/(2*ring.radius),ring.idleAlpha));
            markProperties.SetFloat("_ObservationTrackAlpha",ring.loadingTrackAlpha);
            var eye=entry.chamberLight.hoverEye;
            var sprite=eye.sprite;
            var alignment=eye.GetComponent<SpriteContentAlignment>();
            var rect=sprite.rect;
            var size=eye.rectTransform.rect.size;
            var tex=sprite.texture;
            var content=alignment?alignment.contentCentre:new Vector2(.5f,.5f);
            markProperties.SetTexture("_ObservationEye",tex);
            markProperties.SetVector("_ObservationEyeUV",new Vector4((rect.x+content.x*rect.width)/tex.width,
                (rect.y+content.y*rect.height)/tex.height,ring.radius/size.x*rect.width/tex.width,
                ring.radius/size.y*rect.height/tex.height));
            wall.SetPropertyBlock(markProperties);
            lastWallProgress=-1;
        }

        void UpdateWallMark(float progress)
        {
            if(!markedWall)return;
            float opacity=MoveLearned ? (firstLearnedMoveInTutorial ? entry.chamberLight.knownEyeAlpha : 0) : 1;
            if(progress==lastWallProgress && opacity==lastWallOpacity)return;
            markedWall.GetPropertyBlock(markProperties);
            markProperties.SetFloat("_ObservationProgress",progress);
            markProperties.SetFloat("_ObservationOpacity",opacity);
            markedWall.SetPropertyBlock(markProperties);
            lastWallProgress=progress;
            lastWallOpacity=opacity;
        }

        void UpdateMoveFeedback()
        {
            bool observingMove=Target && Target.lesson.verb.Id=="move";
            float progress=observingMove?Progress:0;
            UpdateWallMark(progress);
            float speed=1;
            bool known=observingMove && Known;
            float duration=observingMove?HoldDuration(known):0;
            float threshold=entry.chamberLight.clickDuration;
            // A known hold shows the word immediately, so its wave finishes with the bar.
            float waveDuration=Mathf.Max(.001f,duration-threshold)+(known?0:MoveWaveTailSeconds);
            float focusSeconds=progress*duration-threshold;
            MoveWaveProgress=known && completedHold?1:0;
            if(moveWordAt>0){
                float sinceWord=(float)(Time.unscaledTimeAsDouble-moveWordAt);
                MoveWaveProgress=Mathf.Clamp01(1+sinceWord/waveDuration);
                speed=Mathf.SmoothStep(moveObservationSpeed,1,sinceWord/MoveSpeedRecoverySeconds);
                observationSpeed=speed;
            }else if(observingMove && focusSeconds>0 && Showing && !completedHold){
                MoveWaveProgress=Mathf.Clamp01(focusSeconds/waveDuration);
                if(!known)speed=Mathf.SmoothStep(1,moveObservationSpeed,focusSeconds/.14f);
            }
            // Recover in real time even if a "no move" command freezes the world on release.
            observationSpeed=speed<observationSpeed?speed:Mathf.MoveTowards(observationSpeed,speed,Time.unscaledDeltaTime/.16f);
            if(entry.sentenceRuntime)entry.sentenceRuntime.SetObservationSpeed(observationSpeed);
        }
        void Start(){ring.raycastTarget=false;}
        public bool CanObserve=>entry.Entered&&!entry.Busy&&!entry.ConfirmingExit&&entry.room.Opened&&
            entry.player.CanInteractWithWorld&&entry.chamberLight.isActiveAndEnabled&&!entry.chamberLight.Collecting&&!entry.chamberLight.ShowingKnown;
        public ObservableBehaviour FindTarget()=>FindTarget(out _);
        Component trackedMember;
        ObservableBehaviour FindTarget(out Component member,bool tracking=false)
        {
            member=null;
            if(!CanObserve)return null;
            var ray=new Ray(entry.player.view.position,entry.player.view.forward);
            var journey = entry.journey;
            if (journey && journey.InCorridor && journey.ActiveStars && journey.ActiveStars.Moving)
            {
                member = entry.chamberLight.PickStar(ray, range, out _);
                if(!member && tracking && Target==journey.ActiveStars.Observation && trackedMember is Renderer star){
                    var toward=star.bounds.center-ray.origin;
                    var direction=Vector3.RotateTowards(ray.direction,toward.normalized,trackingSlackDegrees*Mathf.Deg2Rad,0);
                    if(entry.chamberLight.PickStar(new Ray(ray.origin,direction),range,out _)==star)member=star;
                }
                if (member) return journey.ActiveStars.Observation;
            }
            var spheres = SphereObservation();
            if (spheres && (journey.InTutorial || journey.InDarkRoom) && !entry.sentenceRuntime.MotionFrozen &&
                (!entry.portableClosure || !entry.portableClosure.Isolated))
            {
                spheres.members = ObservedSphereRoom.MovingSpheres();
                member = spheres.MemberAt(ray, range,tracking && Target==spheres?trackedMember as Collider:null,trackingSlackDegrees);
                if (member) return spheres;
            }
            foreach(var target in targets)
                if(target&&(member=target.MemberAt(ray,range,tracking && Target==target?trackedMember as Collider:null,trackingSlackDegrees)))return target;
            return null;
        }
        // The move tutorial's floating and blocking spheres teach the same lesson as the corridor stars.
        ObservableBehaviour sphereObservation;
        ObservableBehaviour SphereObservation()
        {
            var journey = entry.journey;
            if (sphereObservation || !journey || !journey.Tutorial || !journey.movementObservation) return sphereObservation;
            sphereObservation = journey.Tutorial.gameObject.AddComponent<ObservableBehaviour>();
            sphereObservation.lesson = journey.movementObservation.lesson;
            sphereObservation.aimToleranceDegrees = journey.movementObservation.aimToleranceDegrees;
            return sphereObservation;
        }
        void NoteMoveSource()
        {
            if (Target.lesson.verb.Id != "move") return;
            if (!MoveLearned) firstLearnedMoveInTutorial = entry.journey.InTutorial;
            var library = entry.board.GetComponentInChildren<WordLibrary>(true);
            if (!library) library = FindFirstObjectByType<WordLibrary>();
            if (library) library.NoteMoveSource(Target == sphereObservation && sphereObservation
                ? WordLibrary.MoveOrigin.Spheres : WordLibrary.MoveOrigin.Stars);
        }
        // ChamberLight routes the shared left-button gesture before deciding noun collection.
        public void Advance(bool held,float realDeltaTime)
        {
            // A full bar commits the pickup. Keep both rings full through the final crest, even on release.
            if(FinishingMove)return;
            if(!entry.chamberLight.Collecting)moveWordAt=0;
            if(!held){completedHold=false;Progress=0;Target=FindTarget(out trackedMember);return;}
            if(completedHold)return;
            var next=FindTarget(out var member,Progress>0);
            if(next!=Target||member!=trackedMember){Progress=0;Target=next;trackedMember=member;}
            if(!Target){Progress=0;return;}
            bool move=Target.lesson.verb.Id=="move";
            bool known=Known;
            float deltaTime=Mathf.Max(0,realDeltaTime)*(move?1:ObservationTime.Rate);
            Progress=Mathf.Clamp01(Progress+deltaTime/HoldDuration(known));
            if(Progress<1)return;
            completedHold=true;
            if(!known){
                if(move)moveWordAt=Time.unscaledTimeAsDouble+MoveWaveTailSeconds;
                NoteMoveSource();
                entry.chamberLight.CollectObservation(Target.lesson,WordOnly);
            }
            else entry.chamberLight.ShowKnownVocabulary(Target.lesson.verb.Id);
        }
        void LateUpdate()
        {
            UpdateMoveFeedback();
            ring.gameObject.SetActive(Showing);
            if(Showing)
            {
                ring.material=entry.chamberLight.hoverEye.material;
                // Keep loading legible even when this action was learned already.
                ring.SetState(Progress,Progress>0?1:Known?entry.chamberLight.knownEyeAlpha:1);
            }
        }
        void OnDisable()
        {
            Target=null;Progress=0;completedHold=false;observationSpeed=1;moveWordAt=0;
            if(entry)UpdateMoveFeedback();
            if(ring)ring.gameObject.SetActive(false);
        }
    }
}
