using System.Collections.Generic;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.LevelMap
{
    /// <summary>
    /// Shows an act's level map ambience (for example fireflies) over the level map.
    ///
    /// The Menu's Canvas draws on top of everything in the world, which would hide particle effects. So this spawns the
    /// act's effects far away in the world, films them with a camera of its own, and shows that picture in its RawImage.
    /// The RawImage uses the MathQuest/UI/Additive material, so only the glow shows and the black background adds
    /// nothing. Where the RawImage sits among its siblings decides what the ambience is in front of.
    ///
    /// The effects scroll with the map (see Follow): the camera and the effects' emitters move together as the map
    /// scrolls, while the particles already out stay where they are in the world, so they move with the map like
    /// something that lives on it. This needs the effects' Simulation Space to be World.
    ///
    /// Put this on a full-screen RawImage (Raycast Target off, so taps reach the level buttons underneath).
    /// The camera only runs while this is on screen.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class LevelMapAmbience : MonoBehaviour
    {
        [Tooltip("How tall the camera's view is, matching the Battle camera's Orthographic Size on the design screen, so "
                 + "the effects look the same size as in battle.")]
        [SerializeField, Min(0.01f)] private float designSize = 5f;

        [Tooltip("The canvas height the Design Size is for (the Canvas Scaler's reference height).")]
        [SerializeField, Min(1f)] private float designHeight = 2119.6313f;

        [Tooltip("Where in the world the effects are spawned and filmed: far from anything else, so nothing else gets in "
                 + "the picture.")]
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
            image.enabled = false; // nothing to show until an act's ambience is spawned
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
                    renderer.sortingOrder = entry.sortingOrder; // the order between this act's effects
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

        /// <summary>Where the followed content is, in this image's own UI units.</summary>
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

            // Follow the screen size: a new picture when it changes, and the same view height rule as the battle camera.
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
            picture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "LevelMapAmbience" };
            picture.Create();
            stageCamera.targetTexture = picture;
            image.texture = picture;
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

        /// <summary>The camera only films while this is on screen and there is ambience to show.</summary>
        private void RefreshCamera()
        {
            bool showing = isActiveAndEnabled && spawned.Count > 0;
            if (stageCamera != null)
            {
                stageCamera.enabled = showing;
            }

            if (stage != null)
            {
                stage.gameObject.SetActive(showing);
            }

            if (image != null)
            {
                image.enabled = showing;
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
