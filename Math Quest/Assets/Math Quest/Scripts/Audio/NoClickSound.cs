using UnityEngine;

namespace MathQuest.Audio
{
    /// <summary>Put it on a Button that should not play the usual click (for example one with its own sound).</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Math Quest/Audio/No Click Sound")]
    public sealed class NoClickSound : MonoBehaviour
    {
    }
}
