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
            public bool launched;
            public Vector3 velocity;
            public bool Valid => pose.Valid && DriftPose.Finite(velocity);
        }

        // A recovered lamp and a subsequent drop of the same word are distinct world objects.
        public string SpawnId { get; } = System.Guid.NewGuid().ToString("N");
        public State CaptureMotion() => new State {
            pose = new DriftPose {position = body.position, direction = direction},
            launched = Launched, velocity = Launched ? body.linearVelocity : Vector3.zero
        };

        internal void RestoreMotion(State state, Collider ground)
        {
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            DriftPose.Place(body, state.pose.position);
            if (!Moving || state.pose.direction != Vector3.zero) direction = state.pose.direction;
            Launched = state.launched;
            landingSurface = Launched ? ground : null;
            body.useGravity = Launched;
            body.isKinematic = !Launched && !Moving;
            if (!body.isKinematic) body.linearVelocity = Launched ? state.velocity : direction * Speed;
        }

        [Min(0)] public float speed = 1.2f; // Standalone moving objects, such as the playground door.
        float Speed => lamp ? lamp.driftSpeed : speed;
        Collider landingSurface;
        public bool Launched {get;private set;}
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
            if(Launched)return;
            if (value) {
                if (direction == Vector3.zero) direction = StartDirection();
                body.isKinematic = false;
            }
            else { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; }
        }
        public void Launch(Vector3 velocity,Collider ground)
        {
            landingSurface=ground;Launched=true;body.isKinematic=false;body.useGravity=true;body.linearVelocity=velocity;
        }
        void FixedUpdate() { if (Moving&&!Launched) body.linearVelocity = direction * Speed; }
        void OnCollisionEnter(Collision collision) => Reflect(collision);
        void OnCollisionStay(Collision collision) => Reflect(collision);
        void Reflect(Collision collision)
        {
            if(Launched)
            {
                if(collision.collider!=landingSurface)return;
                for(int i=0;i<collision.contactCount;i++)
                {
                    if(collision.GetContact(i).normal.y<.65f)continue;
                    Launched=false;body.useGravity=false;body.linearVelocity=Vector3.zero;
                    body.isKinematic=!Moving;
                    if(Moving)direction=StartDirection();
                    break;
                }
                return;
            }
            if (!Moving) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var normal = collision.GetContact(i).normal;
                LampBody.Bounce(ref direction, normal);
            }
        }
    }
}
