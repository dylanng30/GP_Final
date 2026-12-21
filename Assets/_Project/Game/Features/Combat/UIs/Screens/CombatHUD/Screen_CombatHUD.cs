using Dylanng;
using Game.Events;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.CombatHUD
{
    /// <summary>Phần HUD chỉ có khi chiến đấu: khóa mục tiêu, tập hợp và máu mục tiêu. Phần chung nằm ở GameplayHud.</summary>
    public class Screen_CombatHUD : UIScreen
    {
        [Header("--- MANUAL ACTION BUTTONS ---")]
        [SerializeField] private GameObject actionButtonsContainer;
        [SerializeField] private Button lockOnBtn;
        [SerializeField] private Button regroupBtn;

        private PartyCombatManager _partyCombatManager;
        private PartyCombatManager PartyCombatManager => _partyCombatManager ??= ServiceLocator.Get<PartyCombatManager>();

        public override void Initialize()
        {
            base.Initialize();
            gameObject.AddComponent<CombatCrosshair>();

            lockOnBtn.onClick.AddListener(OnLockOnClicked);
            regroupBtn.onClick.AddListener(OnRegroupClicked);
        }

        public override void Show()
        {
            base.Show();
            EventBus.Subscribe<ToggleFollowModeEvent>(OnToggleFollowMode);

            // Auto có thể đã đổi trong lúc HUD này đang ẩn.
            ShowActionButtons(PartyCombatManager == null || !PartyCombatManager.IsFollowModeEnabled);
        }

        public override void Hide()
        {
            base.Hide();
            EventBus.Unsubscribe<ToggleFollowModeEvent>(OnToggleFollowMode);
        }

        private void ShowActionButtons(bool isShown) => actionButtonsContainer.SetActive(isShown);

        private void OnToggleFollowMode(ToggleFollowModeEvent evt) => ShowActionButtons(!evt.IsFollowModeEnabled);

        private void OnLockOnClicked()
        {
            HeroInstance hero = PartyCombatManager?.GetActiveHero();
            if (hero != null && hero.TryGetComponent<PlayerTargetingSystem>(out var targeting)) targeting.ToggleHardLock();
        }

        private void OnRegroupClicked()
        {
            PartyCombatManager?.RegroupFollowers();
        }
    }
}
