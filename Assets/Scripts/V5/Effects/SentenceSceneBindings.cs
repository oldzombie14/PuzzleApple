using System;
using UnityEngine;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    // Compatibility boundary between authored capabilities and the existing scene controllers.
    // Shared fades keep one control address while their physical subjects register separately.
    public static class SentenceSceneBindings
    {
        public static void BindChapterOne(WorldEntry entry)
        {
            var registry = entry.Entities;
            var j = entry.journey;
            entry.chamberLight.LightOutput=BindLight(registry, entry.chamberLight, entry.chamberLight, () => Space.Chamber, () => entry.chamberLight.Brightness, stateType:typeof(EmissionState));
            RoomLightBalance.TrackLightsAt(entry.chamberLight.transform.position,entry.chamberLight.LightOutput);
            j.Stars.LightOutput=BindLight(registry, j.Stars, j.Stars, () => Space.FirstPath, () => j.Stars.Brightness, () => j.Stars.EmissionLevel > 0, stateType:typeof(CorridorStars.LightState));
            foreach (var room in new[]{j.Tutorial,j.DarkRoom})
            {
                var space = room == j.Tutorial ? Space.SphereRoom : Space.DarkRoom;
                room.LightOutput=BindLight(registry,room,room,()=>space,()=>room.SphereBrightness,stateType:typeof(MoveTutorialRoom.LightState));
                room.Fill.SwitchedLights=room.LightOutput;
                room.RegisterSentenceSubjects(registry,room.LightOutput);
            }
            foreach(var stars in new[]{j.LessonStars,j.ReturnStars,j.ApproachStars})
                stars.LightOutput=BindLight(registry,stars,stars,()=>stars.Space,()=>stars.Brightness,()=>stars.EmissionLevel>0,stateType:typeof(CorridorStars.LightState));
            j.RailEntranceLamp.LightOutput=BindLight(registry,j.RailEntranceLamp,j.RailEntranceLamp,()=>Space.RailRoom,()=>j.RailEntranceLamp.Brightness,stateType:typeof(EmissionState));
            RoomLightBalance.TrackLightsAt(j.RailRoom.SafeLanding,j.RailEntranceLamp.LightOutput);
            j.FarLightOutput=BindLight(registry, j.Root, j.FarRoom, () => Space.FarRoom, () => j.Brightness, stateType:typeof(EmissionState));
            j.FarRoomFill.SwitchedLights=j.FarLightOutput;
            foreach (var lamp in j.Lamps) BindLightSubject(registry, lamp, () => Space.FarRoom, () => j.Brightness,j.FarLightOutput);
            if (j.Ascent && j.Ascent.Stars)
                j.Ascent.Stars.LightOutput=BindLight(registry, j.Ascent.Stars, j.Ascent.Stars, () => Space.Ascent, () => j.Ascent.Stars.Brightness, () => j.Ascent.Stars.Lit, stateType:typeof(EmissionState));
            var catalog = SentenceCapabilityCatalog.Default;
            j.DarkEntrance.Register();
            j.TutorialDoor.Register();
            foreach(var lift in new[]{j.GarageDoor,j.GarageExitDoor,j.EntranceDoor})
                SentenceEntity.Bind(registry,lift,lift,()=>lift.ControlSpaces).WithProperty(catalog.door)
                    .WithProperty(catalog.light,()=>lift.DoorGlow>0);
            SentenceEntity.Bind(registry,j.EndingDoor,j.EndingDoor,()=>j.EndingDoor.ControlSpaces)
                .WithProperty(catalog.door).WithProperty(catalog.light,()=>j.EndingDoor.DoorGlow>0);
            SentenceMotionBindings.BindChapterOne(entry);
            entry.chamberLight.LightOutput.Channel.DescribeTargets = entry.chamberLight.MotionOutput.Channel.DescribeTargets =
                SentenceTargetFilter.Object(entry.chamberLight.GetComponent<LampBody>().subject, entry.chamberLight, entry.chamberLight.surface.gameObject);
            j.Tutorial.LightOutput.Channel.DescribeTargets = j.Tutorial.MotionOutput.Channel.DescribeTargets = j.Tutorial.DescribeTargets;
            j.DarkRoom.LightOutput.Channel.DescribeTargets = j.DarkRoom.MotionOutput.Channel.DescribeTargets = j.DarkRoom.DescribeTargets;
            if (j.Platform) j.Platform.MotionOutput.Channel.DescribeTargets =
                SentenceTargetFilter.Object(SentenceSubject.RailPlatform, j.Platform);
        }

        public static void BindChapter(ChapterRoom room)
        {
            var registry = room.Entry.Entities;
            if(room.mirrors)BindMirrors(room.Entry,room.mirrors,room.mirrors,()=>room.Space);
            room.LightOutput=BindLight(registry, room, room, () => room.Space, () => room.Brightness, stateType:typeof(ChapterRoom.LightState));
            if(room.roomFill)room.roomFill.SwitchedLights=room.LightOutput;
            if(room.boxFill)room.boxFill.SwitchedLights=room.LightOutput;
            room.RegisterSentenceSubjects(registry,room.LightOutput);
            SentenceMotionBindings.BindChapter(room);
            if (room.puzzle)
            {
                var puzzle = room.puzzle;
                var puzzleOutput = BindLight(registry, puzzle, puzzle, () => room.Space, () => Mathf.Max(puzzle.source.Brightness, puzzle.ball.Brightness), stateType:typeof(VitruvianPuzzle.LightState));
                puzzle.ball.LightOutput=puzzle.source.LightOutput=puzzleOutput;
                BindLightSubject(registry, puzzle.source, () => room.Space, () => puzzle.source.Brightness, puzzleOutput);
                BindLightSubject(registry, puzzle.ball, () => room.Space, () => puzzle.ball.Brightness, puzzleOutput);
                puzzle.field.BindSentenceOutput(room.Entry, () => room.Space, puzzleOutput);
            }
            else if (room.Space != Space.Garden) room.Field.BindSentenceOutput(room.Entry,()=>room.Space,room.LightOutput);
        }

        internal static void BindMirrors(WorldEntry entry, Component owner, IMirrorSentenceTarget mirrors, Func<Space> space)
        {
            var properties = SentenceCapabilityCatalog.Default;
            SentenceEntity.Bind(entry.Entities,owner,mirrors,space).WithProperty(properties.mirror)
                .WithProperty(properties.light,()=>entry.sentenceRuntime.MirrorGlow(space())>0);
        }

        public static void BindPlayground(Playground.PlaygroundWorld world)
        {
            var registry = world.Entry.Entities;
            world.stateSource.LightOutput=BindLight(registry, world.stateSource, world, () => Space.Playground, () => world.stateSource.Brightness, stateType:typeof(Playground.PlaygroundWorld.LightState));
            world.field.BindSentenceOutput(world.Entry, () => Space.Playground,world.stateSource.LightOutput);
            world.doors.appearance.DoorOutput=BindDoor(registry, world.door, world, () => Space.Playground, SentenceCapabilityCatalog.Default.emission, () => world.doors.appearance.Brightness,
                on => world.door.Revealed && world.doors.appearance.Brightness != (on ? 1 : 0), world.doors.appearance, typeof(EmissionState));
            SentenceMotionBindings.BindPlayground(world);
            world.doors.appearance.DoorOutput.Channel.DescribeTargets = world.doors.MotionOutput.Channel.DescribeTargets =
                SentenceTargetFilter.Object(SentenceSubject.PlaygroundDoor, world.door);
        }

        public static SentenceStateOutput BindLight(SentenceEntityRegistry registry, Component lifetime,
            ISwitchableLight source, Func<Space> spaces, Func<float> level, Func<bool> lit = null, Type stateType = null)
        {
            var catalog = SentenceCapabilityCatalog.Default;
            var entity = SentenceEntity.Bind(registry, lifetime, source, spaces);
            var output = entity.Output(catalog.emission) ?? new SentenceStateOutput(lifetime, source, catalog.emission,
                level, source.WouldChange, source.Settling, source.SetOn, source.Hold, source.Hold, stateType:stateType);
            output.ControlSpaces=spaces;
            entity.WithProperty(catalog.potentialLight).WithProperty(catalog.light, lit ?? (() => level() > 0)).WithOutput(output);
            return output;
        }
        public static SentenceEntity BindLightSubject(SentenceEntityRegistry registry, Component subject,
            Func<Space> spaces, Func<float> level, SentenceStateOutput output)
        {
            var catalog = SentenceCapabilityCatalog.Default;
            return SentenceEntity.Bind(registry, subject, subject, spaces).WithProperty(catalog.potentialLight)
                .WithProperty(catalog.light, () => level() > 0).WithOutput(output);
        }
        internal static SentenceStateOutput BindDoor(SentenceEntityRegistry registry, Component lifetime, ISwitchableDoor source,
            Func<Space> spaces, SentenceOutputDefinition definition, Func<float> level, Func<bool, bool> settling = null, object stateSource = null,
            Type stateType = null, Func<bool> commandAccepted = null)
        {
            var entity = SentenceEntity.Bind(registry, lifetime, source, spaces);
            var output = entity.Output(definition) ?? new SentenceStateOutput(lifetime, source, definition,
                level, source.WouldChange, settling ?? source.WouldChange, source.SetOpen, source.Hold, source.Release, stateSource, stateType, commandAccepted);
            output.ControlSpaces=spaces;
            entity.WithProperty(SentenceCapabilityCatalog.Default.door).WithOutput(output);
            return output;
        }
    }
}
