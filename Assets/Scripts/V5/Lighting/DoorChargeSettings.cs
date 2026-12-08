using UnityEngine;

namespace PuzzleApple.V5
{
    [CreateAssetMenu(menuName = "PuzzleApple/V5/Door Charge Settings")]
    public sealed class DoorChargeSettings : ScriptableObject
    {
        [Min(.001f)] public float chargeRate = .19f;
        [Min(.001f)] public float dischargeRate = .12f;
        [Min(1)] public float lightBoost = 1.5f;

        static DoorChargeSettings shared;
        public static DoorChargeSettings Shared => shared ? shared : shared = Resources.Load<DoorChargeSettings>("V5/DoorChargeSettings");

        public float Advance(float current, float target, float seconds, bool boosted)
        {
            float rate = target > current ? chargeRate * (boosted ? lightBoost : 1f) : dischargeRate;
            return Mathf.MoveTowards(current, target, rate * seconds);
        }
    }
}
