using Dylanng;
using Game.Combat.Abilities.Events;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>VFX tụ lực: ngừng phát hạt và tự hủy khi người thi triển bị ngắt skill hoặc chết giữa chừng.</summary>
    public sealed class InterruptibleVfx : MonoBehaviour
    {
        private const float FadeDuration = 0.4f;

        private GameObject _caster;

        public void Bind(GameObject caster) => _caster = caster;

        private void OnEnable() => EventBus.Subscribe<AbilityCastInterruptedEvent>(OnInterrupted);

        private void OnDisable() => EventBus.Unsubscribe<AbilityCastInterruptedEvent>(OnInterrupted);

        private void OnInterrupted(AbilityCastInterruptedEvent evt)
        {
            if (evt.Caster != _caster) return;

            foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            Destroy(gameObject, FadeDuration);
        }
    }
}
