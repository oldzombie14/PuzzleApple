using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using PuzzleApple.V5.Cognition;
using PuzzleApple.V5.Playground;

namespace PuzzleApple.V5
{
    // One seed and one doorway. The soil repeats across the horizontal boundaries.
    public sealed class GardenField : MonoBehaviour, IMirrorSentenceTarget
    {
        [SerializeField] BoxCollider doorway;
        [SerializeField] MeshRenderer soil;
        [SerializeField] GameObject[] enclosure;
        [SerializeField, Min(3)] int tilesPerCircuit = 3;

        ChapterRoom room, gallery;
        FirstPersonController player;
        Camera eye;
        GardenFrameView window;
        LampBody reflectedSun, gallerySun;
        Collider sunCollider, gallerySunCollider;
        MaterialPropertyBlock sunTint;
        Material sunMaterial;
        internal Material SoilMaterial { get; private set; }
        float sunReveal;
        MeshRenderer[] patches;
        Vector2 tileSize;
        Vector3 origin;
        Vector2Int lastCell;
        bool outdoors;
        Animation tree;
        float growthTime;
        public float GrowthTime => growthTime;
        internal OpeningLightField Lamps { get; private set; }
        CameraClearFlags previousClear;
        float previousFar;

        internal void Bind(ChapterRoom owner, ChapterRoom corridor, WorldEntry entry)
        {
            room = owner;
            gallery = corridor;
            player = entry.player;
            eye = player.view.GetComponent<Camera>();
            SoilMaterial = new Material(soil.sharedMaterial);
            soil.sharedMaterial = SoilMaterial;
            room.floor.GetComponent<Renderer>().sharedMaterial = SoilMaterial;
            var bounds = soil.bounds;
            tree = soil.GetComponentInParent<Animation>();
            origin = bounds.center;
            tileSize = new Vector2(bounds.size.x, bounds.size.z);
            // Keep the authored patch on the animated seed. Only the surrounding soil streams.
            patches = new MeshRenderer[25];
            for (int i = 0; i < patches.Length; i++)
            {
                var patch = new GameObject("Open soil").transform;
                patch.SetParent(soil.transform.parent, false);
                patch.localRotation = soil.transform.localRotation;
                patch.localScale = soil.transform.localScale;
                patch.gameObject.AddComponent<MeshFilter>().sharedMesh = soil.GetComponent<MeshFilter>().sharedMesh;
                var renderer = patch.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = soil.sharedMaterial;
                renderer.renderingLayerMask = soil.renderingLayerMask;
                patches[i] = renderer;
            }
            lastCell = new Vector2Int(int.MaxValue, int.MaxValue);
            StreamSoil(origin);
            window = new GardenFrameView(eye, gallery.gardenThreshold, doorway, entry.journey.floorPortalShader);
            SentenceEntity.Bind(entry.Entities, this, this, () => corridor.Space);
        }

        bool GalleryAxis => !outdoors && gallery.box.Opened && room.Entry.playground.CurrentRoom == gallery;
        bool Mirroring => GalleryAxis && room.Entry.sentenceRuntime.HasEffect(CognitionSignal.MirrorLight, gallery.Space);
        PassageJourney.LightSpace LampSpaces() => Mirroring ? room.Space | gallery.Space : room.Space;
        Vector3 MirrorPoint(Vector3 point)
        {
            var centre = gallery.roomFill.transform.TransformPoint(gallery.roomFill.interior.center);
            return centre + Vector3.Reflect(point - centre, gallery.gardenThreshold.forward);
        }

