using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LightMotion : MonoBehaviour
    {
        [System.Serializable]
        public struct State
        {
            public DriftPose pose;
            public bool Valid => pose.Valid;
        }

        // A recovered lamp and a subsequent drop of the same word are distinct world objects.
        public string SpawnId { get; } = System.Guid.NewGuid().ToString("N");
        public State CaptureMotion() => new State {
            pose = new DriftPose {position = body.position, direction = direction}
        };

        internal void RestoreMotion(State state)
        {
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            DriftPose.Place(body, state.pose.position);
            if (!Moving || state.pose.direction != Vector3.zero) direction = state.pose.direction;
            body.isKinematic = !Moving;
            if (Moving) body.linearVelocity = direction * Speed;
        }

        [Min(0)] public float speed = 1.2f; // Standalone moving objects, such as the playground door.
        float Speed => lamp ? lamp.driftSpeed : speed;
        public bool Moving { get; private set; }
        Rigidbody body;
        LampBody lamp;
        Vector3 StartDirection() => lamp ? lamp.StartDirection() : Random.onUnitSphere;
        Vector3 direction;
        public Vector3 Direction => direction;
        public void RestoreDirection(Vector3 value) { direction = value.normalized; }
        void Awake()
        {
            body = GetComponent<Rigidbody>();
            lamp = GetComponent<LampBody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = true;
        }
        public void SetMoving(bool value)
        {
            if (Moving == value) return;
            Moving = value;
            if (value) {
                if (direction == Vector3.zero) direction = StartDirection();
                body.isKinematic = false;
            }
            else { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; }
        }
        void FixedUpdate() { if (Moving) body.linearVelocity = direction * Speed; }
        void OnCollisionEnter(Collision collision) => Reflect(collision);
        void OnCollisionStay(Collision collision) => Reflect(collision);
        void Reflect(Collision collision)
        {
            if (!Moving) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var normal = collision.GetContact(i).normal;
                LampBody.Bounce(ref direction, normal);
            }
        }
    }
}
