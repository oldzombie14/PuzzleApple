using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PuzzleApple.V5.Cognition;

namespace PuzzleApple.V5
{
    // Surface emission follows the committed sentence in each region. Bloom follows the viewer.
    public sealed class IlluminationEffects : MonoBehaviour
    {
        Volume volume;
        VolumeProfile profile;
        ColorAdjustments exposure;
        Volume bloomVolume;
        VolumeProfile bloomProfile;
        Bloom surfaceBloom;
        Vignette vignette;
        SentenceRuntime source;
        Vector4 levels, targets;
        public float WorldExposure=>exposure.postExposure.value;
        public float FloorIllumination=>Mathf.SmoothStep(0,1,levels.z);
        public float LampMultiplier => 1 + Mathf.SmoothStep(0,1,levels.w);
        readonly Vector4[] localLevels=new Vector4[Index(PassageJourney.LightSpace.LessonPath)+1];
        static readonly int glowBySpace = Shader.PropertyToID("_P5SentenceGlowBySpace");
        internal static int Index(PassageJourney.LightSpace space){
            int index=0;
            for(int mask=(int)space;mask>1;mask>>=1)index++;
            return index;
        }
        public float LampBoost(PassageJourney.LightSpace space)=>1+Mathf.SmoothStep(0,1,localLevels[Index(space)].w);
        internal float MirrorGlow(PassageJourney.LightSpace space)
        {
            var level = localLevels[Index(space)];
            return 1.65f * Mathf.SmoothStep(0, 1, level.x) * (1 + .25f * Mathf.SmoothStep(0, 1, level.w));
        }
        internal const float FadeSeconds=1.4f;
        const float DoorGlowStrength=.9f;
        const float FloorGlowStrength=1.65f;

        internal float FloorLightLevel(PassageJourney.LightSpace space) =>
            Mathf.SmoothStep(0, 1, localLevels[Index(space)].z);

        internal float FloorGlow(PassageJourney.LightSpace spaces)
        {
            float glow=0;
            for(int i=0;i<localLevels.Length;i++){
                if(((int)spaces & (1<<i))==0)continue;
                var level=localLevels[i];
                glow=Mathf.Max(glow,Mathf.SmoothStep(0,1,level.z)*(1+.25f*Mathf.SmoothStep(0,1,level.w)));
            }
            return glow;
        }

        void Awake()
        {
            var obj=new GameObject("Sentence lighting");
            obj.transform.SetParent(transform,false);
            volume=obj.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=100;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile=profile;
            // Shared V5 highlight response, including when no illumination sentence is active.
            // Keep HDR lamp emission, but bound the energy spread into neighbouring geometry.
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            profile.Add<Bloom>().clamp.Override(4);
            exposure=profile.Add<ColorAdjustments>();
            exposure.postExposure.Override(0);
            vignette=profile.Add<Vignette>();
            vignette.intensity.Override(0);

            var doorObject=new GameObject("Sentence surface bloom");
            doorObject.transform.SetParent(obj.transform,false);
            bloomVolume=doorObject.AddComponent<Volume>();
            bloomVolume.isGlobal=true;
            bloomVolume.priority=101;
            bloomProfile=ScriptableObject.CreateInstance<VolumeProfile>();
            bloomVolume.sharedProfile=bloomProfile;
            surfaceBloom=bloomProfile.Add<Bloom>();
            surfaceBloom.threshold.Override(1.2f);
            surfaceBloom.intensity.Override(.5f);
            surfaceBloom.scatter.Override(.6f);
            bloomVolume.weight=0;
            Shader.SetGlobalFloat("_P5FloorGlowStrength",FloorGlowStrength);
        }

        public static bool Handles(CognitionState.Group g)=>g?.Intent?.Action==SentenceAction.Illuminate;

        public void Bind(SentenceRuntime runtime){source=runtime;}

        PassageJourney.LightSpace emittingDoors,emittingFloors;
        readonly List<IlluminatedChargeDoor> connectedChargeDoors=new List<IlluminatedChargeDoor>();

