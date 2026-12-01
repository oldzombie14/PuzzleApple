using UnityEngine;

namespace PuzzleApple.V5
{
    public interface ITravelDirection
    {
        Vector3 TravelDirection { get; }
    }

    [CreateAssetMenu(menuName = "PuzzleApple/V5/Sentence shot")]
    public sealed class SentenceShot : ScriptableObject
    {
        public enum Axis { Keep, AimAtReference, TravelDirection, Fixed }
        public Axis yaw, pitch;
        [Range(-180, 180)] public float fixedYaw;
        [Range(-90, 90)] public float fixedPitch;

        public Vector3 Angles(Transform view, Vector3? point, GameObject reference)
        {
            Vector3 start = view.eulerAngles;
            Vector3 aim = point.HasValue ? point.Value - view.position : Vector3.zero;
            Vector3 travel = Vector3.zero;
            if ((yaw == Axis.TravelDirection || pitch == Axis.TravelDirection) &&
                reference && reference.TryGetComponent<ITravelDirection>(out var moving))
                travel = moving.TravelDirection;

            return new Vector3(Angle(pitch, start.x, fixedPitch, aim, travel, true),
                Angle(yaw, start.y, fixedYaw, aim, travel, false), start.z);
        }

        static float Angle(Axis mode, float current, float fixedAngle, Vector3 aim, Vector3 travel, bool vertical)
        {
            if (mode == Axis.Keep) return current;
            if (mode == Axis.Fixed) return fixedAngle;
            Vector3 direction = mode == Axis.TravelDirection ? travel : aim;
            float horizontal = new Vector2(direction.x, direction.z).magnitude;
            if (vertical && direction.sqrMagnitude > .000001f)
                return -Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg;
            return !vertical && horizontal > .00001f ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg : current;
        }
    }
}
