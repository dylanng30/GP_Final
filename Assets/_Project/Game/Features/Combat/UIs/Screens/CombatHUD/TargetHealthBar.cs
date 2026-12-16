using System.Linq;
using Dylanng;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.Monster;
using Game.UIs.Hud;
using TMPro;
using UnityEngine;

namespace Game.UIs.Screens.CombatHUD
{
    /// <summary>Thanh máu ở đỉnh màn hình của mục tiêu hero đang nhắm, kèm tên và các trạng thái. Ẩn khi không có mục tiêu.</summary>
    public class TargetHealthBar : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private HudBar bar;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text statusText;

        private HeroInstance _hero;
        private PlayerTargetingSystem _targeting;
        private ITargetable _target;

        private void OnEnable()
        {
            _target = null;
            content.SetActive(false);
        }

        private void LateUpdate()
        {
            ITargetable target = FindTarget();
            if (target != _target)
            {
                _target = target;
                content.SetActive(target != null);
                if (target != null) nameText.text = GetDisplayName(target);
            }
            if (target == null) return;

            bar.SetValue(target.Health.Current, target.Health.Max);

            string lockMark = _targeting.IsHardLocked ? "[Khóa]  " : string.Empty;
            statusText.text = lockMark + string.Join("  •  ", target.Status.Set.Active.Select(status => status.Definition.DisplayName));
        }

        private ITargetable FindTarget()
        {
            HeroInstance hero = ServiceLocator.Get<PartyCombatManager>()?.GetActiveHero();
            if (hero != _hero)
            {
                _hero = hero;
                _targeting = hero != null ? hero.GetComponent<PlayerTargetingSystem>() : null;
            }

            ITargetable target = _targeting != null ? _targeting.CurrentTarget : null;

            // ITargetable là interface nên phải hỏi qua Unity object để biết mục tiêu đã bị hủy.
            bool isAlive = target is Object unityObject && unityObject != null && !target.IsDead;
            return isAlive ? target : null;
        }

        private static string GetDisplayName(ITargetable target)
        {
            return target.Transform.TryGetComponent<MonsterInstance>(out var monster) && !string.IsNullOrEmpty(monster.DisplayName)
                ? monster.DisplayName
                : target.Transform.name;
        }
    }
}
