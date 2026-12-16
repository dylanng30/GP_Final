using Dylanng;
using Game.Events;
using Game.Gameplay.Controllers;
using Game.Gameplay.Entities;
using Game.Managers.Party;
using Game.UIs.Widgets;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.CombatHUD
{
    /// <summary>Phần HUD chỉ có khi chiến đấu: nút skill, khóa mục tiêu, tập hợp và máu mục tiêu. Phần chung nằm ở GameplayHud.</summary>
    public class Screen_CombatHUD : UIScreen
    {
        [Header("--- MANUAL ACTION BUTTONS ---")]
        [SerializeField] private GameObject actionButtonsContainer;
        [SerializeField] private SkillCastButton skill1Btn;
        [SerializeField] private SkillCastButton skill2Btn;
        [SerializeField] private SkillCastButton ultimateBtn;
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
            EventBus.Subscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Subscribe<PartyHeroesSpawnedEvent>(OnPartyHeroesSpawned);
            EventBus.Subscribe<ToggleFollowModeEvent>(OnToggleFollowMode);

            // Auto và hero điều khiển có thể đã đổi trong lúc HUD này đang ẩn.
            ShowActionButtons(PartyCombatManager == null || !PartyCombatManager.IsFollowModeEnabled);
            UpdateSkillButtonsForActiveHero();
        }

        public override void Hide()
        {
            base.Hide();
            EventBus.Unsubscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Unsubscribe<PartyHeroesSpawnedEvent>(OnPartyHeroesSpawned);
            EventBus.Unsubscribe<ToggleFollowModeEvent>(OnToggleFollowMode);
        }

        private void ShowActionButtons(bool isShown) => actionButtonsContainer.SetActive(isShown);

        private void OnToggleFollowMode(ToggleFollowModeEvent evt) => ShowActionButtons(!evt.IsFollowModeEnabled);

        private void OnActiveHeroChanged(ActiveHeroChangedEvent evt) => UpdateSkillButtonsForActiveHero();

        private void OnPartyHeroesSpawned(PartyHeroesSpawnedEvent evt) => UpdateSkillButtonsForActiveHero();

        private void UpdateSkillButtonsForActiveHero()
        {
            HeroInstance activeHero = PartyCombatManager?.GetActiveHero();
            skill1Btn.SetupSkill(activeHero);
            skill2Btn.SetupSkill(activeHero);
            ultimateBtn.SetupSkill(activeHero);
        }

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
