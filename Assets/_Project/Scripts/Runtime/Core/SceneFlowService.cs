using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Scripting.LifecycleManagement;

namespace WapisChalo.Core
{
    /// <summary>
    /// Handles single and additive scene loading so Environment, Lighting, and Gameplay sub-scenes
    /// can be loaded independently without blocking collaboration.
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class SceneFlowService : MonoBehaviour
    {
        public static SceneFlowService Instance { get; private set; }

        public bool IsTransitioning { get; private set; }

        public event Action<string> OnSceneLoadStarted;
        public event Action<string> OnSceneLoadCompleted;
        public event Action<float> OnLoadProgressChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void LoadSceneSingle(string sceneName)
        {
            if (IsTransitioning || string.IsNullOrWhiteSpace(sceneName))
            {
                return;
            }

            StartCoroutine(LoadRoutine(sceneName, LoadSceneMode.Single, setActive: true));
        }

        public void LoadSceneAdditive(string sceneName, bool setActive = false)
        {
            if (IsTransitioning || string.IsNullOrWhiteSpace(sceneName))
            {
                return;
            }

            Scene existing = SceneManager.GetSceneByName(sceneName);
            if (existing.isLoaded)
            {
                if (setActive)
                {
                    SceneManager.SetActiveScene(existing);
                }
                return;
            }

            StartCoroutine(LoadRoutine(sceneName, LoadSceneMode.Additive, setActive));
        }

        public void UnloadSceneAdditive(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.isLoaded)
            {
                return;
            }

            SceneManager.UnloadSceneAsync(scene);
        }

        private IEnumerator LoadRoutine(string sceneName, LoadSceneMode mode, bool setActive)
        {
            IsTransitioning = true;
            OnSceneLoadStarted?.Invoke(sceneName);

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, mode);
            if (operation == null)
            {
                Debug.LogError($"[WapisChalo][SceneFlow] Failed to start load for scene '{sceneName}'. Ensure it is added to Build Profiles/Settings.");
                IsTransitioning = false;
                yield break;
            }

            while (!operation.isDone)
            {
                OnLoadProgressChanged?.Invoke(Mathf.Clamp01(operation.progress / 0.9f));
                yield return null;
            }

            if (setActive)
            {
                Scene loaded = SceneManager.GetSceneByName(sceneName);
                if (loaded.isLoaded)
                {
                    SceneManager.SetActiveScene(loaded);
                }
            }

            OnLoadProgressChanged?.Invoke(1f);
            OnSceneLoadCompleted?.Invoke(sceneName);
            IsTransitioning = false;
        }
    }
}
