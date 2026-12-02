using UnityEngine;

namespace PuzzleApple.V5
{
    // Each authored passage supplies its own side walls and rail colliders.
    public sealed class PassageEnclosure : MonoBehaviour
    {
        public Renderer[] surround;
        public BoxCollider[] boundaries;
        public BoxCollider bottom;

    }
}
