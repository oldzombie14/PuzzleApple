using UnityEngine;
using PuzzleApple.V5.Cognition;

namespace PuzzleApple.V5
{
    public readonly struct SentenceCameraShot
    {
        public readonly SentenceShot profile;
        public readonly GameObject reference;
        public readonly Vector3? point;

        public SentenceCameraShot(SentenceShot profile, GameObject reference = null, Vector3? point = null)
        {
            this.profile = profile;
            this.reference = reference;
            this.point = point;
        }

        public Vector3 Angles(Transform view) => profile ? profile.Angles(view, point, reference) : view.eulerAngles;
    }

    public static class SentenceCameraDirector
    {
        public static SentenceCameraShot Resolve(SentencePresentationSettings settings, CognitionRule rule,
            SentenceTargets targets)
        {
            if (!settings) return default;
            foreach (var match in settings.shots)
            {
                if (match == null || !match.profile || !match.Matches(rule, targets.Spaces) ||
                    !targets.TryGet(match.subject, out var reference)) continue;
                Vector3? point = null;
                switch (match.anchor)
                {
                    case SentencePresentationSettings.Anchor.Object:
                        if (!reference || !reference.activeInHierarchy) continue;
                        point = reference.transform.TransformPoint(match.offset);
                        break;
                    case SentencePresentationSettings.Anchor.BoundsCenter:
                        if (!reference || !reference.activeInHierarchy) continue;
                        var centre = reference.TryGetComponent<Renderer>(out var surface) ? surface.bounds.center : reference.transform.position;
                        point = centre + reference.transform.TransformVector(match.offset);
                        break;
                    case SentencePresentationSettings.Anchor.WorldPoint:
                        point = match.offset;
                        break;
                }
                return new SentenceCameraShot(match.profile, reference, point);
            }
            return new SentenceCameraShot(settings.defaultView);
        }
    }
}