        internal void BindPlacedLights(WorldEntry entry)
        {
            var root = new GameObject("Placed garden lights").transform;
            root.position = tree.transform.position;
            root.SetParent(transform, true);
            Lamps = root.gameObject.AddComponent<OpeningLightField>();
            var master = Instantiate(LampPrefabs.Default.cube, root);
            master.Place("Garden lamp appearance", Vector3.zero, 1, entry.journey.lampMaterial);
            master.surface.enabled = master.glow.enabled = master.GetComponent<Collider>().enabled = false;
            var source = master.gameObject.AddComponent<OpeningLight>();
            Lamps.stateSource = source;
            Lamps.observer = player.view;
            Lamps.ground = room.floor;
            Lamps.indoorStyle = entry.journey.LightStyle;
            // The portal camera sees these lights while the player is in the remote gallery scene.
            Lamps.pointLightDistance = float.PositiveInfinity;
            var caps = SentenceCapabilityCatalog.Default;
            var output = new SentenceStateOutput(source, source, caps.emission, () => source.Brightness,
                on => source.Brightness != (on ? 1 : 0),
                on => source.TransitionEnabled && source.TargetOn == on && source.Brightness != (on ? 1 : 0),
                source.SetOn, source.HoldCurrentState, source.HoldCurrentState, stateType: typeof(EmissionState));
            output.ControlSpaces = LampSpaces;
            source.LightOutput = output;
            Lamps.BindSentenceOutput(entry, LampSpaces, output);
            Lamps.LampAdded += lamp =>
            {
                lamp.surface.renderingLayerMask = soil.renderingLayerMask;
                lamp.glow.GetUniversalAdditionalLightData().renderingLayers = soil.renderingLayerMask;
                gallery.framedPainting.AddLampImage(lamp);
            };
            var motion = root.gameObject.AddComponent<LightSentenceEffects>();
            motion.field = Lamps;
            motion.stateSource = source;
            motion.observer = player.view;
            motion.ground = room.floor;
            motion.MotionOutput = SentenceMotionOutput.Bind(entry.Entities, motion, LampSpaces, caps.position,
                m => m == SentenceMotion.Light || m == SentenceMotion.LightToFloor || m == SentenceMotion.LightToLight,
                (m,g) => motion.CanMove(m), apply: o => motion.Apply(o.HasMotion),
                stateType: typeof(LightSentenceEffects.MotionState), emits: () => Lamps.AnyEmitting);
        }

        void CreateSun()
        {
            reflectedSun = Instantiate(LampPrefabs.Default.sphere, transform);
            reflectedSun.name = "Reflection of painted sun";
            sunMaterial = Playground.OpeningLightField.CreateRevealMaterial(reflectedSun.surface.sharedMaterial);
            reflectedSun.surface.sharedMaterial = sunMaterial;
            reflectedSun.surface.renderingLayerMask = soil.renderingLayerMask;
            reflectedSun.glow.GetUniversalAdditionalLightData().renderingLayers = soil.renderingLayerMask;
            sunCollider = reflectedSun.GetComponent<Collider>();
            // When the reflected disc straddles the portal plane its near hemisphere is in the gallery.
            // The doorway depth masks the far hemisphere there; the portal camera renders it in the garden.
            gallerySun = Instantiate(reflectedSun, gallery.gardenThreshold);
            gallerySun.name = "Painted sun at garden frame";
            gallerySun.glow.enabled = false;
            gallerySunCollider = gallerySun.GetComponent<Collider>();
            var motor = player.GetComponent<CharacterController>();
            Physics.IgnoreCollision(sunCollider, motor);
            Physics.IgnoreCollision(gallerySunCollider, motor);
            sunTint = new MaterialPropertyBlock();
        }

        public bool MirrorWouldChange(CognitionSignal signal) =>
            signal == CognitionSignal.MirrorLight && gallery && room.Entry && GalleryAxis &&
            (gallery.framedPainting.sun.Lit || Lamps.AnyEmitting);

