using Dylanng;
using System;
using Game.Combat;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Combat.Abilities.Effects
{
    /// <summary>Hiển thị một VFX tại vị trí chỉ định, tự hủy sau Lifetime.</summary>
    [Serializable]
    public class VfxCueEffect : IAbilityEffect
    {
        public GameObject Prefab;
        public EffectOrigin Origin = EffectOrigin.Point;
        public Vector3 Offset;
        public float Scale = 1f;
        public float Lifetime = 2f;
        [Tooltip("Ngừng phát hạt trước khi hết Lifetime chừng này giây để VFX lặp tan dần. 0 là tắt")]
        public float FadeOut = 0f;
        [Tooltip("Gắn VFX vào người thi triển để đi theo")]
        public bool FollowCaster = false;
        [Tooltip("Hạ VFX xuống mặt đất bên dưới vị trí (vòng sóng xung kích, vết cháy)")]
        public bool SnapToGround = false;
        [Tooltip("Dời theo hướng ra đòn: x sang phải, y lên, z ra trước. Offset ở trên dời theo trục thế giới")]
        public Vector3 LocalOffset;
        [Tooltip("Tên xương của người thi triển (nắm đấm, vũ khí). Có thì đặt VFX tại xương thay cho Origin")]
        public string AttachPoint = "";
        [Tooltip("Gắn VFX vào xương AttachPoint, LocalOffset khi đó tính theo trục của xương")]
        public bool FollowAttachPoint = false;
        [Tooltip("Nhân thêm góc xoay có sẵn của prefab. Bật cho prefab đã xoay sẵn để nằm trên mặt đất")]
        public bool KeepPrefabRotation = false;
        [Tooltip("Xoay thêm (độ) theo hướng ra đòn, ví dụ nghiêng vệt chém quanh trục z")]
        public Vector3 RotationOffset;
        [Tooltip("Tắt sớm nếu skill bị ngắt trước khi kích hoạt. Dùng cho VFX tụ lực")]
        public bool StopWhenInterrupted = false;
        [Tooltip("Tắt tiếng có sẵn trong prefab, bật khi skill đã có key âm thanh riêng")]
        public bool MuteBuiltInAudio = false;

        private const float GroundProbeUp = 2f;
        private const float GroundProbeDistance = 8f;

        public void Execute(in AbilityContext context)
        {
            if (Prefab == null || context.Caster == null) return;

            Transform bone = ResolveBone(context.Caster);
            if (bone != null && FollowAttachPoint)
            {
                Present(VfxSpawner.Spawn(Prefab, bone.TransformPoint(LocalOffset), bone.rotation, bone), context.Caster);
                return;
            }

            Quaternion rotation = Quaternion.LookRotation(context.Direction);
            Vector3 position = (bone != null ? bone.position : ResolvePosition(context)) + rotation * LocalOffset;
            if (SnapToGround) position = FindGround(position);
            position += Offset;
            rotation *= Quaternion.Euler(RotationOffset);
            if (KeepPrefabRotation) rotation *= Prefab.transform.rotation;
            Transform parent = FollowCaster ? context.Caster.transform : null;

            Present(VfxSpawner.Spawn(Prefab, position, rotation, parent), context.Caster);
        }

        private void Present(GameObject vfx, GameObject caster)
        {
            vfx.transform.localScale *= Scale;
            if (MuteBuiltInAudio) VfxSpawner.MuteBuiltInAudio(vfx);
            if (StopWhenInterrupted) vfx.AddComponent<InterruptibleVfx>().Bind(caster);
            if (FadeOut > 0f) vfx.AddComponent<FadingVfx>().StopAfter(Lifetime - FadeOut);
            Object.Destroy(vfx, Lifetime);
        }

        private Transform ResolveBone(GameObject caster)
        {
            if (string.IsNullOrEmpty(AttachPoint)) return null;
            return caster.TryGetComponent(out Game.Gameplay.Entities.HeroInstance actor) ? actor.GetBone(AttachPoint) : null;
        }

        /// <summary>Điểm mặt đất gần nhất bên dưới, bỏ qua collider của nhân vật.</summary>
        private static Vector3 FindGround(Vector3 position)
        {
            RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * GroundProbeUp, Vector3.down, GroundProbeDistance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = position;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= best || hit.collider.GetComponentInParent<Game.Gameplay.Entities.ITargetable>() != null) continue;
                if (hit.collider is CharacterController) continue;

                best = hit.distance;
                ground = hit.point;
            }
            return ground;
        }

        private Vector3 ResolvePosition(in AbilityContext context)
        {
            switch (Origin)
            {
                case EffectOrigin.Caster: return context.Caster.transform.position;
                case EffectOrigin.Target when context.Target != null: return context.Target.transform.position;
                default: return context.Point;
            }
        }
    }
}
