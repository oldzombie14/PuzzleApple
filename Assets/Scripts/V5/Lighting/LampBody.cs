using UnityEngine;

namespace PuzzleApple.V5
{
    // Shared by visible physical lamps. Rooms supply their placement, material and power.
    public sealed class LampBody : MonoBehaviour
    {
        public Renderer surface;
        public Light glow;
        [Tooltip("Optional identity used when a room filter reports this individual lamp.")]
        public SentenceSubject subject = SentenceSubject.None;
        [Min(0)] public float driftSpeed = 1.2f;
        public Vector2 diameterRange = new Vector2(.12f, .35f);
        [Tooltip("Zero chooses a random direction for each lamp.")] public Vector3 initialDirection;

        public float SampleDiameter() => Random.Range(Mathf.Max(.05f, diameterRange.x), Mathf.Max(.05f, Mathf.Max(diameterRange.x, diameterRange.y)));
        public Vector3 StartDirection() => initialDirection == Vector3.zero ? Random.onUnitSphere : initialDirection.normalized;

        public static bool Bounce(ref Vector3 direction, Vector3 normal)
        {
            if (Vector3.Dot(direction, normal) >= -.001f) return false;
            direction = Vector3.Reflect(direction, normal).normalized;
            return true;
        }

        public void Place(string label, Vector3 localPosition, float diameter, Material material)
        {
            name = label;
            transform.localPosition = localPosition;
            transform.localScale = Vector3.one * diameter;
            surface.sharedMaterial = material;
        }
    }
}
