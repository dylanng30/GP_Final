using Dylanng;
using Game.Combat;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Hud
{
    /// <summary>Vòng sáng quanh nút biến hình, vơi dần theo thời gian còn lại của dạng lớn. Ẩn khi đang ở dạng thường.</summary>
    public sealed class TransformButtonState : MonoBehaviour
    {
        [SerializeField] private Image timerRing;

        private HeroInstance _hero;
        private HeroFormSwitcher _form;

        private void Update()
        {
            HeroInstance active = ServiceLocator.Get<PartyCombatManager>()?.GetActiveHero();
            if (active != _hero)
            {
                _hero = active;
                _form = active != null ? active.GetComponent<HeroFormSwitcher>() : null;
            }

            float remaining = _form != null ? _form.RemainingRatio : 0f;
            timerRing.enabled = remaining > 0f;
            timerRing.fillAmount = remaining;
        }
    }
}
