using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PuzzleApple.V5.Editor
{
    public static class DoorMemoryBaker
    {
        public const string OutputPath="Assets/Textures/V5/DoorMemory.png";

        public static void Bake()
        {
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            if(!Application.isPlaying || !entry || !entry.journey.Door || entry.journey.DoorProgress!=0)
                throw new InvalidOperationException("Capture the closed white door in a running Chapter I scene.");
            var journey=entry.journey;
            var parts=journey.Door.GetComponentInParent<HandledDoor>().GetComponentsInChildren<Renderer>();
            var centre=journey.Door.GetComponent<Renderer>().bounds.center-journey.Root.right*.06f;
            Capture(entry,parts,centre,journey.Root.rotation,3.2f,512,768,OutputPath);
        }

        public static void BakeMirror()
        {
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            if(!Application.isPlaying || !entry || !entry.playground.InLesson)
                throw new InvalidOperationException("Capture the original mirror inside the Chapter II lesson.");
            var room=entry.playground.Lesson.transform.Find("Mirror chamber");
            if(room.Find("Reflected mirror").gameObject.activeSelf)
                throw new InvalidOperationException("Dismantle mirror mirror before capturing the original.");
            var mirror=room.Find("Original mirror");
            var parts=mirror.GetComponentsInChildren<Renderer>();
            var bounds=parts[0].bounds;
            foreach(var part in parts)bounds.Encapsulate(part.bounds);
            Capture(entry,parts,bounds.center,Quaternion.LookRotation(-mirror.forward),Mathf.Max(bounds.extents.y,bounds.extents.x*1.5f)*1.18f,
                640,960,"Assets/Textures/V5/MirrorMemory.png");
        }

        public static void BakeFloor()
        {
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            if(!Application.isPlaying || !entry || !entry.journey.Platform)
                throw new InvalidOperationException("Capture the parked platform in a running Chapter I scene.");
            var journey=entry.journey;
            var deck=journey.Platform.GetComponent<Renderer>();
            var finish=new MaterialPropertyBlock();
            deck.GetPropertyBlock(finish);
            if(finish.GetFloat("_PlatformPathWeight")<.999f || finish.GetFloat("_PlatformPathLevel")<.99f ||
                journey.Platform.MotionOutput?.HasMotion(SentenceMotion.Floor)==true)
                throw new InvalidOperationException("Capture floor while stationary in the illuminated corridor.");
            var look=journey.Root.rotation*Quaternion.LookRotation(new Vector3(-.48f,-.62f,.88f));
            Capture(entry,new[]{deck},deck.bounds.center,look,4.5f,402,603,"Assets/Textures/V5/FloorMemory.png");
        }

        static void Capture(WorldEntry entry,Renderer[] parts,Vector3 centre,Quaternion look,float size,
            int width,int height,string path)
        {
            const int captureLayer=30;
            var originalLayers=Array.ConvertAll(parts,part=>part.gameObject.layer);
            var source=entry.player.view.GetComponent<Camera>();
            var go=new GameObject("Vocabulary still capture",typeof(Camera));
            var camera=go.GetComponent<Camera>();camera.CopyFrom(source);camera.enabled=false;
            var data=go.AddComponent<UniversalAdditionalCameraData>();
            var original=source.GetComponent<UniversalAdditionalCameraData>();
            if(original){data.renderPostProcessing=original.renderPostProcessing;data.volumeLayerMask=original.volumeLayerMask;}
            camera.orthographic=true;camera.orthographicSize=size;camera.aspect=(float)width/height;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.cullingMask=1<<captureLayer;
            camera.nearClipPlane=.1f;camera.farClipPlane=25;
            camera.transform.SetPositionAndRotation(centre-look*Vector3.forward*10,look);
            var frame=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var active=RenderTexture.active;
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            try{
                // Render the actual mesh, submesh materials and runtime property blocks together.
                foreach(var part in parts)part.gameObject.layer=captureLayer;
                camera.targetTexture=frame;camera.Render();RenderTexture.active=frame;
                image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                System.IO.File.WriteAllBytes(path,image.EncodeToPNG());
            }finally{
                for(int i=0;i<parts.Length;i++)parts[i].gameObject.layer=originalLayers[i];
                RenderTexture.active=active;camera.targetTexture=null;
                RenderTexture.ReleaseTemporary(frame);
                UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(go);
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
        }
    }
}
