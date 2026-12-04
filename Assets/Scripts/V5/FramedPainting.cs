using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using PuzzleApple.V5.Playground;

namespace PuzzleApple.V5
{
    [ExecuteAlways]
    public sealed class FramedPainting : MonoBehaviour
    {
        public MeshRenderer canvas;
        public MeshCollider pickSurface;
        public Camera artCamera;
        public SpriteRenderer sky, tree, ground;
        public Light2D groundFill;
        public PaintedSun sun;
        public Sprite squareSun, diamondSun;
        [Min(0)] public float paperFill = .56f;
        [Tooltip("Horizon height measured from the bottom of the full sky sprite.")]
        [Range(0, 1)] public float horizonHeight = .228f;
        [Min(0)] public float sunDiametersBelowHorizon = 1.5f;

        ChapterRoom room;
        RenderTexture picture;
        MaterialPropertyBlock ink;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        sealed class LampImage
        {
            public PlayerInstance instance;
            public OpeningLight lamp;
            public SpriteRenderer sprite;
            public Light2D glow;
            public float reveal, brightness;
        }
        readonly List<LampImage> images = new List<LampImage>();

        internal void AddLampImage(OpeningLight lamp)
        {
            var instance = lamp.GetComponent<PlayerInstance>();
            var go = new GameObject("Painted " + instance.Shape);
            go.SetActive(false);
            go.layer = sun.gameObject.layer;
            go.transform.SetParent(sun.transform.parent, false);
            var sprite = go.AddComponent<SpriteRenderer>();
            sprite.sprite = instance.Shape switch {
                InstanceShape.Cube => squareSun,
                InstanceShape.Octahedron => diamondSun,
                _ => sun.disc.sprite
            };
            sprite.sharedMaterial = sun.disc.sharedMaterial;
            sprite.sortingLayerID = ground.sortingLayerID;
            sprite.sortingOrder = ground.sortingOrder + 1;
            var glow = go.AddComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.color = sun.sunlight.color;
            glow.targetSortingLayers = sun.sunlight.targetSortingLayers;
            glow.pointLightInnerRadius = sun.sunlight.pointLightInnerRadius;
            glow.pointLightOuterRadius = sun.sunlight.pointLightOuterRadius;
            images.Add(new LampImage { instance = instance, lamp = lamp, sprite = sprite, glow = glow });
        }

        internal void UpdateLampImages(GardenField garden, bool mirroring, bool inside)
        {
            var panel = canvas.transform;
            var normal = room.gardenThreshold.forward;
            var mid = room.roomFill.transform.TransformPoint(room.roomFill.interior.center);
            float toPanel = Vector3.Dot(panel.position - mid, normal);
            // A fixed viewpoint on the mirror plane gives the painted image a stable composition.
            // Distance behind the living frame determines foreshortening and apparent diameter.
            var eye = panel.position - normal * toPanel;
            for (int i = images.Count - 1; i >= 0; i--)
            {
                var image = images[i];
                bool exists = image.instance && !image.instance.Recovering;
                bool wanted = exists && mirroring && image.lamp.EmitsLight;
                image.reveal = inside ? 0 : room.mirrors.FadeLightImage(image.reveal, wanted);
                if (!exists && image.reveal == 0)
                {
                    Destroy(image.sprite.gameObject);
                    images.RemoveAt(i);
                    continue;
                }
                bool visible = image.reveal > 0;
                if (visible && exists)
                {
                    var ray = garden.ProjectGardenLamp(image.lamp.transform.position) - eye;
                    float depth = Vector3.Dot(ray, normal);
                    visible = depth > .001f;
                    if (visible)
                    {
                        float factor = toPanel / depth;
                        var onPanel = panel.InverseTransformPoint(eye + factor * ray);
                        var pos = artCamera.ViewportToWorldPoint(new Vector3(.5f + onPanel.x, .5f + onPanel.y,
                            artCamera.WorldToViewportPoint(sun.transform.position).z));
                        var tr = image.sprite.transform;
                        tr.position = pos;
                        float height = OpeningLightField.CreatedDiameter * factor * 2 * artCamera.orthographicSize /
                            panel.TransformVector(Vector3.up).magnitude;
                        tr.localScale = Vector3.one * (height / (image.sprite.sprite.bounds.size.y *
                            tr.parent.lossyScale.y * sun.visibleDiscFraction));
                        image.brightness = image.lamp.Brightness * image.lamp.RevealAmount;
                    }
                }
                image.sprite.gameObject.SetActive(visible);
                if (!visible) continue;
                float opacity = Mathf.SmoothStep(0, 1, image.reveal) * image.brightness;
                image.sprite.color = new Color(1, 1, 1, opacity);
                image.glow.intensity = sun.intensity * opacity;
            }
        }

        internal void Bind(ChapterRoom owner)
        {
            room = owner;
            var capabilities = SentenceCapabilityCatalog.Default;
            SentenceEntity.Bind(owner.Entry.Entities, ground, ground, () => owner.Space)
                .WithProperty(capabilities.floor)
                .WithProperty(capabilities.light, () => owner.Entry.sentenceRuntime.Emits(capabilities.floor, owner.Space));
            sun.Bind(owner, this);
        }

