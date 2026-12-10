using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ThresholdDoor : MonoBehaviour, ISentenceOutputState<ThresholdDoor.MotionState>
    {
        public float groundHeight = .02f;
        [Tooltip("远处鱼门的收词距离特例；普通实体统一使用 OpeningFlow.interactionDistance。")]
        [Min(1)] public float collectionDistance = 65;
        public bool Revealed { get; private set; }
        public bool Landed => body && body.position.y <= groundHeight + .01f;
        Rigidbody body;
        LightMotion freeMotion;
        BoxCollider[] frameColliders;
        [System.Serializable]
        public struct MotionState
        {
            public LightMotion.State drift;
        }
        public MotionState CaptureState() => new MotionState {
            drift = freeMotion.CaptureMotion()
        };
        public bool TryRestoreState(MotionState state)
        {
            if (!freeMotion || !state.drift.Valid) return false;
            var offset = state.drift.pose.position - body.position;
            if (isActiveAndEnabled && offset.sqrMagnitude > .000001f &&
                ClearTravel(offset.normalized, offset.magnitude) + .0001f < offset.magnitude) return false;
            freeMotion.RestoreMotion(state.drift);
            return true;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            frameColliders = GetComponentsInChildren<BoxCollider>();
            body.isKinematic = true; body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            freeMotion = GetComponent<LightMotion>();
            if (!freeMotion) freeMotion = gameObject.AddComponent<LightMotion>();
        }
        public void InitializeAtExit()
        {
            body.position=transform.position;body.rotation=transform.rotation;
            Revealed=true;
        }
        public void SetMotion(bool freelyMoving)
        {
            bool starting=freelyMoving && freeMotion.Direction==Vector3.zero;
            freeMotion.SetMoving(freelyMoving);
            if(starting&&Landed)
            {
                var direction=freeMotion.Direction;direction.y=Mathf.Max(.25f,Mathf.Abs(direction.y));
                freeMotion.RestoreDirection(direction);
            }
        }

        float ClearTravel(Vector3 direction, float travel)
        {
            // The opening remains passable; solid frame pieces must not descend through a player or prop.
            foreach (var frame in frameColliders)
            {
                if (!frame || !frame.enabled || frame.isTrigger) continue;
                var scale = frame.transform.lossyScale;
                var halfSize = Vector3.Scale(frame.size * .5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                foreach (var hit in Physics.BoxCastAll(frame.transform.TransformPoint(frame.center), halfSize,
                    direction, frame.transform.rotation, travel + .01f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.rigidbody != body && !hit.collider.transform.IsChildOf(transform) && !hit.collider.GetComponentInParent<OpeningLight>())
                        travel = Mathf.Min(travel, Mathf.Max(0, hit.distance - .01f));
            }
            return travel;
        }
    }
}
