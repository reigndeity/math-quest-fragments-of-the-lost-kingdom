using UnityEngine;

namespace MathQuest.Battle.Vfx
{
    public class ParticleAnimEvent : MonoBehaviour
    {
        [SerializeField] ParticleSystem particleSystem;

        public void PlayParticle()
        {
            particleSystem.Play();
        }
    }
}
