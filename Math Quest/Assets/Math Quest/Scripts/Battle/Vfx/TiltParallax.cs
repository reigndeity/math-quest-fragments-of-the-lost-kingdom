using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MathQuest.Battle.Vfx
{
    /// <summary>
    /// Put on Environement. Tilting the phone slides each background layer by its own amount, far layers a little and
    /// near layers more, so the scene gets depth. It runs the whole battle (dialogue, questions, everything).
    ///
    /// Left/right tilt slides sideways. Tilting the top of the phone toward or away from you slides up and down; how
    /// the player normally holds the phone is learned when the battle starts and slowly follows them after that.
    ///
    /// Which sensor is read, best first: Gravity Sensor (gravity only, smooth), then Accelerometer (also feels hand
    /// shake; Smooth Time hides it). Neither can be switched off by the player the way haptics can.
    ///
    /// The Editor has no tilt sensor, so the layers only move on a phone.
    ///
    /// A sliding layer would show its edges, so with Grow To Hide Edges on, each layer is scaled up evenly until it
    /// reaches past the screen by its largest slide on every side. Tilt never goes past full, so no edge can show.
    /// This assumes each layer's Image fills its rect (Simple, Preserve Aspect off) with a centred pivot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TiltParallax : MonoBehaviour
    {
        [Serializable]
        public sealed class Layer
        {
            public RectTransform target;

            [Tooltip("How far this layer slides sideways at full tilt, in UI units. Far layers small, near layers big. Negative slides the other way.")]
            public float strength = 20f;

            [NonSerialized] public Vector2 home;
            [NonSerialized] public Vector3 baseScale;
            [NonSerialized] public Vector2 baseSize;
        }

        [Tooltip("The layers that move, any order (in Battle: Background-2 16, Foreground 60). A layer left out stays completely still and keeps its size.")]
        [SerializeField] private Layer[] layers = Array.Empty<Layer>();

        [Header("Tilt")]
        [Tooltip("Tilting this many degrees gives the full slide.")]
        [SerializeField, Range(5f, 60f)] private float fullTiltAngle = 20f;
        [Tooltip("Up and down slide as a share of each layer's Strength. 0 turns top/bottom tilt off.")]
        [SerializeField, Range(0f, 1f)] private float verticalAmount = 0.5f;
        [Tooltip("How fast the 'normal' forward/back angle follows the way the player holds the phone, in degrees per second. "
                 + "Keeps the scene centred when they slouch or lie down.")]
        [SerializeField, Min(0f)] private float recentreSpeed = 3f;
        [Tooltip("Seconds the layers take to catch up with the tilt. Higher is floatier and hides hand shake.")]
        [SerializeField, Min(0f)] private float smoothTime = 0.15f;
        [SerializeField] private bool invertSideways;
        [SerializeField] private bool invertUpDown;

        [Header("Setup")]
        [Tooltip("Scales each layer up evenly when the battle starts so its edges never show while it slides.")]
        [SerializeField] private bool growToHideEdges = true;

        private Vector2 tilt;
        private Vector2 tiltVelocity;
        private float neutralPitch;
        private bool hasNeutral;

        private void Awake()
        {
            foreach (Layer layer in layers)
            {
                if (layer?.target == null)
                {
                    continue;
                }

                layer.home = layer.target.anchoredPosition;
                layer.baseScale = layer.target.localScale;
                layer.baseSize = layer.target.rect.size;
            }
        }

        private void OnEnable()
        {
            Enable(GravitySensor.current);
            Enable(Accelerometer.current);
            hasNeutral = false;
        }

        private void OnDisable()
        {
            tilt = Vector2.zero;
            tiltVelocity = Vector2.zero;
            Apply();
        }

        private static void Enable(InputDevice device)
        {
            if (device != null && !device.enabled)
            {
                InputSystem.EnableDevice(device);
            }
        }

        private void Update()
        {
            Vector2 target = Read();
            if (invertSideways)
            {
                target.x = -target.x;
            }

            if (invertUpDown)
            {
                target.y = -target.y;
            }

            tilt = Vector2.SmoothDamp(tilt, target, ref tiltVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            // Smoothing can swing a hair past full tilt after a sharp flick; never let it, or an edge could peek in.
            tilt = new Vector2(Mathf.Clamp(tilt.x, -1f, 1f), Mathf.Clamp(tilt.y, -1f, 1f));
            Apply();
        }

        private void Apply()
        {
            foreach (Layer layer in layers)
            {
                if (layer?.target == null)
                {
                    continue;
                }

                layer.target.anchoredPosition = layer.home + new Vector2(tilt.x, tilt.y * verticalAmount) * layer.strength;

                // Grow evenly (the art keeps its shape) until the layer reaches past its largest slide on every side.
                // Worked out every frame, so changing Strength or Vertical Amount during Play stays covered too.
                float grow = 1f;
                if (growToHideEdges && layer.baseSize.x > 1f && layer.baseSize.y > 1f)
                {
                    float x = Mathf.Abs(layer.strength);
                    float y = x * verticalAmount;
                    grow = Mathf.Max((layer.baseSize.x + x * 2f) / layer.baseSize.x, (layer.baseSize.y + y * 2f) / layer.baseSize.y);
                }

                layer.target.localScale = layer.baseScale * grow;
            }
        }

        /// <summary>X: -1 full left to 1 full right. Y: -1 top tilted away to 1 top tilted toward you.</summary>
        private Vector2 Read()
        {
            return TryReadGravity(out Vector3 gravity) ? FromGravity(gravity) : Vector2.zero;
        }

        // Gravity Sensor first (smooth), then the Accelerometer. False when the phone has neither.
        private static bool TryReadGravity(out Vector3 gravity)
        {
            GravitySensor gravitySensor = GravitySensor.current;
            if (gravitySensor != null && gravitySensor.enabled)
            {
                gravity = gravitySensor.gravity.ReadValue();
                if (gravity.sqrMagnitude > 0.01f)
                {
                    return true;
                }
            }

            Accelerometer accelerometer = Accelerometer.current;
            if (accelerometer != null && accelerometer.enabled)
            {
                gravity = accelerometer.acceleration.ReadValue();
                if (gravity.sqrMagnitude > 0.01f)
                {
                    return true;
                }
            }

            gravity = Vector3.zero;
            return false;
        }

        // Turns the pull of gravity (in the phone's own axes) into left/right and forward/back tilt for the screen.
        private Vector2 FromGravity(Vector3 g)
        {
            g.Normalize(); // sensors report in different units; only the direction matters

            // Gravity along the screen's own right and up, whichever way the phone is turned.
            Vector2 screen = Screen.orientation switch
            {
                ScreenOrientation.PortraitUpsideDown => new Vector2(-g.x, -g.y),
                ScreenOrientation.LandscapeLeft => new Vector2(-g.y, g.x),
                ScreenOrientation.LandscapeRight => new Vector2(g.y, -g.x),
                _ => new Vector2(g.x, g.y)
            };

            float roll = Mathf.Asin(Mathf.Clamp(screen.x, -1f, 1f)) * Mathf.Rad2Deg;

            // 0 = phone held upright, -90 = lying flat facing up.
            float pitch = Mathf.Atan2(g.z, -screen.y) * Mathf.Rad2Deg;
            if (!hasNeutral)
            {
                neutralPitch = pitch;
                hasNeutral = true;
            }
            else
            {
                neutralPitch = Mathf.MoveTowardsAngle(neutralPitch, pitch, recentreSpeed * Time.unscaledDeltaTime);
            }

            float pitchFromNormal = Mathf.DeltaAngle(neutralPitch, pitch);
            return new Vector2(
                Mathf.Clamp(roll / fullTiltAngle, -1f, 1f),
                Mathf.Clamp(-pitchFromNormal / fullTiltAngle, -1f, 1f));
        }
    }
}
