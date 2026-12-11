using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace MathQuest.Core
{
    /// <summary>
    /// Swaps one scene for another (for example Menu for Battle): the new one is loaded alongside, made active, then
    /// the old one is unloaded. The new scene must be in Build Settings.
    /// </summary>
    public static class SceneLoader
    {
        private static bool isLoading;

        // The scene being left and the scene being loaded each have an Event System. Two at once make Unity print
        // warnings, so the one in the scene that is about to go is switched off before the new scene loads.
        private static void SetEventSystems(Scene scene, bool enabled)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (EventSystem eventSystem in root.GetComponentsInChildren<EventSystem>(true))
                {
                    eventSystem.enabled = enabled;
                }
            }
        }

        /// <summary>Loads <paramref name="targetSceneName"/> additively, makes it active, then unloads <paramref name="sceneToUnload"/>.</summary>
        public static void Replace(string targetSceneName, Scene sceneToUnload)
        {
            if (isLoading)
            {
                return;
            }

            if (SceneManager.GetSceneByName(targetSceneName).isLoaded)
            {
                return;
            }

            SetEventSystems(sceneToUnload, false);
            AsyncOperation load = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"Could not load scene '{targetSceneName}'. Is it in Build Settings?");
                SetEventSystems(sceneToUnload, true);
                return;
            }

            isLoading = true;
            load.completed += _ =>
            {
                isLoading = false;

                Scene target = SceneManager.GetSceneByName(targetSceneName);
                if (target.IsValid())
                {
                    SceneManager.SetActiveScene(target);
                }

                if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
                {
                    SceneManager.UnloadSceneAsync(sceneToUnload);
                }
            };
        }

        /// <summary>
        /// Same as the two-argument Replace, but with the loading transition on top: the screen is covered, the
        /// scenes are swapped, then the screen is uncovered. Pass false for an instant swap.
        /// </summary>
        public static void Replace(string targetSceneName, Scene sceneToUnload, bool withTransition)
        {
            Replace(targetSceneName, sceneToUnload, withTransition, null);
        }

        /// <summary>
        /// Same, but with a transition style of your choosing for this one scene change (for example
        /// <see cref="WipeStyle.PixelWave"/>). Pass null for the game's usual transition.
        /// </summary>
        public static void Replace(string targetSceneName, Scene sceneToUnload, bool withTransition, WipeStyle? style)
        {
            if (!withTransition)
            {
                Replace(targetSceneName, sceneToUnload);
                return;
            }

            if (isLoading || ScreenTransition.IsRunning)
            {
                return;
            }

            if (style.HasValue)
            {
                ScreenTransition.Run(() => ReplaceRoutine(targetSceneName, sceneToUnload), style.Value);
            }
            else
            {
                ScreenTransition.Run(() => ReplaceRoutine(targetSceneName, sceneToUnload));
            }
        }

        private static IEnumerator ReplaceRoutine(string targetSceneName, Scene sceneToUnload)
        {
            if (SceneManager.GetSceneByName(targetSceneName).isLoaded)
            {
                yield break;
            }

            SetEventSystems(sceneToUnload, false);
            AsyncOperation load = SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"Could not load scene '{targetSceneName}'. Is it in Build Settings?");
                SetEventSystems(sceneToUnload, true);
                yield break;
            }

            isLoading = true;
            while (!load.isDone)
            {
                yield return null;
            }

            isLoading = false;

            Scene target = SceneManager.GetSceneByName(targetSceneName);
            if (target.IsValid())
            {
                SceneManager.SetActiveScene(target);
            }

            if (sceneToUnload.IsValid() && sceneToUnload.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(sceneToUnload);
                while (unload != null && !unload.isDone)
                {
                    yield return null;
                }
            }
        }

        /// <summary>Reload with the loading transition on top. Pass false for an instant reload.</summary>
        public static void Reload(Scene sceneToReload, bool withTransition)
        {
            if (!withTransition)
            {
                Reload(sceneToReload);
                return;
            }

            if (isLoading || ScreenTransition.IsRunning || !sceneToReload.IsValid() || !sceneToReload.isLoaded)
            {
                return;
            }

            ScreenTransition.Run(() => ReloadRoutine(sceneToReload));
        }

        private static IEnumerator ReloadRoutine(Scene sceneToReload)
        {
            string sceneName = sceneToReload.name;

            var before = new HashSet<int>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                before.Add(SceneManager.GetSceneAt(i).handle);
            }

            SetEventSystems(sceneToReload, false);
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"Could not reload scene '{sceneName}'. Is it in Build Settings?");
                SetEventSystems(sceneToReload, true);
                yield break;
            }

            isLoading = true;
            while (!load.isDone)
            {
                yield return null;
            }

            isLoading = false;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!before.Contains(scene.handle) && scene.name == sceneName)
                {
                    SceneManager.SetActiveScene(scene);
                    break;
                }
            }

            if (sceneToReload.IsValid() && sceneToReload.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(sceneToReload);
                while (unload != null && !unload.isDone)
                {
                    yield return null;
                }
            }
        }

        /// <summary>Starts <paramref name="sceneToReload"/> over: loads a fresh copy next to it, then unloads the old one.</summary>
        public static void Reload(Scene sceneToReload)
        {
            if (isLoading || !sceneToReload.IsValid() || !sceneToReload.isLoaded)
            {
                return;
            }

            string sceneName = sceneToReload.name;

            // Remember the scenes that exist now, so the new copy can be told apart from the old one.
            var before = new HashSet<int>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                before.Add(SceneManager.GetSceneAt(i).handle);
            }

            SetEventSystems(sceneToReload, false);
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"Could not reload scene '{sceneName}'. Is it in Build Settings?");
                SetEventSystems(sceneToReload, true);
                return;
            }

            isLoading = true;
            load.completed += _ =>
            {
                isLoading = false;

                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    if (!before.Contains(scene.handle) && scene.name == sceneName)
                    {
                        SceneManager.SetActiveScene(scene);
                        break;
                    }
                }

                if (sceneToReload.IsValid() && sceneToReload.isLoaded)
                {
                    SceneManager.UnloadSceneAsync(sceneToReload);
                }
            };
        }
    }
}
