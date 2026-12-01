using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class ChargeDoorFace : MonoBehaviour
    {
        public Renderer[] grooves, fills;
        public Light spill;

        internal void Bind(Material grooveMaterial, Material fillMaterial, float height, float range)
        {
            foreach (var groove in grooves) groove.sharedMaterial = grooveMaterial;
            foreach (var fill in fills) fill.sharedMaterial = fillMaterial;
            spill.transform.localPosition = new Vector3(0, height * .5f, -ChargeDoor.WallHalfDepth - .55f);
            spill.range = range;
        }
    }
}
