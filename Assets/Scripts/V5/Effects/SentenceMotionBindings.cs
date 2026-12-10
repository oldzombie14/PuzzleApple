using PuzzleApple.V5.Cognition;
using Space=PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    // Migration adapters for existing physical controllers. Scene-specific eligibility belongs
    // here, outside the dispatcher; migrate execution to the endpoint one controller at a time.
    public static class SentenceMotionBindings
    {
        static bool Drift(SentenceMotion m)=>m==SentenceMotion.Light;
        static bool Swing(SentenceMotion m)=>m==SentenceMotion.Door;
        static bool MoveLamps(SentenceMotion m)=>m==SentenceMotion.Light || m==SentenceMotion.LightToDoor ||
            m==SentenceMotion.LightToLight || m==SentenceMotion.LightToFloor;

        public static void BindChapterOne(WorldEntry e)
        {
            var r=e.Entities;var j=e.journey;var c=SentenceCapabilityCatalog.Default;
            e.chamberLight.MotionOutput=SentenceMotionOutput.Bind(r,e.chamberLight,()=>Space.Chamber,c.position,Drift,
                (m,g)=>e.room.Opened&&e.chamberLight.CanMove(m),stateType:typeof(DriftPose),emits:()=>e.chamberLight.Brightness>0);
            j.Stars.MotionOutput=SentenceMotionOutput.Bind(r,j.Stars,()=>Space.FirstPath,c.position,m=>Drift(m)||m==SentenceMotion.LightToDoor,
                (m,g)=>m==SentenceMotion.LightToDoor&&j.Stars.NeedsGather || m==SentenceMotion.Light&&j.Stars.EmissionLevel>0,
                (g,s)=>g.Intent.Moves(c.light,c.door)&&!j.Stars.On,stateType:typeof(CorridorStars.FlightState),emits:()=>j.Stars.EmissionLevel>0);
            foreach(var stars in new[]{j.LessonStars,j.ReturnStars,j.ApproachStars})
                stars.MotionOutput=SentenceMotionOutput.Bind(r,stars,()=>stars.Space,c.position,Drift,
                    (m,g)=>m==SentenceMotion.Light&&stars.EmissionLevel>0,stateType:typeof(CorridorStars.FlightState),emits:()=>stars.EmissionLevel>0);
            foreach (var room in new[]{j.Tutorial,j.DarkRoom})
            {
                var space = room == j.Tutorial ? Space.SphereRoom : Space.DarkRoom;
                room.MotionOutput=SentenceMotionOutput.Bind(r,room,()=>space,c.position,MoveLamps,
                    (m,g)=>room.CanMove(m),(g,s)=>!g.Intent.Moves(c.floor,c.light)&&!room.AnyLit,
                    stateType:typeof(MoveTutorialRoom.MotionState),emits:()=>room.AnyLit);
            }
            j.FarRoomMotionOutput=SentenceMotionOutput.Bind(r,j.Root,()=>Space.FarRoom,c.position,MoveLamps,
                (m,g)=>j.FarRoomMotion.CanMove(m),(g,s)=>!g.Intent.Moves(c.floor,c.light)&&j.Lamps.Count>0&&j.Brightness==0,
                canTakeLampControl:()=>j.LampsLit,stateSource:j,stateType:typeof(PassageJourney.LampMotionState),emits:()=>j.LampsLit);
            if(j.Ascent&&j.Ascent.Stars)j.Ascent.Stars.MotionOutput=SentenceMotionOutput.Bind(r,j.Ascent.Stars,()=>Space.Ascent,c.position,Drift,(m,g)=>j.Ascent.Stars.CanMove(m),stateType:typeof(AscentStars.MotionState),emits:()=>j.Ascent.Stars.Lit);
            if(j.Platform)j.Platform.MotionOutput=SentenceMotionOutput.Bind(r,j.Platform,()=>PassagePlatform.ControlSpaces,c.position,m=>m==SentenceMotion.Floor,(m,g)=>true,stateType:typeof(PassagePlatform.RailState));
            j.Platform?.MotionOutput?.BindIllumination(SentenceMotion.Floor,()=>e.sentenceRuntime.Emits(c.floor,PassagePlatform.ControlSpaces));
        }
        public static void BindChapter(ChapterRoom room)
        {
            var c=SentenceCapabilityCatalog.Default;
            room.MotionOutput=SentenceMotionOutput.Bind(room.Entry.Entities,room,()=>room.Space,c.position,room.SupportsNativeMotion,
                (m,g)=>room.NativeMotionWouldChange(m),(g,s)=>g.Intent.Moves(c.light,c.floor)&&room.lamp&&room.Brightness==0,
                stateType:typeof(ChapterRoom.MotionState),emits:()=>room.NativeMotionWouldChange(SentenceMotion.Light));
            // GardenField binds placed lights to both the garden and their painted reflections.
            if (room.Space == Space.Garden) return;
            var field=room.Field;
            var created=room.puzzle?room.puzzle.CreatedLightMotion():field.gameObject.AddComponent<Playground.LightSentenceEffects>();
            created.field=field;created.ground=room.floor;created.stateSource=field.stateSource;created.observer=room.Entry.player.view;
            created.MotionOutput=SentenceMotionOutput.Bind(room.Entry.Entities,created,()=>room.Space,c.position,
                m=>field.ActiveCount>0 && (Drift(m) || m==SentenceMotion.LightToFloor || m==SentenceMotion.LightToLight && field.ActiveCount>1),
                (m,g)=>created.CanMove(m),(g,s)=>field.stateSource.IsOff && g.Intent.TargetProperty!=null,
                output=>{if(created)created.Apply(output.HasMotion);},stateType:typeof(Playground.LightSentenceEffects.MotionState),emits:()=>field.AnyEmitting);
        }
        public static void BindPlayground(Playground.PlaygroundWorld world)
        {
            var registry=world.Entry.Entities;var c=SentenceCapabilityCatalog.Default;var position=c.position;
            world.lights.MotionOutput=SentenceMotionOutput.Bind(registry,world.lights,()=>Space.Playground,position,
                m=>world.field.ActiveCount>0 && MoveLamps(m) && (m!=SentenceMotion.LightToDoor || world.door.Revealed) && (m!=SentenceMotion.LightToLight || world.field.ActiveCount>1),
                (m,g)=>world.lights.CanMove(m),(g,s)=>{
                    if(!world.stateSource.IsOff||world.field.ActiveCount==0)return false;
                    if(g.Intent.Moves(c.light,c.door))return world.door.Revealed;
                    if(g.Intent.Moves(c.light,c.light))return world.field.ActiveCount>1;
                    return g.Intent.Moves(c.light,c.floor);
                },output=>{if(world.lights)world.lights.Apply(output.HasMotion);},stateType:typeof(Playground.LightSentenceEffects.MotionState),emits:()=>world.field.AnyEmitting);
            world.doors.MotionOutput=SentenceMotionOutput.Bind(registry,world.doors,()=>Space.Playground,position,m=>Swing(m)&&world.door.Revealed,
                (m,g)=>m==SentenceMotion.Door&&world.door.Revealed,
                apply:output=>{if(world.doors)world.doors.ApplyMotion(output.HasMotion);},stateSource:world.door,stateType:typeof(Playground.ThresholdDoor.MotionState));
            world.world.MotionOutput=SentenceMotionOutput.Bind(registry,world.world,()=>Space.Playground,position,
                m=>m==SentenceMotion.Floor || m==SentenceMotion.FloorToDoor && world.door.Revealed || m==SentenceMotion.FloorToLight && world.field.ActiveCount>0,
                (m,g)=>m==SentenceMotion.Floor ||
                    (m==SentenceMotion.FloorToLight || m==SentenceMotion.FloorToDoor)&&world.world.CanRise(m),
                (g,s)=>g.Intent.Moves(c.floor,c.light)&&world.stateSource.IsOff&&world.field.ActiveCount>0,
                output=>{if(world.world)world.world.Apply(output.HasMotion);},stateType:typeof(Playground.WorldSentenceEffects.MotionState));
            world.world.MotionOutput.BindIllumination(SentenceMotion.Floor,()=>world.FloorTarget.EmitsLight || world.Entry.sentenceRuntime.Emits(c.floor,Space.Playground));
            world.doors.MotionOutput.BindIllumination(SentenceMotion.Door,()=>world.door.Revealed && world.doors.appearance.EmitsAppliedOrSentenceLight);
        }
    }
}
