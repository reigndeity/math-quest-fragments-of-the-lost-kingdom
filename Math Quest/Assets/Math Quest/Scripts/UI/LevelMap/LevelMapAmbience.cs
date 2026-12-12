using System.Collections.Generic;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MathQuest.UI.LevelMap
{
    /// <summary>Shows an act's level map ambience (for example fireflies) over the level map.</summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class LevelMapAmbience : MonoBehaviour
    {
        [Tooltip("How tall the camera's view is, matching the Battle camera's Orthographic Size on the design screen, so the effects look the same size as in battle.")]
        [SerializeField, Min(0.01f)] private float designSize = 5f;

        [Tooltip("The canvas height the Design Size is for (the Canvas Scaler's reference height).")]
        [SerializeField, Min(1f)] private float designHeight = 2119.6313f;

        [Tooltip("Where in the world the effects are spawned and filmed: far from anything else, so nothing else gets in the picture.")]
        [SerializeField] private Vector3 stagePosition = new(0f, -5000f, 0f);

        private RawImage image;
        private Camera stageCamera;
        private Transform stage;
        private RenderTexture picture;
        private readonly List<GameObject> spawned = new();
        private RectTransform followed;
        private Vector2 lastFollowedPosition;

        private void Awake()
        {
            image = GetComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
        }

        /// <summary>Replaces the ambience with this act's Level Map Ambience.</summary>
        public void Show(ActResource act)
        {
            Clear();
            if (act == null || act.mapAmbience == null)
            {
                return;
            }

            foreach (ActAmbience entry in act.mapAmbience)
            {
                if (entry == null || entry.prefab == null)
                {
                    continue;
                }

                EnsureStage();
                GameObject effect = Instantiate(entry.prefab, stage, false);
                effect.name = entry.prefab.name;
                foreach (Renderer renderer in effect.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sortingOrder = entry.sortingOrder;
                }

                foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.MainModule main = particles.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.World; // so they stay on the map when it scrolls
                }
                spawned.Add(effect);
            }

            RefreshCamera();
        }

        /// <summary>Makes the ambience scroll with this (the level map's scrolling content).</summary>
        public void Follow(RectTransform content)
        {
            followed = content;
            if (followed != null)
            {
                lastFollowedPosition = FollowedPosition();
            }
        }

        private Vector2 FollowedPosition() => transform.InverseTransformPoint(followed.position);

        private void Clear()
        {
            foreach (GameObject effect in spawned)
            {
                if (effect != null)
                {
                    Destroy(effect);
                }
            }

            spawned.Clear();
            RefreshCamera();
        }

        private void EnsureStage()
        {
            if (stage != null)
            {
                return;
            }

            stage = new GameObject("LevelMapAmbienceStage").transform;
            // New objects go into the active scene. Back from a battle, the Menu scene loads while the Battle scene is
            // still active and about to be unloaded, which would take the stage and its camera with it.
            SceneManager.MoveGameObjectToScene(stage.gameObject, gameObject.scene);
            stage.position = stagePosition;

            stageCamera = new GameObject("LevelMapAmbienceCamera").AddComponent<Camera>();
            stageCamera.transform.SetParent(stage, false);
            stageCamera.transform.localPosition = new Vector3(0f, 0f, -10f);
            stageCamera.orthographic = true;
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = Color.black; // adds nothing through the Additive material
            stageCamera.nearClipPlane = 0.3f;
            stageCamera.farClipPlane = 50f;
            stageCamera.allowHDR = false;
            stageCamera.allowMSAA = false;
            stageCamera.enabled = false;
        }

        private void LateUpdate()
        {
            if (stageCamera == null || !stageCamera.enabled)
            {
                return;
            }

            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            if (picture == null || picture.width != width || picture.height != height)
            {
                MakePicture(width, height);
            }

            Rect rect = ((RectTransform)transform).rect;
            stageCamera.orthographicSize = designSize * Mathf.Max(1f, rect.height / designHeight);

            // The map scrolled: move the camera and the emitters the other way by the same amount. The particles
            // already out stay put in the world, so on screen they move with the map.
            if (followed != null)
            {
                Vector2 position = FollowedPosition();
                Vector2 scrolled = position - lastFollowedPosition;
                lastFollowedPosition = position;
                float worldPerUnit = 2f * stageCamera.orthographicSize / Mathf.Max(1f, rect.height);
                stage.position -= (Vector3)(scrolled * worldPerUnit);
            }
        }

        private void MakePicture(int width, int height)
        {
            ReleasePicture();
            // A camera draws into it, and Unity 6's renderer needs a depth buffer on a camera's output texture.
            picture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32) { name = "LevelMapAmbience" };
            picture.Create();
            stageCamera.targetTexture = picture;
            image.texture = picture;
            image.enabled = true;
        }

        private void ReleasePicture()
        {
            if (picture == null)
            {
                return;
            }

            if (stageCamera != null)
            {
                stageCamera.targetTexture = null;
            }

            image.texture = null;
            picture.Release();
            Destroy(picture);
            picture = null;
        }

        private void RefreshCamera()
        {
            bool showing = isActiveAndEnabled && spawned.Count > 0 && stageCamera != null;
            if (stageCamera != null)
            {
                stageCamera.enabled = showing;
            }

            if (stage != null)
            {
                stage.gameObject.SetActive(showing);
            }

            // Only shown once it has a picture: with no texture, the additive image would paint the map white.
            if (image != null)
            {
                image.enabled = showing && picture != null;
            }

            if (!showing)
            {
                ReleasePicture();
            }
        }

        private void OnEnable()
        {
            RefreshCamera();
            if (followed != null)
            {
                lastFollowedPosition = FollowedPosition(); // no jump for scrolling done while hidden
            }
        }

        private void OnDisable() => RefreshCamera();

        private void OnDestroy()
        {
            ReleasePicture();
            if (stage != null)
            {
                Destroy(stage.gameObject);
            }
        }
    }
}