        void UpdateSun()
        {
            var art = gallery.framedPainting;
            var sun = art.sun;
            bool active = Mirroring && sun.Lit;
            sunReveal = outdoors ? 0 : gallery.mirrors.FadeLightImage(sunReveal, active);
            if (sunReveal <= 0)
            {
                if (reflectedSun && reflectedSun.gameObject.activeSelf)
                {
                    reflectedSun.gameObject.SetActive(false);
                    gallerySun.gameObject.SetActive(false);
                }
                return;
            }
            if (!reflectedSun) CreateSun();
            else if (!reflectedSun.gameObject.activeSelf)
            {
                reflectedSun.gameObject.SetActive(true);
                gallerySun.gameObject.SetActive(true);
            }
            Vector3 uv = art.artCamera.WorldToViewportPoint(sun.transform.position);
            var onCanvas = art.canvas.transform.TransformPoint(new Vector3(uv.x - .5f, uv.y - .5f, 0));
            // Map the longitudinal mirror plane into the remote scene through the same frame as the camera.
            var image = MirrorPoint(onCanvas);
            gallerySun.transform.position = image;
            reflectedSun.transform.position = doorway.bounds.center + (image - gallery.gardenThreshold.position);
            float discSize = sun.disc.bounds.size.y * sun.visibleDiscFraction / (2 * art.artCamera.orthographicSize);
            float diameter = discSize * art.canvas.transform.TransformVector(Vector3.up).magnitude;
            reflectedSun.transform.localScale = Vector3.one * (diameter / transform.lossyScale.y);
            gallerySun.transform.localScale = Vector3.one * (diameter / gallery.gardenThreshold.lossyScale.y);
            var tint = sun.sunlight.color;
            reflectedSun.glow.color = tint;
            float opacity = Mathf.SmoothStep(0, 1, sunReveal) * sun.Brightness;
            var style = room.roomFill.style;
            float output = style.LampIntensity(diameter);
            reflectedSun.glow.range = style.LampRange(output * sun.intensity);
            reflectedSun.glow.intensity = output * sun.sunlight.intensity * Mathf.SmoothStep(0, 1, sunReveal);
            tint.a = opacity;
            sunTint.SetColor("_BaseColor", tint);
            sunTint.SetColor("_EmissionColor", sun.sunlight.color * reflectedSun.glow.intensity);
            sunCollider.enabled = gallerySunCollider.enabled = active;
            reflectedSun.surface.SetPropertyBlock(sunTint);
            gallerySun.surface.SetPropertyBlock(sunTint);
        }

        internal Vector3 ProjectGardenLamp(Vector3 gardenPosition)
        {
            var unfolded = gallery.gardenThreshold.position + (gardenPosition - doorway.bounds.center);
            return MirrorPoint(unfolded);
        }

        void GrowWhileLit()
        {
            if (growthTime >= tree.clip.length) return;
            var seed = tree.transform.position;
            bool ReachesSeed(Light lamp)
            {
                if (!lamp || !lamp.isActiveAndEnabled || lamp.intensity <= 0) return false;
                var toSeed = seed - lamp.transform.position;
                if (toSeed.sqrMagnitude >= lamp.range * lamp.range) return false;
                return lamp.type != LightType.Spot ||
                    Vector3.Angle(lamp.transform.forward, toSeed) < lamp.spotAngle * .5f;
            }
            bool lit = ReachesSeed(room.bulb) || (reflectedSun && ReachesSeed(reflectedSun.glow));
            if (!lit)
                foreach (var lamp in Lamps.ActiveLamps)
                    if (lamp && ReachesSeed(lamp.glow)) { lit = true; break; }
            if (!lit) return;
            growthTime = Mathf.Min(tree.clip.length, growthTime + Time.deltaTime);
            tree.clip.SampleAnimation(tree.gameObject, growthTime);
        }

        internal Renderer SunAt(Collider hit)
        {
            if (!reflectedSun || !sunCollider.enabled || !reflectedSun.gameObject.activeInHierarchy) return null;
            if (hit == gallerySunCollider) return gallerySun.surface;
            return hit == sunCollider ? reflectedSun.surface : null;
        }

        internal bool RayThroughFrame(Ray ray, float reach, out Ray mapped, out float remaining, out ChapterRoom other)
        {
            var axis = gallery.gardenThreshold.forward;
            var here = outdoors ? doorway.bounds.center : gallery.gardenThreshold.position;
            var there = outdoors ? gallery.gardenThreshold.position : doorway.bounds.center;
            other = outdoors ? gallery : room;
            mapped = default;
            remaining = 0;
            bool positive = Vector3.Dot(ray.origin - here, axis) >= 0;
            if (!outdoors && !positive || !new Plane(axis, here).Raycast(ray, out float distance) || distance >= reach) return false;
            var offset = ray.GetPoint(distance) - here;
            var half = Vector3.Scale(doorway.size, doorway.transform.lossyScale) * .5f;
            if (Mathf.Abs(Vector3.Dot(offset, gallery.gardenThreshold.right)) >= half.x || Mathf.Abs(offset.y) >= half.y) return false;
            var turn = outdoors && positive ? Quaternion.AngleAxis(180, Vector3.up) : Quaternion.identity;
            mapped = new Ray(there + turn * offset, turn * ray.direction);
            remaining = reach - distance;
            return true;
        }

