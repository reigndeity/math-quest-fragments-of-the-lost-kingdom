using System;
using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    /// <summary>When in a skill a step happens.</summary>
    public enum VfxTrigger
    {
        Start = 0,
        Impact = 1,
        End = 2
    }

    /// <summary>What a step does.</summary>
    public enum VfxStepKind
    {
        Spawn = 0,
        CameraShake = 1
    }

    /// <summary>Which character a step works with.</summary>
    public enum VfxPosition
    {
        Caster = 0,
        Target = 1
    }

    public enum VfxRotationMode
    {
        Prefab = 0,
        Custom = 1
    }

    public enum VfxScaleMode
    {
        Prefab = 0,
        Multiply = 1,
        Custom = 2
    }

    /// <summary>Marks a string field as the id of a VfxResource. The inspector shows a dropdown of all of them.</summary>
    public sealed class VfxIdAttribute : PropertyAttribute
    {
    }

    /// <summary>One thing a VFX does: spawn an effect at a character, or shake the screen.</summary>
    [Serializable]
    public sealed class VfxStep
    {
        [Tooltip("Spawn an effect, or shake the battle scene.")]
        public VfxStepKind kind = VfxStepKind.Spawn;

        [Tooltip("When this step happens during the skill.")]
        public VfxTrigger trigger = VfxTrigger.Start;

        [Tooltip("Seconds to wait after the trigger before spawning.")]
        [Min(0f)] public float delay;

        [Tooltip("The effect to spawn, for example a Pixel Arsenal prefab or one of yours.")]
        public GameObject prefab;

        [Tooltip("Which character the effect appears at.")]
        public VfxPosition position = VfxPosition.Caster;

        [Tooltip("Which point on that character: Root, Center or Top.")]
        public VfxAnchorPoint anchor = VfxAnchorPoint.Center;

        [Tooltip("Moves the effect away from its anchor, in world units (the Canvas is small in the world, so use small numbers).")]
        public Vector3 offset;

        public VfxRotationMode rotationMode = VfxRotationMode.Prefab;
        public Vector3 rotation;

        public VfxScaleMode scaleMode = VfxScaleMode.Prefab;
        [Min(0.01f)] public float scale = 1f;
        public Vector3 customScale = Vector3.one;

        [Tooltip("On: the effect follows the character it appears at while it plays.")]
        public bool parentToAnchor;

        [Tooltip("On: the effect flies from where it spawns to the point below, like a projectile.")]
        public bool travel;

        public VfxPosition travelTo = VfxPosition.Target;
        public VfxAnchorPoint travelAnchor = VfxAnchorPoint.Center;

        [Tooltip("Seconds the flight takes. Set the VFX's Impact Delay to match so the hit lands on arrival.")]
        [Min(0.01f)] public float travelDuration = 0.4f;

        [Tooltip("On: the effect turns to point the way it is flying, like a rocket.")]
        public bool faceTravelDirection;

        [Tooltip("On: when the effect arrives it stops.")]
        public bool finishOnArrival;

        [Tooltip("Seconds after which the effect is removed.")]
        [Min(0.1f)] public float lifetime = 2f;

        [Tooltip("Drawing order. It must be higher than the Canvas's Sorting Order so the effect shows in front of the characters.")]
        public int sortingOrder = 100;

        // camera shake (only used when Kind is Camera Shake)

        [Tooltip("How long the shake lasts, in seconds.")]
        [Min(0.05f)] public float shakeDuration = 0.3f;

        [Tooltip("How far the scene moves at the strongest point, in canvas units (pixels at the reference size).")]
        [Min(0f)] public float shakeStrength = 20f;

        [Tooltip("How many times a second the shake jumps to a new spot.")]
        [Min(1f)] public float shakeFrequency = 30f;

        [Tooltip("Strength over the shake's length: left is the start, right is the end, height is how strong (1 = full Strength).")]
        public AnimationCurve shakeCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [Tooltip("On: the phone also vibrates for the length of the shake, following the same Strength over time curve.")]
        public bool vibrate = true;

        [Tooltip("How strong the vibration is at the shake's strongest point: 0 is none, 1 is the most the phone can do.")]
        [Range(0f, 1f)] public float vibrationStrength = 0.8f;
    }

    [CreateAssetMenu(
        fileName = "VFX_New",
        menuName = "Math Quest/VFX Resource")]
    public sealed class VfxResource : ScriptableObject
    {
        [Tooltip("The name skills use to refer to this VFX.")]
        public string id;

        [Tooltip("Seconds from the skill starting until the hit lands.")]
        [Min(0f)] public float impactDelay = 0.4f;

        [Tooltip("Seconds after the hit before the End steps play and the reply starts.")]
        [Min(0f)] public float replyDelay = 0.6f;

        public List<VfxStep> steps = new();

        public string Id => string.IsNullOrWhiteSpace(id) ? name : id;
    }
}
