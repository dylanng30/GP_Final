using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Audio;
using Game.Data.Hero;
using Game.Events;
using Game.Gameplay.Entities;
using Game.Managers.Hero;
using Game.Managers.Party;
using Game.UIs.Popups.Shop;
using Game.UIs.Screens;
using Game.UIs.Screens.CombatHUD;
using Game.UIs.Screens.Explore;
using Game.UIs.Screens.Hero;
using Game.UIs.Screens.Inventory;
using Game.UIs.Widgets;
using Game.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Hud
{
    /// <summary>
    /// Phần HUD chung của khám phá và chiến đấu: la bàn, nhiệm vụ, joystick, thẻ hero, máu hero, nút Auto, đánh, nhảy, dash, skill và menu.
    /// Nằm ngoài hai màn hình để khi game đổi chế độ giữa chừng, ngón tay đang giữ joystick hay nút đánh không bị ngắt.
    /// </summary>
    public class GameplayHud : MonoBehaviour
    {
        // Mũi tên trong ảnh la bàn chỉ chéo lên phải, tức 45 độ.
        private const float CompassArrowSpriteAngle = 45f;

        [SerializeField] private GameObject content;
        [SerializeField] private ElementVisualSetSO elementVisuals;

        [Header("--- HERO ---")]
        [SerializeField] private HeroAvatarWidget[] heroCards;
        [SerializeField] private HudBar heroHealthBar;
        [SerializeField] private TMP_Text heroLevelText;
        [SerializeField] private RectTransform compassArrow;

        [Header("--- CONTROLS ---")]
        [SerializeField] private CustomToggle autoToggle;
        [SerializeField] private Button jumpBtn;
        [SerializeField] private Button dashBtn;
        [SerializeField] private SkillCastButton[] skillButtons;
        [Tooltip("Các nút chỉ hiện khi tự chơi, dù đang giao tranh hay không")]
        [SerializeField] private GameObject[] manualOnlyObjects;

        [Header("--- MENU ---")]
        [SerializeField] private Button menuBtn;
        [SerializeField] private RectTransform menuIcon;
        [SerializeField] private GameObject menuPanel;
        [SerializeField] private Button shopBtn;
        [SerializeField] private Button herosBtn;
        [SerializeField] private Button bagBtn;

        private UIManager _uiManager;
        private PartyCombatManager _party;
        private HeroInstance _activeHero;

        private void Awake()
        {
            _uiManager = GetComponentInParent<UIManager>();

            for (int i = 0; i < heroCards.Length; i++)
            {
                heroCards[i].Initialize();
                heroCards[i].Setup(i);
                heroCards[i].SetupAction(OnHeroCardClicked);
            }

            autoToggle.SetAction(OnAutoToggleClicked);
            jumpBtn.onClick.AddListener(OnJumpClicked);
            dashBtn.onClick.AddListener(OnDashClicked);
            menuBtn.onClick.AddListener(OnMenuClicked);
            shopBtn.onClick.AddListener(OnShopClicked);
            herosBtn.onClick.AddListener(OnHerosClicked);
            bagBtn.onClick.AddListener(OnBagClicked);

            // Nhảy và lướt đã có tiếng riêng.
            UiClickSound.SetKey(jumpBtn, string.Empty);
            UiClickSound.SetKey(dashBtn, string.Empty);

            EventBus.Subscribe<PartyHeroesSpawnedEvent>(OnPartyHeroesSpawned);
            EventBus.Subscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Subscribe<ToggleFollowModeEvent>(OnToggleFollowMode);

            SetMenuOpen(false);
            ApplyAuto(false);
            content.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<PartyHeroesSpawnedEvent>(OnPartyHeroesSpawned);
            EventBus.Unsubscribe<ActiveHeroChangedEvent>(OnActiveHeroChanged);
            EventBus.Unsubscribe<ToggleFollowModeEvent>(OnToggleFollowMode);
        }

        private void LateUpdate()
        {
            // Đổi qua lại giữa hai HUD xảy ra trong một frame nên content không bị tắt bật.
            bool isVisible = _party != null && IsGameplayScreen(_uiManager.CurrentScreen);
            if (content.activeSelf != isVisible)
            {
                content.SetActive(isVisible);
                SetMenuOpen(false);
            }

            if (isVisible && _activeHero != null) RefreshActiveHero();
        }

        public static bool IsGameplayScreen(UIScreen screen) => screen is Screen_ExploreHUD || screen is Screen_CombatHUD;

        private void RefreshActiveHero()
        {
            heroHealthBar.SetValue(_activeHero.Health.Current, _activeHero.Health.Max);

            float bearing = 90f - _activeHero.transform.eulerAngles.y;
            compassArrow.localEulerAngles = new Vector3(0f, 0f, bearing - CompassArrowSpriteAngle);
        }

        #region --- EVENTS ---
        private void OnPartyHeroesSpawned(PartyHeroesSpawnedEvent evt)
        {
            _party = ServiceLocator.Get<PartyCombatManager>();
            RefreshParty();
        }

        private void OnActiveHeroChanged(ActiveHeroChangedEvent evt)
        {
            _party = ServiceLocator.Get<PartyCombatManager>();
            RefreshParty();
        }

        private void OnToggleFollowMode(ToggleFollowModeEvent evt) => ApplyAuto(evt.IsFollowModeEnabled);
        #endregion

        private void RefreshParty()
        {
            _activeHero = _party.GetActiveHero();
            var heroData = ServiceLocator.Get<HeroDataManager>();

            for (int i = 0; i < heroCards.Length; i++)
            {
                HeroInstance hero = i < _party.ActiveHeroes.Count ? _party.ActiveHeroes[i] : null;
                heroCards[i].gameObject.SetActive(hero != null);
                if (hero == null) continue;

                ElementVisualSetSO.Entry visual = elementVisuals.Find(hero.Element);
                Sprite portrait = visual != null && visual.Portrait != null ? visual.Portrait : heroData.GetHeroSprite(hero.HeroId);
                heroCards[i].Bind(hero, GetHeroName(heroData, hero, visual), portrait, visual?.EnergyRing);
                heroCards[i].SetSelected(hero == _activeHero);
            }

            foreach (SkillCastButton skillButton in skillButtons) skillButton.SetupSkill(_activeHero);

            if (_activeHero != null) heroLevelText.text = $"LV. {GetHeroLevel(heroData, _activeHero.HeroId)}";
        }

        private static string GetHeroName(HeroDataManager heroData, HeroInstance hero, ElementVisualSetSO.Entry visual)
        {
            string heroName = heroData.GetHeroData(hero.HeroId)?.HeroName;
            if (!string.IsNullOrEmpty(heroName)) return heroName;

            return visual != null ? $"Hero {visual.DisplayName}" : hero.HeroId;
        }

        private static int GetHeroLevel(HeroDataManager heroData, string heroId)
        {
            List<HeroDataInstance> owned = heroData.SaveData?.Heros;
            HeroDataInstance saved = owned?.FirstOrDefault(hero => hero != null && hero.HeroId == heroId);
            return saved != null ? Mathf.Max(1, saved.HeroLevel) : 1;
        }

        private void ApplyAuto(bool isAuto)
        {
            autoToggle.SetIsOn(isAuto);
            foreach (GameObject manualObject in manualOnlyObjects) manualObject.SetActive(!isAuto);
        }

        private void SetMenuOpen(bool isOpen)
        {
            menuPanel.SetActive(isOpen);
            menuIcon.localEulerAngles = new Vector3(0f, 0f, isOpen ? 180f : 0f);
        }

        #region --- BUTTONS ---
        private void OnHeroCardClicked(int index) => _party?.SwitchActiveHero(index);

        private void OnAutoToggleClicked(bool isOn) => EventBus.Publish(new ToggleFollowModeEvent(isOn));

        private void OnJumpClicked()
        {
            if (_activeHero != null) _activeHero.Jump();
        }

        private void OnDashClicked()
        {
            if (_activeHero != null) _activeHero.Dash();
        }

        private void OnMenuClicked() => SetMenuOpen(!menuPanel.activeSelf);

        private void OnShopClicked() => _uiManager.OpenScreen<Screen_GachaShop>();

        private void OnBagClicked() => _uiManager.OpenScreen<Screen_Inventory>();

        private void OnHerosClicked() => _uiManager.OpenScreen<Screen_HeroCollection>();
        #endregion
    }
}
