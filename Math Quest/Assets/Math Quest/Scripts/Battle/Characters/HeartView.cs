using System.Collections;
using MathQuest.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Characters
{
    /// <summary>
    /// One heart on the HealthHearts prefab. "Filled" shows the Heart Fill child; the dark Heart BG behind it always
    /// stays, so a lost heart reads as an empty slot.
    ///
    /// The polish, all driven by CharacterAssetConfig:
    /// - Appear: pops in with a little overshoot (the row pops in one heart after another).
    /// - Lose: the fill flashes white and swells, then spins away to nothing while the heart shakes.
    ///   The last heart of a fight breaks harder.
    /// - Bump: the hearts still standing flinch when a neighbour is lost.
    /// - Critical: the last heart left beats (lub-dub), glows on each beat and trembles.
    ///
    /// Only scale, rotation and the children's offsets are animated, so the Grid Layout keeps placing the hearts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeartView : MonoBehaviour
    {
        [Tooltip("The Heart Fill child. Turned off when this heart is lost.")]
        [SerializeField] private GameObject fill;

        [Header("Appear")]
        [SerializeField, Min(0.01f)] private float appearDuration = 0.35f;

        [Header("Lose")]
        [SerializeField, Min(0.01f)] private float loseDuration = 0.45f;
        [Tooltip("How far the heart shakes when it is lost, in UI units.")]
        [SerializeField, Min(0f)] private float loseShake = 6f;
        [Tooltip("The last heart of a fight shakes this many times harder.")]
        [SerializeField, Min(1f)] private float finalHeartMultiplier = 1.8f;

        [Header("Critical (last heart left)")]
        [Tooltip("Seconds between heartbeats.")]
        [SerializeField, Min(0.2f)] private float beatInterval = 0.9f;
        [Tooltip("How big the heart gets on a beat.")]
        [SerializeField, Min(1f)] private float beatScale = 1.22f;
        [Tooltip("How much the fill brightens toward white on a beat (0 none, 1 white).")]
        [SerializeField, Range(0f, 1f)] private float beatGlow = 0.35f;
        [Tooltip("How far it trembles all the time, in UI units.")]
        [SerializeField, Min(0f)] private float tremble = 1.5f;

        private Image fillImage;
        private Color fillColor;
        private RectTransform[] children;
        private Vector2[] childHomes;

        // The one-shot animation (appear, lose, bump) and the ongoing heartbeat, combined in LateUpdate.
        private Vector3 shotScale = Vector3.one;
        private float shotAngle;
        private Vector2 shotOffset;
        private Coroutine shot;

        private bool critical;
        private float beatClock;
        private bool beatSound;
        private bool initialized;

        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            if (fill != null && fill.TryGetComponent(out fillImage))
            {
                fillColor = fillImage.color;
            }

            children = new RectTransform[transform.childCount];
            childHomes = new Vector2[children.Length];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = transform.GetChild(i) as RectTransform;
                if (children[i] != null)
                {
                    childHomes[i] = children[i].anchoredPosition;
                }
            }
        }

        private void OnDisable()
        {
            shot = null;
            ResetFill();
            shotScale = Vector3.one;
            shotAngle = 0f;
            shotOffset = Vector2.zero;
            ApplyPose(Vector3.one, 0f, Vector2.zero);
        }

        public bool IsFilled => fill != null && fill.activeSelf;

        /// <summary>Shows or hides the fill at once, with no animation.</summary>
        public void SetFilled(bool filled)
        {
            Initialize();
            StopShot();
            ResetFill();
            if (fill != null)
            {
                fill.SetActive(filled);
            }

            if (!filled)
            {
                SetCritical(false);
            }
        }

        /// <summary>Loses the heart with the flash, swell and spin-away. Final: the fight's last heart, a harder break.</summary>
        public void Lose(bool final)
        {
            Initialize();
            SetCritical(false);
            if (!IsFilled || !isActiveAndEnabled)
            {
                SetFilled(false);
                return;
            }

            Play(LoseRoutine(final ? finalHeartMultiplier : 1f));
        }

        /// <summary>Pops the heart in after the delay. It stays hidden until then.</summary>
        public void Appear(float delay)
        {
            Initialize();
            if (!isActiveAndEnabled)
            {
                return;
            }

            shotScale = Vector3.zero;
            Play(AppearRoutine(delay));
        }

        /// <summary>A small flinch, for when a neighbouring heart is lost.</summary>
        public void Bump(float delay)
        {
            Initialize();
            if (isActiveAndEnabled && shot == null)
            {
                Play(BumpRoutine(delay));
            }
        }

        /// <summary>On: beats and trembles (the last heart left). With Sound, each beat also plays the heartbeat sound.</summary>
        public void SetCritical(bool on, bool withSound = false)
        {
            beatSound = withSound;
            if (critical == on)
            {
                return;
            }

            critical = on;
            beatClock = beatInterval * 0.5f; // first beat comes quickly, so the change is noticed
            if (!on && fillImage != null && shot == null)
            {
                fillImage.color = fillColor;
            }
        }

        private void LateUpdate()
        {
            float beat = 0f;
            Vector2 jitter = Vector2.zero;

            if (critical && IsFilled)
            {
                beatClock += Time.deltaTime;
                if (beatClock >= beatInterval)
                {
                    beatClock -= beatInterval;
                    if (beatSound)
                    {
                        AudioManager.HeartbeatPulse(); // its thumps are placed on the lub and dub below
                    }
                }

                beat = Heartbeat(beatClock);
                jitter = Random.insideUnitCircle * tremble;

                if (fillImage != null && shot == null)
                {
                    fillImage.color = Color.Lerp(fillColor, Color.white, beat * beatGlow);
                }
            }

            Vector3 scale = shotScale * Mathf.Lerp(1f, beatScale, beat);
            ApplyPose(scale, shotAngle, shotOffset + jitter);
        }

        // A "lub-dub": a strong beat, then a softer one right after, then rest. 0..1.
        private static float Heartbeat(float t)
        {
            float lub = Pulse(t, 0f, 0.14f);
            float dub = Pulse(t, 0.2f, 0.14f) * 0.6f;
            return Mathf.Max(lub, dub);
        }

        private static float Pulse(float t, float start, float length)
        {
            float k = (t - start) / length;
            return k < 0f || k > 1f ? 0f : Mathf.Sin(k * Mathf.PI);
        }

        private void ApplyPose(Vector3 scale, float angle, Vector2 offset)
        {
            transform.localScale = scale;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);

            if (children == null)
            {
                return;
            }

            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null)
                {
                    children[i].anchoredPosition = childHomes[i] + offset;
                }
            }
        }

        private IEnumerator AppearRoutine(float delay)
        {
            shotScale = Vector3.zero;
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            for (float t = 0f; t < appearDuration; t += Time.deltaTime)
            {
                float k = t / appearDuration;
                shotScale = Vector3.one * EaseOutBack(k);
                shotAngle = (1f - k) * -20f;
                yield return null;
            }

            EndShot();
        }

        private IEnumerator LoseRoutine(float power)
        {
            Transform fillTransform = fill.transform;

            // 1. Flash white and swell.
            const float flash = 0.09f;
            for (float t = 0f; t < flash; t += Time.deltaTime)
            {
                float k = t / flash;
                if (fillImage != null)
                {
                    fillImage.color = Color.Lerp(fillColor, Color.white, k);
                }

                fillTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.35f, k);
                shotScale = Vector3.one * Mathf.Lerp(1f, 1.15f, k);
                yield return null;
            }

            // 2. Spin away to nothing while the heart shakes and settles back.
            float rest = Mathf.Max(0.01f, loseDuration - flash);
            for (float t = 0f; t < rest; t += Time.deltaTime)
            {
                float k = t / rest;
                float fade = 1f - k;

                if (fillImage != null)
                {
                    Color c = Color.Lerp(Color.white, fillColor, Mathf.Clamp01(k * 3f));
                    c.a = fillColor.a * fade;
                    fillImage.color = c;
                }

                fillTransform.localScale = Vector3.one * Mathf.Lerp(1.35f, 0f, EaseInBack(k));
                fillTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -35f, k));

                shotOffset = Random.insideUnitCircle * loseShake * power * fade;
                shotAngle = Mathf.Sin(k * Mathf.PI * 6f) * 10f * power * fade;
                shotScale = Vector3.one * Mathf.Lerp(1.15f, 1f, k);
                yield return null;
            }

            fill.SetActive(false);
            ResetFill();
            EndShot();
        }

        private IEnumerator BumpRoutine(float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            const float length = 0.22f;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                float k = t / length;
                shotScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI) * 0.12f);
                shotAngle = Mathf.Sin(k * Mathf.PI * 2f) * 6f * (1f - k);
                yield return null;
            }

            EndShot();
        }

        private void Play(IEnumerator routine)
        {
            StopShot();
            shot = StartCoroutine(routine);
        }

        private void StopShot()
        {
            if (shot != null)
            {
                StopCoroutine(shot);
            }

            shot = null;
            shotScale = Vector3.one;
            shotAngle = 0f;
            shotOffset = Vector2.zero;
        }

        private void EndShot()
        {
            shot = null;
            shotScale = Vector3.one;
            shotAngle = 0f;
            shotOffset = Vector2.zero;
        }

        private void ResetFill()
        {
            if (fill == null)
            {
                return;
            }

            fill.transform.localScale = Vector3.one;
            fill.transform.localRotation = Quaternion.identity;
            if (fillImage != null)
            {
                fillImage.color = fillColor;
            }
        }

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private static float EaseInBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return c3 * k * k * k - c1 * k * k;
        }
    }
}
