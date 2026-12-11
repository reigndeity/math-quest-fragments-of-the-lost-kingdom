using UnityEngine;
using MathQuest.Battle.Vfx;
using MathQuest.Data;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace MathQuest.Battle.Characters
{
    /// <summary>
    /// A gentle idle so a character is never fully still, with no new art: it can float up and down, breathe (stretch a
    /// little taller and thinner, then back), and sway side to side. Mix them as you like; each one at 0 is off.
    ///
    /// Breathing and swaying happen around the character's feet (its Root effect anchor, or the bottom of this object
    /// when it has none), so it stays standing in its spot. Sizes are a fraction of this object's height, so they look
    /// the same whatever size the character is drawn.
    ///
    /// Put it on the object that draws the character (a character prefab's Model, the guide book's Sprite). It only adds
    /// its own movement on top of the object's position, rotation and scale, so anything else moving the same object
    /// still works.
    ///
    /// Preview In Editor plays it outside Play mode too, to tune the numbers. It is taken off again before the scene or
    /// prefab is saved, so the movement is never saved into it, but while it plays the scene shows as having changes.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class IdleMotion : MonoBehaviour
    {
        [Header("Float (up and down)")]
        [Tooltip("How far it floats up and down, as a fraction of its height. 0 = off. About 0.02 to 0.05 for something "
                 + "that hovers; add a little Drift and Sway for a floatier feel.")]
        [SerializeField, Range(0f, 0.15f)] private float floatHeight;
        [Tooltip("Seconds for one float up and back down.")]
        [SerializeField, Min(0.1f)] private float floatPeriod = 2.4f;

        [Header("Drift (side to side)")]
        [Tooltip("How far it drifts left and right, as a fraction of its height. 0 = off. With Float on and a different "
                 + "period, the two together trace a soft looping path, which feels floatier than straight up and down.")]
        [SerializeField, Range(0f, 0.15f)] private float driftWidth;
        [Tooltip("Seconds for one drift there and back. Pick something unlike Float Period (for example 1.5 times it).")]
        [SerializeField, Min(0.1f)] private float driftPeriod = 3.6f;

        [Header("Breathe (taller and thinner, then back)")]
        [Tooltip("How much taller it gets at the top of a breath, as a fraction of its height. 0 = off. About 0.015 to "
                 + "0.04; it also gets half as much thinner, so it squashes and stretches.")]
        [SerializeField, Range(0f, 0.1f)] private float breatheAmount;
        [Tooltip("Seconds for one breath in and out.")]
        [SerializeField, Min(0.1f)] private float breathePeriod = 2.2f;

        [Header("Sway (side to side, from the feet)")]
        [Tooltip("How far it leans each way, in degrees. 0 = off. About 1 to 4.")]
        [SerializeField, Range(0f, 15f)] private float swayAngle;
        [Tooltip("Seconds for one sway there and back.")]
        [SerializeField, Min(0.1f)] private float swayPeriod = 3.2f;

        [Header("Hop (a happy little jump, played by Hop())")]
        [Tooltip("How high the hop goes, as a fraction of its height.")]
        [SerializeField, Range(0f, 0.3f)] private float hopHeight = 0.08f;
        [Tooltip("Seconds the whole hop takes: crouch, jump, land and settle.")]
        [SerializeField, Min(0.1f)] private float hopDuration = 0.5f;
        [Tooltip("How much it squashes when crouching and landing, and stretches in the air, as a fraction of its height.")]
        [SerializeField, Range(0f, 0.3f)] private float hopSquash = 0.1f;

        [Header("Timing")]
        [Tooltip("On: starts at a random point of each motion, so two characters never move in step.")]
        [SerializeField] private bool randomStart = true;

        [Header("Editor")]
        [Tooltip("On: plays outside Play mode too, so you can tune the numbers and watch. The movement is taken off before "
                 + "saving, so it is never saved, but the scene shows as having changes while it plays. Not on prefab "
                 + "copies placed in a scene (open the prefab instead), so it never adds overrides to them.")]
        [SerializeField] private bool previewInEditor;

        private RectTransform rect;
        private Transform feet;
        private float startTime;
        private float floatPhase, breathePhase, swayPhase, driftPhase;
        private float hopStart = -1f; // when the running hop started; below 0 = no hop

        // What this added last frame, taken off again before adding this frame's.
        private Vector3 addedPosition;
        private float addedAngle;
        private Vector2 addedScale = Vector2.one;

        private void Awake()
        {
            rect = transform as RectTransform;
            VfxAnchors anchors = GetComponentInChildren<VfxAnchors>(true);
            if (anchors != null)
            {
                feet = anchors.Get(VfxAnchorPoint.Root);
            }
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            EditorApplication.update += KeepEditorPlaying;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            PrefabStage.prefabSaving += OnPrefabSaving;
#endif
            startTime = Now;
            floatPhase = randomStart ? Random.value : 0f;
            breathePhase = randomStart ? Random.value : 0f;
            swayPhase = randomStart ? Random.value : 0f;
            driftPhase = randomStart ? Random.value : 0f;
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= KeepEditorPlaying;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            PrefabStage.prefabSaving -= OnPrefabSaving;
#endif
            Remove();
        }

        /// <summary>A happy little hop on top of the idle: a crouch, a jump with a stretch, then a squash on landing.</summary>
        public void Hop()
        {
            hopStart = Now;
            if (!ShouldMove)
            {
                hopStart = -1f;
            }
        }

        // How high the hop is right now (fraction of the height) and how much taller it is drawn (negative = squashed).
        private void HopNow(out float rise, out float stretch)
        {
            rise = 0f;
            stretch = 0f;
            if (hopStart < 0f)
            {
                return;
            }

            float t = (Now - hopStart) / hopDuration;
            if (t >= 1f)
            {
                hopStart = -1f;
                return;
            }

            const float crouchEnd = 0.15f, landAt = 0.65f;
            if (t < crouchEnd) // crouch
            {
                stretch = -hopSquash * Mathf.Sin(t / crouchEnd * Mathf.PI * 0.5f);
            }
            else if (t < landAt) // in the air: up and down, stretched on the way up
            {
                float air = (t - crouchEnd) / (landAt - crouchEnd);
                rise = hopHeight * 4f * air * (1f - air);
                stretch = Mathf.Lerp(-hopSquash, hopSquash * 0.6f * (1f - air), Mathf.Clamp01(air / 0.15f)); // springs out of the crouch
            }
            else // land: squash, then back to normal
            {
                float land = (t - landAt) / (1f - landAt);
                stretch = -hopSquash * Mathf.Sin(land * Mathf.PI) * (1f - 0.5f * land);
            }
        }

        // Play mode: game time. Outside it, the clock (game time does not move there).
        private static float Now => Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

        private bool ShouldMove
        {
            get
            {
                if (Application.isPlaying)
                {
                    return true;
                }
#if UNITY_EDITOR
                if (!previewInEditor)
                {
                    return false;
                }
                // A prefab copy in a scene: moving it would record overrides on it. Preview it in the prefab instead.
                return PrefabStageUtility.GetPrefabStage(gameObject) != null || !PrefabUtility.IsPartOfPrefabInstance(this);
#else
                return false;
#endif
            }
        }

        private void LateUpdate()
        {
            Remove();
            if (!ShouldMove)
            {
                return;
            }

            if (rect == null)
            {
                Awake();
            }

            float time = Now - startTime;
            float height = rect != null ? rect.rect.height : 1f;

            float rise = floatHeight > 0f ? Wave(time, floatPeriod, floatPhase) * floatHeight * height : 0f;
            float drift = driftWidth > 0f ? Wave(time, driftPeriod, driftPhase) * driftWidth * height : 0f;
            float breath = breatheAmount > 0f ? (Wave(time, breathePeriod, breathePhase) * 0.5f + 0.5f) * breatheAmount : 0f;
            float angle = swayAngle > 0f ? Wave(time, swayPeriod, swayPhase) * swayAngle : 0f;

            HopNow(out float hopRise, out float hopStretch);
            rise += hopRise * height;
            float tall = breath + hopStretch;
            Vector2 scale = new(1f - tall * 0.5f, 1f + tall);

            // Keep the feet where they are: where they sit from this object's pivot, before and after the breath and sway.
            Vector2 foot = FootFromPivot(height);
            Vector2 moved = Rotate(Vector2.Scale(foot, scale), angle);
            Vector3 baseScale = transform.localScale;
            Vector2 keepFeet = Vector2.Scale(foot - moved, baseScale);

            addedPosition = new Vector3(keepFeet.x + drift * baseScale.x, keepFeet.y + rise * baseScale.y, 0f);
            addedAngle = angle;
            addedScale = scale;

            transform.localPosition += addedPosition;
            transform.localRotation *= Quaternion.Euler(0f, 0f, addedAngle);
            transform.localScale = new Vector3(baseScale.x * addedScale.x, baseScale.y * addedScale.y, baseScale.z);
        }

#if UNITY_EDITOR
        // Outside Play mode Unity only updates when something changes: ask for a frame each tick while previewing.
        private void KeepEditorPlaying()
        {
            if (!Application.isPlaying && previewInEditor && this != null && isActiveAndEnabled)
            {
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }

        private void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (this != null && gameObject.scene == scene)
            {
                Remove(); // never save the movement; it carries on next frame
            }
        }

        private void OnPrefabSaving(GameObject prefabRoot)
        {
            if (this != null && transform.IsChildOf(prefabRoot.transform))
            {
                Remove();
            }
        }

        // Turning the preview off (or changing a number) puts it back still until the next frame.
        private void OnValidate()
        {
            if (!Application.isPlaying && !previewInEditor)
            {
                EditorApplication.delayCall += () => { if (this != null) { Remove(); } };
            }
        }
#endif

        // Takes off what was added last frame, leaving the object as everything else left it.
        private void Remove()
        {
            if (addedPosition == Vector3.zero && addedAngle == 0f && addedScale == Vector2.one)
            {
                return; // nothing added: leave the object untouched (so a still scene never shows as changed)
            }

            transform.localPosition -= addedPosition;
            if (addedAngle != 0f)
            {
                transform.localRotation *= Quaternion.Euler(0f, 0f, -addedAngle);
            }

            Vector3 s = transform.localScale;
            transform.localScale = new Vector3(s.x / addedScale.x, s.y / addedScale.y, s.z);

            addedPosition = Vector3.zero;
            addedAngle = 0f;
            addedScale = Vector2.one;
        }

        // The feet, in this object's own units, measured from its pivot.
        private Vector2 FootFromPivot(float height)
        {
            if (feet != null && feet != transform)
            {
                return transform.InverseTransformPoint(feet.position);
            }

            float pivotY = rect != null ? rect.pivot.y : 0.5f;
            return new Vector2(0f, -pivotY * height);
        }

        private static float Wave(float time, float period, float phase) =>
            Mathf.Sin((time / period + phase) * Mathf.PI * 2f);

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