        public bool Emits(SentenceProperty property,PassageJourney.LightSpace scope)
        {
            var c=SentenceCapabilityCatalog.Default;
            return (scope & (property==c.door?emittingDoors:property==c.floor?emittingFloors:0))!=0;
        }

        public bool WouldChange(CognitionState.Group g,PassageJourney.LightSpace scope)
        {
            var c=SentenceCapabilityCatalog.Default;
            if(g.Intent.SubjectProperty==c.door || g.Intent.SubjectProperty==c.mirror)
                return source.entry.Entities.QueryEntities(scope,g.Intent.SubjectProperty).Any();
            if(g.Intent.SubjectProperty!=c.light)return scope!=0;
            return Emits(c.floor,scope)||source.entry.Entities.QueryEntities(scope,c.light).Any();
        }

        public void Apply(SentenceRuntime runtime)
        {
            source=runtime;
            var c=SentenceCapabilityCatalog.Default;
            targets=new Vector4(runtime.HasIntent(SentenceAction.Illuminate,c.world)?1:0,
                runtime.HasIntent(SentenceAction.Illuminate,c.door)?1:0,
                runtime.HasIntent(SentenceAction.Illuminate,c.floor)?1:0,
                runtime.HasIntent(SentenceAction.Illuminate,c.light)?1:0);
            RenderLevels();
        }

        internal void UpdateChargeDoors()
        {
            foreach(var door in connectedChargeDoors)
                if(door)door.InSentenceRegion=false;
            connectedChargeDoors.Clear();
            var journey=source.entry.journey;
            if(journey && journey.EndingDoor){
                bool acquired=journey.EndingDoor.LessonAcquired;
                var property=SentenceCapabilityCatalog.Default.door;
                foreach(var entity in source.entry.Entities.QueryEntities(journey.SentenceRegion(),property)){
                    if(!(entity.Endpoint is IlluminatedChargeDoor door))continue;
                    door.InSentenceRegion=true;
                    door.ReceiveDoorLight(source.HasIntent(SentenceAction.Illuminate,property,entity.ControlSpaces),acquired);
                    connectedChargeDoors.Add(door);
                }
            }
        }

