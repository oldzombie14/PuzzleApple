using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    // The prefab is one metre deep. Scaling its length keeps the side walls and end planes aligned.
    public sealed class PassageEnclosure : MonoBehaviour
    {
        public Renderer[] surround;
        public BoxCollider[] boundaries;
        public BoxCollider bottom;

        internal void Fit(float centre, float length, float width, bool platform, Material black, List<Collider> rails)
        {
            transform.localPosition = Vector3.forward * centre;
            transform.localScale = new Vector3(1, 1, length);
            foreach (var surface in surround) surface.sharedMaterial = black;
            foreach (var rail in boundaries)
            {
                rail.gameObject.SetActive(!platform);
                var p = rail.transform.localPosition;
                p.x = Mathf.Sign(p.x) * (width * .5f + .1f);
                rail.transform.localPosition = p;
                if (!platform) rails.Add(rail);
            }
            bottom.transform.localPosition = Vector3.up * (platform ? -8 : -2);
            bottom.enabled = !platform;
        }
    }
}
