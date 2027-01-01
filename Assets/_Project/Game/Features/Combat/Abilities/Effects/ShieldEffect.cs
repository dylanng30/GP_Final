using Dylanng;
using System;
using System.Collections;
using Game.Combat;
using Game.Gameplay.Entities;
using UnityEngine;

namespace Game.Combat.Abilities.Effects
{
    [Serializable]
    public class ShieldEffect : IAbilityEffect
    {
        public float ShieldAmount = 100f;
        [Tooltip("Cộng thêm theo tỉ lệ máu tối đa của người nhận khiên, ví dụ 0.1 = 10% HP")]
        public float MaxHealthRatio = 0f;
        public float Duration = 3f;
        public PoolableObject ShieldVFXPrefab;
        public bool ShieldSelf = false;

        [Tooltip("VFX bao quanh người nhận, giữ tới khi lớp khiên này bị đánh vỡ hoặc hết giờ")]
        public GameObject BodyVfxPrefab;
        public Vector3 BodyVfxOffset = Vector3.up;

        public void Execute(in AbilityContext context)
        {
            if (context.Caster == null) return;

            GameObject shieldTarget = ShieldSelf || context.Target == null ? context.Caster : context.Target;
            var targetable = shieldTarget.GetComponentInParent<ITargetable>();
            if (targetable is MonoBehaviour owner && owner.isActiveAndEnabled)
            {
                owner.StartCoroutine(ShieldRoutine(targetable));
            }
        }

        private IEnumerator ShieldRoutine(ITargetable target)
        {
            // Mỗi lần dùng là một lớp khiên riêng, nên cần một source riêng.
            object shieldSource = new object();
            target.Health.Shields.Add(shieldSource, ShieldAmount + MaxHealthRatio * target.Health.Max);

            PoolableObject vfx = SpawnVfx(target.Transform, out string vfxKey);
            GameObject bodyVfx = SpawnBodyVfx(target.Transform);

            float elapsed = 0f;
            while (elapsed < Duration && target.Health.Shields.Contains(shieldSource))
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            target.Health.Shields.RemoveSource(shieldSource);
            VfxSpawner.Release(bodyVfx);

            if (vfx != null)
            {
                vfx.transform.SetParent(null);
                ServiceLocator.Get<PoolManager>()?.Despawn(vfxKey, vfx);
            }
        }

        private GameObject SpawnBodyVfx(Transform target)
        {
            if (BodyVfxPrefab == null) return null;

            GameObject vfx = VfxSpawner.Spawn(BodyVfxPrefab, target.position + BodyVfxOffset, BodyVfxPrefab.transform.rotation, target);
            return vfx;
        }

        private PoolableObject SpawnVfx(Transform target, out string vfxKey)
        {
            vfxKey = null;

            var poolManager = ServiceLocator.Get<PoolManager>();
            if (ShieldVFXPrefab == null || poolManager == null) return null;

            vfxKey = ShieldVFXPrefab.name;
            poolManager.CreatePool(vfxKey, ShieldVFXPrefab, 3);

            var vfx = poolManager.Spawn<PoolableObject>(vfxKey, target.position, Quaternion.identity);
            if (vfx != null)
            {
                vfx.transform.SetParent(target);
                vfx.transform.localPosition = Vector3.up;
            }
            return vfx;
        }
    }
}