        void Update()
        {
            if(!source)return;
            var j=source.entry.journey;
            if(j && j.Root && j.Tutorial){
                Shader.SetGlobalMatrix("_P5JourneyInverse",j.Root.worldToLocalMatrix);
                Shader.SetGlobalVector("_P5SpaceEnds",new Vector4(0,j.TutorialStart,j.Tutorial.ExitZ,j.RoomStart));
                Shader.SetGlobalVector("_P5GarageEnds",new Vector4(j.GarageStart,j.GarageExit,j.pathLength,j.DarkRoom.ExitZ));
                Shader.SetGlobalFloat("_P5AscentStart",j.RoomStart+j.roomSize.z);
            }
            var passage=source.entry.playground;
            Shader.SetGlobalFloat("_P5ChapterMode",passage && passage.InLesson?3:passage && passage.InChapter?2:passage && passage.IsOutside?1:0);
            if(passage && passage.InChapter){
                var room=passage.Vitruvian.roomFill;
                Shader.SetGlobalVector("_P5VitruvianCentre",room.transform.TransformPoint(room.interior.center));
                Shader.SetGlobalVector("_P5VitruvianExtents",Vector3.Scale(room.interior.extents,room.transform.lossyScale));
                var gate=passage.Chapter.gardenThreshold;
                Shader.SetGlobalVector("_P5GardenPlane",new Vector4(gate.forward.x,gate.forward.y,gate.forward.z,-Vector3.Dot(gate.forward,gate.position)));
            }
            PassageJourney.LightSpace doors=0,floors=0;
            // A solved dock still supplies the lift when the player approaches it again from outside.
            bool holdDockLight=j && j.Platform && j.Platform.ParkedAtExit &&
                (source.CurrentScope & PassageJourney.LightSpace.RailRoom)==0;
            for(int i=0;i<localLevels.Length;i++){
                var space=(PassageJourney.LightSpace)(1<<i);
                var v=localLevels[i];
                float stepSize=ObservationTime.DeltaTime/FadeSeconds;
                var c=SentenceCapabilityCatalog.Default;
                bool litMirror=source.HasIntent(SentenceAction.Illuminate,c.mirror,space)
                    && source.entry.Entities.QueryEntities(space,c.mirror).Any();
                v.x=Mathf.MoveTowards(v.x,litMirror?1:0,stepSize);
                v.y=Mathf.MoveTowards(v.y,source.HasIntent(SentenceAction.Illuminate,c.door,space)?1:0,stepSize);
                if(!holdDockLight || space!=PassageJourney.LightSpace.RailRoom)
                    v.z=Mathf.MoveTowards(v.z,source.HasIntent(SentenceAction.Illuminate,c.floor,space)?1:0,stepSize);
                v.w=Mathf.MoveTowards(v.w,source.HasIntent(SentenceAction.Illuminate,c.light,space)?1:0,stepSize);
                localLevels[i]=v;
                if(v.y>0)doors|=space;
                if(v.z>0)floors|=space;
            }
            emittingDoors=doors;emittingFloors=floors;
            if(passage && passage.IsOutside && passage.World.FloorTarget && passage.World.FloorTarget.EmitsLight)
                emittingFloors|=PassageJourney.LightSpace.Playground;
            Shader.SetGlobalVectorArray(glowBySpace,localLevels);
            var local=j ? localLevels[Index(j.PlayerSpace)] : Vector4.zero;
            float floorBloom=Mathf.SmoothStep(0,1,local.z);
            surfaceBloom.threshold.value=Mathf.Lerp(1.2f,.92f,floorBloom);
            surfaceBloom.intensity.value=Mathf.Lerp(.5f,.72f,floorBloom);
            bloomVolume.weight=passage && passage.IsOutside ? 0 : Mathf.SmoothStep(0,1,Mathf.Max(local.x,Mathf.Max(local.y,local.z)));
            if(levels.Equals(targets))return;
            float step=ObservationTime.DeltaTime/FadeSeconds;
            levels.x=Mathf.MoveTowards(levels.x,targets.x,step);
            levels.y=Mathf.MoveTowards(levels.y,targets.y,step);
            levels.w=Mathf.MoveTowards(levels.w,targets.w,step);
            levels.z=Mathf.MoveTowards(levels.z,targets.z,step);
            RenderLevels();
        }

        void RenderLevels()
        {
            var passage=source.entry.playground;
            bool outside=passage&&passage.IsOutside;
            vignette.active=!outside;
            exposure.active=levels.x>0;
            exposure.postExposure.value=1.6f*Mathf.SmoothStep(0,1,levels.x);
            float door=Mathf.SmoothStep(0,1,levels.y);
            float floor=FloorIllumination;
            float surfaceBoost=1+.25f*(LampMultiplier-1);
            float doorGlow=door*DoorGlowStrength*surfaceBoost;
            Shader.SetGlobalFloat("_P5DoorGlow",doorGlow*2.5f);
            if(outside)
            {
                passage.World.doors.appearance.SetIlluminated(doorGlow);
                passage.World.SetFloorIlluminated(floor,surfaceBoost);
                passage.World.stateSource.SetLampMultiplier(LampMultiplier);
            }
        }
        void OnDestroy()
        {
            System.Array.Clear(localLevels,0,localLevels.Length);
            Shader.SetGlobalVectorArray(glowBySpace,localLevels);
            Shader.SetGlobalFloat("_P5DoorGlow",0);
            Shader.SetGlobalFloat("_P5FloorGlowStrength",0);
            if(bloomProfile){foreach(var component in bloomProfile.components)Destroy(component);Destroy(bloomProfile);}
            if(profile)
            {
                foreach(var component in profile.components)Destroy(component);
                Destroy(profile);
            }
        }
    }
}
