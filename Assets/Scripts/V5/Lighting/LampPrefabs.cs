using PuzzleApple.V5.Playground;
using UnityEngine;

namespace PuzzleApple.V5
{
    [CreateAssetMenu(menuName = "PuzzleApple/V5/Lamp prefabs")]
    public sealed class LampPrefabs : ScriptableObject
    {
        public LampBody cube, sphere, octahedron, tutorialExitSphere;
        public DriftingLight driftingCube;
        public OpeningLight createdCube, createdSphere, createdOctahedron;

        static LampPrefabs shared;
        public static LampPrefabs Default => shared ? shared : shared = Resources.Load<LampPrefabs>("V5/LampPrefabs");

        public LampBody Body(InstanceShape shape)=>shape switch
        {
            InstanceShape.Cube=>cube, InstanceShape.Sphere=>sphere, InstanceShape.Octahedron=>octahedron,
            _=>throw new System.ArgumentOutOfRangeException(nameof(shape))
        };

        public OpeningLight Created(InstanceShape shape) => shape switch
        {
            InstanceShape.Cube => createdCube,
            InstanceShape.Sphere => createdSphere,
            InstanceShape.Octahedron => createdOctahedron,
            _ => throw new System.ArgumentOutOfRangeException(nameof(shape))
        };
    }
}