        internal Rect GetSunBounds(Vector2 start, out Rect legacyArc, out float startAngle)
        {
            var plane = sun.transform.parent;
            Vector2 min = plane.InverseTransformPoint(artCamera.ViewportToWorldPoint(new Vector3(0, 0, artCamera.nearClipPlane)));
            Vector2 max = plane.InverseTransformPoint(artCamera.ViewportToWorldPoint(new Vector3(1, 1, artCamera.nearClipPlane)));
            var skyBounds = sky.sprite.bounds;
            var horizon = skyBounds.center;
            horizon.y = Mathf.Lerp(skyBounds.min.y, skyBounds.max.y, horizonHeight);
            float horizonY = plane.InverseTransformPoint(sky.transform.TransformPoint(horizon)).y;
            Vector2 radius = Vector2.Scale(sun.disc.sprite.bounds.extents, sun.transform.localScale) * sun.visibleDiscFraction;
            float centreX = (min.x + max.x) * .5f;
            // Both turning points clear the frame by a full disc, including when the canvas is cropped.
            float halfWidth = Mathf.Max((max.x - min.x) * .5f, Mathf.Abs(start.x - centreX)) + 2 * radius.x;
            float offset = (start.x - centreX) / Mathf.Max(.001f, halfWidth);
            startAngle = Mathf.Acos(Mathf.Clamp(offset, -1, 1));
            float bottom = horizonY - (2 * sunDiametersBelowHorizon - 1) * radius.y;
            // Fit the parabola through the sun in the original painting.
            float rise = (start.y - bottom) / Mathf.Max(.001f, 1 - offset * offset);
            legacyArc = Rect.MinMaxRect(centreX - halfWidth, bottom, centreX + halfWidth, bottom + rise);
            return Rect.MinMaxRect(min.x + radius.x, Mathf.Max(horizonY,min.y) + radius.y,
                max.x - radius.x, max.y - radius.y);
        }

        void OnEnable() => PrepareCanvas();

        void PrepareCanvas()
        {
            if (!artCamera || !canvas || !sky || !sky.sprite) return;
            var canvasScale = canvas.transform.lossyScale;
            float aspect = Mathf.Abs(canvasScale.x / canvasScale.y);
            var size = sky.sprite.bounds.size;
            float height = Mathf.Min(size.y, size.x / aspect);
            artCamera.orthographicSize = height * sky.transform.lossyScale.y * .5f;
            int pixelsY = Mathf.Max(1, Mathf.RoundToInt(height * sky.sprite.pixelsPerUnit));
            int pixelsX = Mathf.Max(1, Mathf.RoundToInt(pixelsY * aspect));
            if (!picture || picture.width != pixelsX || picture.height != pixelsY)
            {
                ReleaseCanvas();
                picture = new RenderTexture(pixelsX, pixelsY, 24, RenderTextureFormat.ARGBHalf) {
                    name = "Framed painting", hideFlags = HideFlags.DontSave,
                    useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
                };
                artCamera.targetTexture = picture;
            }
            artCamera.aspect = aspect;
            artCamera.enabled = !Application.IsPlaying(gameObject) || canvas.isVisible || !picture.IsCreated();
            ink ??= new MaterialPropertyBlock();
            canvas.GetPropertyBlock(ink);
            ink.SetTexture(BaseMap, picture);
            canvas.SetPropertyBlock(ink);
        }

        void LateUpdate()
        {
            PrepareCanvas();
            if (room)
                groundFill.intensity = paperFill + room.Entry.sentenceRuntime.FloorGlow(room.Space);
        }

        void OnDisable() => ReleaseCanvas();
        void ReleaseCanvas()
        {
            if (artCamera) { artCamera.enabled = false; artCamera.targetTexture = null; }
            if (!picture) return;
            if (canvas) canvas.SetPropertyBlock(null);
            picture.Release();
            if (Application.IsPlaying(gameObject)) Destroy(picture);
            else DestroyImmediate(picture);
            picture = null;
        }

        internal string WordAt(Vector2 uv)
        {
            if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1) return null;
            var point = artCamera.ViewportToWorldPoint(new Vector3(uv.x, uv.y, artCamera.nearClipPlane));
            if (OpaqueAt(tree, point)) return null;
            foreach (var image in images)
                if (image.sprite.gameObject.activeInHierarchy && image.sprite.color.a > 0 && OpaqueAt(image.sprite, point))
                    return "light";
            if (OpaqueAt(ground, point)) return "floor";
            return sun.Lit && OpaqueAt(sun.disc, point) ? "light" : null;
        }

        // Use the same cropped projection, sprite pivots and alpha as the painted image.
        static bool OpaqueAt(SpriteRenderer layer, Vector3 point)
        {
            var sprite = layer.sprite;
            Vector2 pixel = (Vector2)layer.transform.InverseTransformPoint(point) * sprite.pixelsPerUnit + sprite.pivot;
            var rect = sprite.rect;
            if (pixel.x < 0 || pixel.y < 0 || pixel.x >= rect.width || pixel.y >= rect.height) return false;
            return sprite.texture.GetPixel((int)(rect.x + pixel.x), (int)(rect.y + pixel.y)).a >= .5f;
        }
    }
}
