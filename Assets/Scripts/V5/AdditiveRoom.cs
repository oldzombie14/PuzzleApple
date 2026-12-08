using UnityEngine;
using UnityEngine.SceneManagement;

namespace PuzzleApple.V5
{
    // One request per destination, shared by speculative reads and the crossing itself.
    // Park loaded roots before Start / first render, keeping the source scene authoritative.
    internal sealed class AdditiveRoom<T> where T : Component
    {
        readonly string path;
        GameObject[] roots;
        AsyncOperation request;
        public Scene Scene { get; private set; }
        public T Room { get; private set; }

        public AdditiveRoom(string name) => path = "Assets/Scenes/V5/" + name + ".unity";

        public AsyncOperation Load()
        {
            if (request != null || Room) return request;
            if (!Application.CanStreamedLevelBeLoaded(path))
            {
                Debug.LogError("Missing V5 scene in Build Settings: " + path);
                return null;
            }
            SceneManager.sceneLoaded += Loaded;
            try
            {
                request = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                return request;
            }
            finally
            {
                if (request == null) SceneManager.sceneLoaded -= Loaded;
            }
        }

        void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != path || mode != LoadSceneMode.Additive) return;
            SceneManager.sceneLoaded -= Loaded;
            Scene = scene;
            var allRoots = scene.GetRootGameObjects();
            foreach (var root in allRoots)
                if (!Room) Room = root.GetComponentInChildren<T>(true);
            foreach (var root in allRoots)
                if (root.CompareTag("EditorOnly")) root.SetActive(false);
            roots = System.Array.FindAll(allRoots, root => root.activeSelf);
            SetActive(false);
            if (!Room) Debug.LogError("Missing " + typeof(T).Name + " in " + path);
        }

        public void SetActive(bool active)
        {
            foreach (var root in roots) root.SetActive(active);
        }

        // The caller has left this loaded room and waits for unloading before allowing a new visit.
        public AsyncOperation Unload()
        {
            var unloading = SceneManager.UnloadSceneAsync(Scene);
            request = null;
            Room = null;
            roots = null;
            Scene = default;
            return unloading;
        }

        public void Release()
        {
            SceneManager.sceneLoaded -= Loaded;
            if (!Application.isPlaying) return;
            if (Scene.IsValid() && Scene.isLoaded) SceneManager.UnloadSceneAsync(Scene);
            else if (request != null && !request.isDone)
                request.completed += _ => {
                    var scene = SceneManager.GetSceneByPath(path);
                    if (Application.isPlaying && scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
                };
        }
    }
}
