using System;
using UnityEngine;
using PuzzleApple.V5.Cognition;

namespace PuzzleApple.V5
{
    [CreateAssetMenu(menuName="PuzzleApple/V5/Sentence presentation",fileName="SentencePresentation")]
    public sealed class SentencePresentationSettings : ScriptableObject
    {
        public enum Anchor { Object, WorldPoint, None, BoundsCenter }

        [Serializable]
        public sealed class Match
        {
            public SentenceSubject subject;
            [Tooltip("Empty matches any local space.")] public SentenceSpace[] spaces;
            [Tooltip("Empty matches any sentence returning this subject.")] public CognitionRule[] sentences;
            public SentenceShot profile;
            public Anchor anchor;
            [Tooltip("Local offset for an object, or coordinates for a world point.")] public Vector3 offset;
            public bool Matches(CognitionRule rule, SentenceSpaceSet local) =>
                (spaces == null || spaces.Length == 0 || Array.Exists(spaces, local.Contains)) &&
                (sentences == null || sentences.Length == 0 || Array.IndexOf(sentences, rule) >= 0);
        }

        public SentencePresentation.Timing timing=new SentencePresentation.Timing();
        public SentenceShot defaultView, worldLevelView;
        [Tooltip("First matching entry wins. Put specific subjects before general groups.")]
        public Match[] shots = Array.Empty<Match>();
    }
}
