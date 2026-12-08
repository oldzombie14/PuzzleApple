using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    [DisallowMultipleComponent]
    public sealed class DoorPowerSource : MonoBehaviour
    {
        [Serializable]
        public struct Connection
        {
            public DoorChargeMeter door;
            [Min(0)] public float points;
        }

        [SerializeField] Connection[] connections = Array.Empty<Connection>();
        [SerializeField, Range(0, 1)] float brightness;
        readonly HashSet<DoorChargeMeter> registered = new HashSet<DoorChargeMeter>();
        Func<float> readBrightness;
        Func<DoorChargeMeter, float> influence;
        bool connectionsChanged;
        internal float OutputScale { get; set; } = 1f;

        public float Brightness => Mathf.Clamp01(readBrightness != null ? readBrightness() : brightness);
        public void SetBrightness(float value)
        {
            readBrightness = null;
            brightness = Mathf.Clamp01(value);
        }

        // Authored sources keep their links on the object. Generated lesson lamps use the same component.
        internal void Track(Func<float> level, Func<DoorChargeMeter, float> range = null)
        {
            readBrightness = level;
            influence = range;
            if (isActiveAndEnabled) RegisterDoors();
        }

        internal static DoorPowerSource Create(Component owner, DoorChargeMeter door, float points,
            Func<float> level, Func<DoorChargeMeter, float> range = null)
        {
            var source = owner.gameObject.AddComponent<DoorPowerSource>();
            source.connections = new[] { new Connection { door = door, points = points } };
            source.Track(level, range);
            return source;
        }

        public float CapacityFor(DoorChargeMeter door)
        {
            foreach (var link in connections)
                if (link.door == door)
                    return link.points * OutputScale;
            return 0;
        }

        public float PointsFor(DoorChargeMeter door)
        {
            if (!door || !isActiveAndEnabled) return 0;
            float capacity = CapacityFor(door);
            if (capacity <= 0) return 0;
            float coverage = influence == null ? 1f : Mathf.Clamp01(influence(door));
            return capacity * Brightness * coverage;
        }

        void OnEnable() => RegisterDoors();
        void OnDisable() => UnregisterDoors();

        void UnregisterDoors()
        {
            foreach (var door in registered)
                if (door) door.Unregister(this);
            registered.Clear();
        }

        void RegisterDoors()
        {
            connectionsChanged = false;
            foreach (var link in connections)
                if (link.door && registered.Add(link.door)) link.door.Register(this);
        }

        void OnValidate() => connectionsChanged = true;
        void Update()
        {
            if (!connectionsChanged) return;
            UnregisterDoors();
            RegisterDoors();
        }
    }
}
