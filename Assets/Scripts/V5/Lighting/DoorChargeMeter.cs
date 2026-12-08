using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    [DisallowMultipleComponent]
    public sealed class DoorChargeMeter : MonoBehaviour
    {
        [Min(.001f)] public float fullPoints = 1;
        [Min(0)] public float basePoints;
        public float Charge { get; private set; }
        public float Supply { get; private set; }
        public bool Full => Charge >= 1f;
        readonly HashSet<DoorPowerSource> sources = new HashSet<DoorPowerSource>();

        internal void Register(DoorPowerSource source) => sources.Add(source);
        internal void Unregister(DoorPowerSource source) => sources.Remove(source);

        float ReadTarget()
        {
            Supply = basePoints;
            foreach (var source in sources)
                Supply += source.PointsFor(this);
            float fraction = Supply / Mathf.Max(.001f, fullPoints);
            return Mathf.Approximately(fraction, 1f) ? 1f : Mathf.Clamp01(fraction);
        }

        internal void StartSettled() => Charge = ReadTarget();

        internal void Advance(float seconds, bool boosted)
        {
            Charge = DoorChargeSettings.Shared.Advance(Charge, ReadTarget(), seconds, boosted);
        }
    }
}
