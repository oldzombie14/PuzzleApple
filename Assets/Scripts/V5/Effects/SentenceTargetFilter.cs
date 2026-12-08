using System.Collections.Generic;
using UnityEngine;
using PuzzleApple.V5.Cognition;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5
{
    public enum SentenceSubject { None = -1, Lamps = 0, ChamberLamp, TutorialSphere, RailPlatform, WhiteDoor, PlaygroundDoor, DarkRoomSphere }

    // One sentence evaluation. A group can stand alone or accompany a specific object.
    public sealed class SentenceTargets
    {
        readonly Dictionary<SentenceSubject, GameObject> subjects = new Dictionary<SentenceSubject, GameObject>();
        public SentenceSpaceSet Spaces { get; }
        public SentenceTargets(Space localScope) => Spaces = SentenceSpaceCatalog.Default.FromLegacy(localScope);

        public void Include(SentenceSubject group) => subjects.TryAdd(group, null);
        public void Include(SentenceSubject subject, GameObject reference)
        {
            if (subject != SentenceSubject.None && reference && reference.activeInHierarchy) subjects[subject] = reference;
        }
        public bool TryGet(SentenceSubject subject, out GameObject reference) => subjects.TryGetValue(subject, out reference);
    }

    public static class SentenceTargetFilter
    {
        // The caller supplies the intersection of the visible space and the sentence's effective scope.
        public static SentenceTargets Collect(WorldEntry entry, CognitionState.Group group, Space localScope)
        {
            var result = new SentenceTargets(localScope);
            if (group?.Intent == null || localScope == 0) return result;
            bool lights = LightStateEffect.Handles(group);
            if (lights || DoorStateEffect.Handles(group))
            {
                bool on = group.Intent.Action == SentenceAction.On;
                var emission = SentenceCapabilityCatalog.Default.emission;
                foreach (var output in entry.Entities.QueryOutputs(localScope, group.Intent.StateProperty, lights ? emission : null))
                {
                    if (entry.sentenceRuntime.MotionFrozen && output.Definition != emission || !output.WouldChange(on)) continue;
                    if (lights) result.Include(SentenceSubject.Lamps);
                    output.Channel.DescribeTargets?.Invoke(group, result);
                }
            }
            else if (group.Intent.Action == SentenceAction.Move && !entry.sentenceRuntime.MotionFrozen)
            {
                foreach (var output in entry.sentenceRuntime.ChangingMotionTargets(group, localScope))
                {
                    if (MotionEffect.MovesLamps(group)) result.Include(SentenceSubject.Lamps);
                    output.Channel.DescribeTargets?.Invoke(group, result);
                }
            }
            else if (group.Intent.Is(SentenceAction.Illuminate, SentenceCapabilityCatalog.Default.light))
            {
                var catalog = SentenceCapabilityCatalog.Default;
                foreach (var output in entry.Entities.QueryOutputs(localScope, catalog.light, catalog.emission))
                    output.Channel.DescribeTargets?.Invoke(group, result);
            }
            else if (group.Intent.Action == SentenceAction.Freeze)
            {
                foreach (var output in entry.Entities.Query<SentenceMotionOutput>(localScope))
                    output.Channel.DescribeTargets?.Invoke(group, result);
            }
            return result;
        }

        internal static System.Action<CognitionState.Group, SentenceTargets> Object(SentenceSubject subject, Component owner, GameObject reference = null)
        {
            return (group, result) =>
            {
                if (owner && (!(owner is Behaviour behaviour) || behaviour.isActiveAndEnabled))
                    result.Include(subject, reference ? reference : owner.gameObject);
            };
        }
    }
}
