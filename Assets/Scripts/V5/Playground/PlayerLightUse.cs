using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PuzzleApple.V5.Playground
{
    // A placed lamp and light applied to an existing object draw from the same four dots.
    public abstract class PlayerLightUse : MonoBehaviour
    {
        public const int Limit = 4;
        static readonly HashSet<PlayerLightUse> active = new HashSet<PlayerLightUse>();
        public static int Remaining => Limit - active.Count;
        public static event Action CountChanged;
        public WorldDropRegion Region { get; private set; }

        protected bool Reserve(WorldDropRegion region)
        {
            if (!region || Remaining <= 0 || !active.Add(this)) return false;
            Region = region;
            CountChanged?.Invoke();
            return true;
        }

        void Release()
        {
            Region = null;
            if (active.Remove(this)) CountChanged?.Invoke();
        }

        public void Recover(float delay)
        {
            if (!active.Contains(this)) return;
            Release();
            Restore(delay, false);
        }

        protected abstract void Restore(float delay, bool immediate);
        protected virtual void OnDestroy() => Release();
        internal static bool AnyIn(WorldDropRegion region) => active.Any(use => use.Region == region);
        internal static void RecoverRegion(WorldDropRegion region, Vector3 origin)
        {
            var uses = active.Where(use => use.Region == region)
                .OrderBy(use => (use.transform.position - origin).sqrMagnitude).ToArray();
            for (int i = 0; i < uses.Length; i++) uses[i].Recover(i * .05f);
        }
        public static void ReclaimForTransition()
        {
            foreach (var use in active.ToArray())
            {
                use.Release();
                use.Restore(0, true);
            }
        }
    }
}
