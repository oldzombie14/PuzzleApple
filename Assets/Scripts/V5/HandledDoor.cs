using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class HandledDoor : MonoBehaviour
    {
        [field: SerializeField] public Transform Pivot { get; private set; }
        [field: SerializeField] public Transform Leaf { get; private set; }
        [field: SerializeField] public Renderer Pin { get; private set; }

    }
}
