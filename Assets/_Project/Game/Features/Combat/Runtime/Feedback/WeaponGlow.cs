using System.Collections.Generic;
using UnityEngine;

namespace Game.Combat.Feedback
{
    /// <summary>Thêm một material phát sáng lên các mesh vũ khí rồi gỡ ra khi hết giờ.</summary>
    [DisallowMultipleComponent]
    public sealed class WeaponGlow : MonoBehaviour
    {
        private readonly List<Renderer> _glowing = new List<Renderer>();
        private Material _material;
        private float _endTime;

        public void Play(List<Renderer> blades, Material material, float duration)
        {
            Clear();
            _material = material;
            _endTime = Time.time + duration;
            enabled = true;

            foreach (Renderer blade in blades)
            {
                var materials = new List<Material>(blade.sharedMaterials) { material };
                blade.sharedMaterials = materials.ToArray();
                _glowing.Add(blade);
            }
        }

        private void Update()
        {
            if (Time.time < _endTime) return;

            Clear();
            enabled = false;
        }

        private void OnDestroy() => Clear();

        private void Clear()
        {
            foreach (Renderer blade in _glowing)
            {
                if (blade == null) continue;

                var materials = new List<Material>(blade.sharedMaterials);
                materials.Remove(_material);
                blade.sharedMaterials = materials.ToArray();
            }
            _glowing.Clear();
        }
    }
}
