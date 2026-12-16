using System;
using Dylanng;
using Game.Gameplay.Entities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens
{
    /// <summary>Thẻ hero trong đội: chân dung, tên, thanh máu và vòng Nộ. Tự đọc máu và Nộ của hero được gắn.</summary>
    public class HeroAvatarWidget : UIBase
    {
        [Header("--- UI REFERENCES ---")]
        [SerializeField] private Button avatarBtn;
        [SerializeField] private Image backgroundImg;
        [SerializeField] private Image avatarImg;
        [SerializeField] private Image healthImg;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private GameObject selectedMark;

        [Header("--- ENERGY RING ---")]
        [SerializeField] private Image energyRingImg;
        [SerializeField] private Image energyRingTrackImg;
        [Tooltip("Phần vòng tròn mà ảnh vòng Nộ bắt đầu và kết thúc, tính từ đáy theo chiều kim đồng hồ")]
        [SerializeField] private float ringStart = 0.1f;
        [SerializeField] private float ringEnd = 0.78f;

        [Header("--- SELECTED ---")]
        [SerializeField] private Sprite normalBackground;
        [SerializeField] private Sprite selectedBackground;
        [SerializeField] private Color deadColor = new Color(0.4f, 0.4f, 0.4f, 1f);

        public string HeroId { get; private set; }

        private int _widgetId = -1;
        private Action<int> _onClickCallback;
        private HeroInstance _hero;

        public override void Initialize()
        {
            base.Initialize();
            if (avatarBtn) avatarBtn.onClick.AddListener(OnAvatarButtonClicked);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            if (avatarBtn) avatarBtn.onClick.RemoveAllListeners();
            _onClickCallback = null;
        }

        public override void Setup(object data = null)
        {
            base.Setup(data);
            if (data is int widgetId) _widgetId = widgetId;
        }

        public void SetupAction(Action<int> callback)
        {
            _onClickCallback = callback;
        }

        public void Bind(HeroInstance hero, string heroName, Sprite portrait, Sprite energyRing)
        {
            _hero = hero;
            HeroId = hero.HeroId;
            nameText.text = heroName;
            avatarImg.sprite = portrait;

            energyRingImg.sprite = energyRing;
            energyRingTrackImg.sprite = energyRing;
            energyRingImg.enabled = energyRingTrackImg.enabled = energyRing != null;

            Refresh();
        }

        public void SetSelected(bool isSelected)
        {
            backgroundImg.sprite = isSelected ? selectedBackground : normalBackground;
            selectedMark.SetActive(isSelected);
        }

        private void LateUpdate()
        {
            if (_hero != null) Refresh();
        }

        private void Refresh()
        {
            healthImg.fillAmount = _hero.Health.Ratio;
            avatarImg.color = _hero.IsDead ? deadColor : Color.white;

            float energyRatio = _hero.MaxEnergyLimit > 0f ? _hero.CurrentEnergy / _hero.MaxEnergyLimit : 0f;
            energyRingImg.fillAmount = energyRatio > 0f ? Mathf.Lerp(ringStart, ringEnd, energyRatio) : 0f;
        }

        private void OnAvatarButtonClicked()
        {
            _onClickCallback?.Invoke(_widgetId);
        }
    }
}