        void StreamSoil(Vector3 feet)
        {
            var cell = new Vector2Int(Mathf.RoundToInt((feet.x - origin.x) / tileSize.x),
                Mathf.RoundToInt((feet.z - origin.z) / tileSize.y));
            if (cell == lastCell) return;
            lastCell = cell;
            int i = 0;
            for (int z = -2; z <= 2; z++)
                for (int x = -2; x <= 2; x++)
                {
                    var index = cell + new Vector2Int(x, z);
                    var patch = patches[i++];
                    patch.enabled = index != Vector2Int.zero;
                    patch.transform.position = soil.transform.position + new Vector3(index.x * tileSize.x, 0, index.y * tileSize.y);
                }
        }

        internal void AfterMove(Vector3 previous)
        {
            Vector3 feet = player.transform.position;
            bool fromGarden = room.roomFill.Contains(previous + Vector3.up * .3f);
            Vector3 source = fromGarden ? doorway.bounds.center : gallery.gardenThreshold.position;
            Vector3 destination = fromGarden ? gallery.gardenThreshold.position : doorway.bounds.center;
            var axis = gallery.gardenThreshold.forward;
            float a = Vector3.Dot(previous - source, axis);
            float b = Vector3.Dot(feet - source, axis);
            if ((a > 0 && b <= 0 || fromGarden && a < 0 && b >= 0) && a != b)
            {
                var at = Vector3.Lerp(previous, feet, a / (a - b)) + Vector3.up * .3f - source;
                var opening = Vector3.Scale(doorway.size, doorway.transform.lossyScale) * .5f;
                if (Mathf.Abs(Vector3.Dot(at, gallery.gardenThreshold.right)) < opening.x && Mathf.Abs(at.y) < opening.y)
                {
                    var turn = fromGarden && a > 0 ? Quaternion.AngleAxis(180, Vector3.up) : Quaternion.identity;
                    // A step can land exactly on the plane. Keep the receiving side unambiguous at world precision.
                    var offset = feet - source;
                    if (Mathf.Abs(b) < .001f) offset += axis * (Mathf.Sign(b - a) * .001f - b);
                    player.Relocate(destination + turn * offset, turn);
                    SetOutdoors(!fromGarden);
                    room.Entry.sentenceRuntime.ReevaluateScope();
                    return;
                }
            }
            if (!fromGarden) return;
            // Both landmarks are inside one circuit of the repeating soil.
            var centre = (origin + doorway.bounds.center) * .5f;
            float width = tileSize.x * tilesPerCircuit, depth = tileSize.y * tilesPerCircuit;
            var shift = new Vector3(Mathf.Floor((feet.x - centre.x) / width + .5f) * width, 0,
                Mathf.Floor((feet.z - centre.z) / depth + .5f) * depth);
            if (shift.sqrMagnitude > 0) player.Relocate(feet - shift, Quaternion.identity);
        }

        void SetOutdoors(bool value)
        {
            if (outdoors == value) return;
            outdoors = value;
            foreach (var wall in enclosure) wall.SetActive(!value);
            if (value)
            {
                previousClear = eye.clearFlags;
                previousFar = eye.farClipPlane;
                window.RememberGalleryFog();
                SceneManager.SetActiveScene(gameObject.scene);
                eye.clearFlags = CameraClearFlags.Skybox;
                eye.farClipPlane = GardenFrameView.FieldFar;
            }
            else
            {
                if (gallery && gallery.gameObject.scene.isLoaded && SceneManager.GetActiveScene() == gameObject.scene)
                    SceneManager.SetActiveScene(gallery.gameObject.scene);
                if (eye) { eye.clearFlags = previousClear; eye.farClipPlane = previousFar; }
            }
        }

        void LateUpdate()
        {
            if (window == null || !room.Entry || !room.Entry.playground.InChapter) return;
            SetOutdoors(room.roomFill.Contains(player.transform.position + Vector3.up * .3f));
            StreamSoil(outdoors ? player.transform.position : origin);
            UpdateSun();
            gallery.framedPainting.UpdateLampImages(this, Mirroring, outdoors);
            GrowWhileLit();
            window.Draw(outdoors);
        }

        void OnDisable() => SetOutdoors(false);
        void OnDestroy()
        {
            window?.Dispose();
            if (SoilMaterial) Destroy(SoilMaterial);
            if (gallerySun) Destroy(gallerySun.gameObject);
            if (sunMaterial) Destroy(sunMaterial);
        }
    }
}
