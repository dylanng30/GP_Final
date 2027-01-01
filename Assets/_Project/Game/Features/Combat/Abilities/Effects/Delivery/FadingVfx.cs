using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Ngừng phát hạt sau một khoảng thời gian để VFX lặp (mưa, lửa trên đất) tan dần thay vì biến mất đột ngột.</summary>
    public sealed class FadingVfx : MonoBehaviour
    {
        private float _stopTime;

        public void StopAfter(float seconds)
        {
            _stopTime = Time.time + Mathf.Max(0f, seconds);
        }

        private void Update()
        {
            if (Time.time < _stopTime) return;

            foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
            foreach (GroundSurfaceVisual surface in GetComponentsInChildren<GroundSurfaceVisual>()) surface.FadeOut();
            foreach (CloudPuffVisual cloud in GetComponentsInChildren<CloudPuffVisual>()) cloud.FadeOut();
            enabled = false;
        }
    }
}
