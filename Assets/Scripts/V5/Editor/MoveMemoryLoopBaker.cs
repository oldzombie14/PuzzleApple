using UnityEditor;
using UnityEngine;

namespace PuzzleApple.V5.Editor
{
    // Keep the recorded choreography; draw it with the same mesh, emission and halo as the corridor.
    public static class MoveMemoryLoopBaker
    {
        const string LitPath = "Assets/Textures/V5/MoveMemory.png";
        const string DarkPath = "Assets/Textures/V5/MoveMemoryDark.png";
        const string SequencePath = "Assets/GameData/V5/Opening/MoveMemory.asset";
        const int Width = 160, Height = 240, Columns = 8, Rows = 8, Frames = 64;
        const float DarkLevel = 105f / 255f;

        // Position on frame 0 (pixels, origin bottom-left), flight per loop (pixels), half height, loop phase on frame 0.
        static readonly (Vector2 at, Vector2 flight, float halfHeight, float phase)[] Stars =
        {
            (new Vector2(47.9f, 32.4f), new Vector2(-8, 44), 7.9f, .30f),
            (new Vector2(49.1f, 84.5f), new Vector2(-36, 25), 4.8f, .62f),
            (new Vector2(118.4f, 114.5f), new Vector2(-40, 43), 23.8f, .22f),
            (new Vector2(53.0f, 146.4f), new Vector2(-6, -47), 12.9f, .48f),
            (new Vector2(117.0f, 137.0f), new Vector2(42, 36), 12.0f, .08f),
            (new Vector2(70.9f, 193.8f), new Vector2(-69, 3), 7.6f, .80f),
        };

        public static string Bake()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/ArtAssets-3D/V5/CorridorDiamond.asset");
            var journey = Object.FindFirstObjectByType<PassageJourney>(FindObjectsInactive.Include);
            var style = journey && journey.Stars && journey.Stars.glowStyle ? journey.Stars.glowStyle :
                AssetDatabase.LoadAssetAtPath<StarGlowStyle>("Assets/GameData/V5/Opening/CorridorStarGlow.asset");
            if (!mesh || !style) throw new System.InvalidOperationException("Missing corridor star mesh or glow style.");

            var preview = new PreviewRenderUtility();
            var material = StarGlowStyle.CreateSoftStarMaterial();
            var lit = new Texture2D(Width * Columns, Height * Rows, TextureFormat.RGB24, false);
            var dark = new Texture2D(lit.width, lit.height, TextureFormat.RGB24, false);
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                var camera = preview.camera;
                camera.orthographic = true;
                camera.orthographicSize = Height * .5f;
                camera.aspect = (float)Width / Height;
                camera.transform.position = new Vector3(Width * .5f, Height * .5f, -10);
                camera.transform.rotation = Quaternion.identity;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;

                material.SetColor("_EmissionColor", Color.white * style.emission);
                material.SetFloat("_HaloRadius", style.haloRadius);
                material.SetFloat("_HaloIntensity", style.haloOpacity);
                var surfaces = new MeshRenderer[Stars.Length];
                for (int i = 0; i < Stars.Length; i++)
                {
                    var star = new GameObject("Move memory star", typeof(MeshFilter), typeof(MeshRenderer));
                    preview.AddSingleGO(star);
                    star.GetComponent<MeshFilter>().sharedMesh = mesh;
                    surfaces[i] = star.GetComponent<MeshRenderer>();
                    surfaces[i].localBounds = style.SoftStarBounds(mesh.bounds);
                    surfaces[i].sharedMaterial = material;
                }
                var ink = new MaterialPropertyBlock();
                for (int f = 0; f < Frames; f++)
                {
                    for (int i = 0; i < Stars.Length; i++)
                    {
                        var star = Stars[i];
                        float phase = Mathf.Repeat(star.phase + f / (float)Frames, 1);
                        float reveal = Mathf.SmoothStep(0, 1, phase / .18f) * (1 - Mathf.SmoothStep(0, 1, (phase - .68f) / .32f));
                        var surface = surfaces[i];
                        surface.transform.position = star.at + star.flight * (phase - star.phase);
                        surface.transform.localScale = Vector3.one * (2 * star.halfHeight * Mathf.Lerp(.4f, 1, reveal));
                        ink.SetColor("_BaseColor", new Color(0, 0, 0, reveal));
                        surface.SetPropertyBlock(ink);
                    }
                    int x = f % Columns * Width, y = (Rows - 1 - f / Columns) * Height;
                    camera.Render();
                    RenderTexture.active = target;
                    lit.ReadPixels(new Rect(0, 0, Width, Height), x, y, false);
                }
                // The dim print follows the very same light profile and flight frame.
                var pixels = lit.GetPixels32();
                var black = new Color32(0, 0, 0, 255);
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = Color32.Lerp(black, pixels[i], DarkLevel);
                dark.SetPixels32(pixels);
                Save(lit, LitPath);
                Save(dark, DarkPath);
            }
            finally
            {
                preview.camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                preview.Cleanup();
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(lit);
                Object.DestroyImmediate(dark);
            }
            var clip = AssetDatabase.LoadAssetAtPath<SnapshotSequence>(SequencePath);
            if (clip)
            {
                clip.columns = Columns; clip.rows = Rows; clip.frames = Frames; clip.aspect = (float)Width / Height;
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssetIfDirty(clip);
            }
            return "Baked " + Frames + " looping frames";
        }

        static void Save(Texture2D texture, string path)
        {
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }
    }
}
