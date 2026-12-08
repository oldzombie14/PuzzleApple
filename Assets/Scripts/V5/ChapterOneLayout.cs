using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    // The room groups are the editable level. Movement controllers use the common
    // passage coordinate frame for their local poses after the scene starts.
    [ExecuteAlways]
    public sealed class ChapterOneLayout : MonoBehaviour
    {
        public Transform[] roomGroups;
        public Transform entrance, entranceStairs;
        public Renderer openingWall, entranceFinish, entranceOutline;
        public ProgressLock revealLock;
        public Collider firstFloor, approachFloor;
        public CorridorStars approachStars;
        public PassagePlatform platform;
        public Renderer firstEdge, railEdge, approachEdge, doorEdge;
        public OuterRoomEdges tutorialShell;
        public Renderer tutorialEntrance, tutorialExit;
        public LampBody exitSphere;
        internal LampBody[] SmallSpheres { get; private set; }
        public RoomLightBalance sphereFill, farFill;
        public LampBody garageLamp, railEntranceLamp;
        public Collider[] garageFloors;
        public PassageEnclosure[] enclosures;
        public HandledDoor whiteDoor, darkEntrance;
        public ProgressLock darkExitLock;
        public OuterRoomEdges darkShell;
        public RoomLightBalance darkFill;
        public Renderer darkEntranceWall, darkExitWall;
        public GameObject hiddenExitWall;
        public LampBody centerSphere;
        public CorridorStars lessonStars;
        public Collider lessonFloor;
        public Renderer[] darkExitEdges;
        public PassageEntranceDoor garageEntrance, garageExit, farEntrance;
        public ChargeDoor ending;
        public Renderer farFloor, farCeiling;
        internal DriftingLight[] DriftingLights { get; private set; }
        public Renderer[] farWalls;
        [SerializeField, HideInInspector] SurfaceFinish[] finishes;
        readonly Dictionary<Material, Material> instances = new Dictionary<Material, Material>();

        [Serializable]
        public struct SurfaceFinish
        {
            public Renderer surface;
            public Scalar[] scalars;
            public Vector[] vectors;
            public TextureValue[] textures;
        }
        [Serializable] public struct Scalar { public string name; public float value; }
        [Serializable] public struct Vector { public string name; public Vector4 value; }
        [Serializable] public struct TextureValue { public string name; public Texture value; }

        internal void Prepare()
        {
            var spheres = new List<LampBody>(exitSphere.transform.parent.GetComponentsInChildren<LampBody>());
            spheres.Remove(exitSphere);
            SmallSpheres = spheres.ToArray();
            DriftingLights = farFloor.transform.parent.GetComponentsInChildren<DriftingLight>();
            foreach (var group in roomGroups)
                while (group.childCount > 0)
                    group.GetChild(0).SetParent(transform, true);

            ApplyFinishes();
        }

        void OnEnable()
        {
            if (!Application.isPlaying) ApplyFinishes();
        }

        void ApplyFinishes()
        {
            if (finishes == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var finish in finishes)
            {
                if (!finish.surface) continue;
                finish.surface.GetPropertyBlock(block);
                foreach (var item in finish.scalars) block.SetFloat(item.name, item.value);
                foreach (var item in finish.vectors) block.SetVector(item.name, item.value);
                foreach (var item in finish.textures) block.SetTexture(item.name, item.value);
                finish.surface.SetPropertyBlock(block);
            }
        }

        // Animated materials are local to this visit. All renderers sharing an
        // authored finish still share its animated instance.
        internal Material Animate(Material source)
        {
            if (instances.TryGetValue(source, out var copy)) return copy;
            copy = new Material(source);
            instances.Add(source, copy);
            foreach (var surface in GetComponentsInChildren<Renderer>(true))
            {
                var materials = surface.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] == source) { materials[i] = copy; changed = true; }
                if (changed) surface.sharedMaterials = materials;
            }
            return copy;
        }

        readonly List<Material> separateMaterials = new List<Material>();
        internal Material AnimateSeparate(params Renderer[] surfaces)
        {
            var material = new Material(surfaces[0].sharedMaterial);
            separateMaterials.Add(material);
            foreach (var surface in surfaces) surface.sharedMaterial = material;
            return material;
        }

        void OnDestroy()
        {
            foreach (var material in separateMaterials) Destroy(material);
            foreach (var material in instances.Values) Destroy(material);
        }
    }
}
