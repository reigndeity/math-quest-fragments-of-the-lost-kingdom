using System.Collections;
using MathQuest.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Characters
{
    /// <summary>The Healthbar prefab: health as one strip, the heart icon first and the bar after it.</summary>
    [DisallowMultipleComponent]
    public sealed class HealthBarView : MonoBehaviour
    {
        [Header("Bar")]
        [SerializeField] private Image barFill;
        [SerializeField] private Image barDelayFill;

        [Header("Heart icon")]
        [Tooltip("HeartICon: punches on a hit and beats when one hit is left.")]
        [SerializeField] private RectTransform heartIcon;
        [SerializeField] private Image iconFill;
        [SerializeField] private Image iconDelayFill;

        [Header("Strip")]
        [Tooltip("How much of the health the heart holds, 0 to 1.")]
        [SerializeField, Range(-1f, 1f)] private float heartShare = -1f;

        [Header("Delay fill")]
        [Tooltip("Seconds the orange part waits before draining.")]
        [SerializeField, Min(0f)] private float delayHold = 0.35f;
        [Tooltip("Seconds the orange part takes to drain.")]
        [SerializeField, Min(0.01f)] private float delayDrain = 0.45f;
        [Tooltip("Seconds the red part takes to reach the new health (0 snaps).")]
        [SerializeField, Min(0f)] private float fillTime = 0.08f;

        [Header("Hit")]
        [Tooltip("How far the bar shakes on a hit, in UI units.")]
        [SerializeField, Min(0f)] private float hitShake = 6f;
        [SerializeField, Min(0.01f)] private float hitDuration = 0.4f;
        [Tooltip("The last hit of a fight shakes this many times harder.")]
        [SerializeField, Min(1f)] private float finalHitMultiplier = 1.8f;

        [Header("Critical (one hit left)")]
        [SerializeField, Min(0.2f)] private float beatInterval = 0.9f;
        [SerializeField, Min(1f)] private float beatScale = 1.22f;
        [Tooltip("How much the fills brighten toward white on a beat (0 none, 1 white).")]
        [SerializeField, Range(0f, 1f)] private float beatGlow = 0.35f;
        [Tooltip("How far it trembles all the time, in UI units.")]
        [SerializeField, Min(0f)] private float tremble = 1.5f;

        [Header("Appear")]
        [SerializeField, Min(0.01f)] private float appearDuration = 0.45f;

        private float shown = 1f;
        private float delayed = 1f;
        private float target = 1f;
        private float delayWait;
        private float fillVelocity;

        private bool critical;
        private float beatClock;
        private bool beatSound;
        private float shakeTime;
        private float shakePower;
        private float punch;
        private float appearScale = 1f;

        private Color barColor, iconColor;
        private RectTransform[] children;
        private Vector2[] childHomes;
        private bool initialized;
        private Coroutine appear;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            if (barFill != null)
            {
                barColor = barFill.color;
            }

            if (iconFill != null)
            {
                iconColor = iconFill.color;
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
            appear = null;
            appearScale = 1f;
            shakeTime = 0f;
            punch = 0f;
            ApplyPose(Vector2.zero, 1f);
        }

        /// <summary>Shows this health at once (a new fight, or a refill), with no animation.</summary>
        public void SetHealth(int health, int max)
        {
            Initialize();
            shown = delayed = target = Fraction(health, max);
            delayWait = 0f;
            fillVelocity = 0f;
            ApplyFills();
        }

        /// <summary>Health went down: the red part drops, the orange part follows after a moment, and the bar shakes.</summary>
        public void Damage(int health, int max)
        {
            Initialize();
            target = Fraction(health, max);
            delayWait = delayHold;

            shakeTime = hitDuration;
            shakePower = health <= 0 ? finalHitMultiplier : 1f;
            punch = 1f;
        }

        /// <summary>On: the heart beats and glows and the bar trembles (one hit left).</summary>
        public void SetCritical(bool on, bool withSound = false)
        {
            beatSound = withSound;
            if (critical == on)
            {
                return;
            }

            critical = on;
            beatClock = beatInterval * 0.5f; // the first beat comes quickly, so the change is noticed
        }

        /// <summary>Pops the bar in and sweeps its fill up to the current health.</summary>
        public void Appear()
        {
            Initialize();
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (appear != null)
            {
                StopCoroutine(appear);
            }

            appear = StartCoroutine(AppearRoutine());
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Red: quickly to the target. Orange: waits, then drains after it (and jumps up with a refill).
            shown = fillTime > 0f ? Mathf.SmoothDamp(shown, target, ref fillVelocity, fillTime, Mathf.Infinity, dt) : target;
            if (target >= delayed)
            {
                delayed = target;
            }
            else if (delayWait > 0f)
            {
                delayWait -= dt;
            }
            else
            {
                delayed = Mathf.MoveTowards(delayed, target, dt / delayDrain);
            }

            ApplyFills();
            ApplyEffects(dt);
        }

        private void ApplyFills()
        {
            float share = HeartShare();
            SetStrip(iconFill, barFill, shown, share);
            SetStrip(iconDelayFill, barDelayFill, Mathf.Max(delayed, shown), share);
        }

        private static void SetStrip(Image icon, Image bar, float amount, float share)
        {
            if (icon != null)
            {
                icon.fillAmount = share > 0f ? Mathf.Clamp01(amount / share) : (amount > 0f ? 1f : 0f);
            }

            if (bar != null)
            {
                bar.fillAmount = share < 1f ? Mathf.Clamp01((amount - share) / (1f - share)) : 0f;
            }
        }

        private float HeartShare()
        {
            if (heartShare >= 0f)
            {
                return heartShare;
            }

            float icon = heartIcon != null ? heartIcon.rect.width : 0f;
            float bar = barFill != null ? barFill.rectTransform.rect.width : 0f;
            return icon + bar > 0f ? icon / (icon + bar) : 0f;
        }

        private void ApplyEffects(float dt)
        {
            Vector2 offset = Vector2.zero;
            float beat = 0f;

            if (shakeTime > 0f)
            {
                shakeTime -= dt;
                float k = Mathf.Clamp01(shakeTime / hitDuration);
                offset += Random.insideUnitCircle * hitShake * shakePower * k;
            }

            punch = Mathf.MoveTowards(punch, 0f, dt / 0.25f);

            if (critical && target > 0f)
            {
                beatClock += dt;
                if (beatClock >= beatInterval)
                {
                    beatClock -= beatInterval;
                    if (beatSound)
                    {
                        AudioManager.HeartbeatPulse(); // its thumps are placed on the lub and dub below
                    }
                }
                beat = Heartbeat(beatClock);
                offset += Random.insideUnitCircle * tremble;
            }

            if (barFill != null)
            {
                barFill.color = Color.Lerp(barColor, Color.white, beat * beatGlow);
            }

            if (iconFill != null)
            {
                iconFill.color = Color.Lerp(iconColor, Color.white, beat * beatGlow);
            }

            float heartScale = Mathf.Lerp(1f, beatScale, beat) * (1f + Mathf.Sin(punch * Mathf.PI) * 0.25f);
            ApplyPose(offset, heartScale);
        }

        private void ApplyPose(Vector2 offset, float heartScale)
        {
            if (children != null)
            {
                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i] != null)
                    {
                        children[i].anchoredPosition = childHomes[i] + offset;
                    }
                }
            }

            if (heartIcon != null)
            {
                heartIcon.localScale = Vector3.one * heartScale;
            }

            transform.localScale = new Vector3(appearScale, appearScale, 1f);
        }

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

        private IEnumerator AppearRoutine()
        {
            float full = target;
            shown = delayed = 0f;

            for (float t = 0f; t < appearDuration; t += Time.deltaTime)
            {
                float k = t / appearDuration;
                appearScale = EaseOutBack(Mathf.Clamp01(k * 1.6f));
                target = Mathf.Lerp(0f, full, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }

            appearScale = 1f;
            target = full;
            appear = null;
        }

        private static float Fraction(int health, int max) => max > 0 ? Mathf.Clamp01((float)health / max) : 0f;

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
