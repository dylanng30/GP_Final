using System;
using System.Linq;
using Dylanng;
using Game.Audio;
using Game.Managers.Party;
using Game.UIs.Hud;
using Game.UIs.Party;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Hero
{
    /// <summary>Màn Heroes: ba hero trong đội đứng giữa, hero dự bị bên phải. Chọn một ô và một hero dự bị rồi bấm đổi.</summary>
    public class Screen_HeroCollection : UIScreen
    {
        [Serializable]
        public class PartySlotView
        {
            public Button Button;
            public Image Figure;
            public GameObject SelectedMark;
            public HeroNamePlate NamePlate;
        }

        [SerializeField] private ElementVisualSetSO visuals;
        [SerializeField] private PartySlotView[] slots;
        [SerializeField] private HeroCardView[] reserveCards;
        [SerializeField] private Button closeBtn, swapBtn, detailBtn;
        [SerializeField] private TMP_Text hintText;

        private PartyManager _party;
        private int _selectedSlot;
        private string _selectedReserveId;

        public override void Initialize()
        {
            base.Initialize();
            _party = ServiceLocator.Get<PartyManager>();
            gameObject.AddComponent<SynergyPreviewLabel>();

            closeBtn.onClick.AddListener(() => ServiceLocator.Get<UIManager>().CloseCurrentScreen());
            swapBtn.onClick.AddListener(Swap);
            detailBtn.onClick.AddListener(OpenDetail);
            UiClickSound.SetKey(swapBtn, SoundKeys.UiConfirm);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].Button.onClick.AddListener(() => SelectSlot(slot));
            }
        }

        protected override void OnShow()
        {
            _selectedReserveId = null;
            Refresh();
        }

        private void SelectSlot(int slot)
        {
            _selectedSlot = slot;
            Refresh();
        }

        private void SelectReserve(string heroId)
        {
            _selectedReserveId = heroId;
            Refresh();
        }

        private void Swap()
        {
            if (!_party.TrySetSlot(_selectedSlot, _selectedReserveId)) return;

            _selectedReserveId = null;
            Refresh();
        }

        private void OpenDetail() => ServiceLocator.Get<UIManager>()
            .OpenScreen<Screen_HeroDetail>(new HeroDetailRequest(_selectedReserveId ?? _party.HeroIds[_selectedSlot], HeroDetailTab.Overview));

        private void Refresh()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                string heroId = _party.HeroIds[i];
                bool hasHero = !string.IsNullOrEmpty(heroId);
                slots[i].Figure.enabled = hasHero;
                slots[i].NamePlate.gameObject.SetActive(hasHero);
                slots[i].SelectedMark.SetActive(i == _selectedSlot);
                if (!hasHero) continue;

                HeroProfile hero = HeroProfile.Load(heroId, visuals);
                slots[i].Figure.sprite = hero.Element.FullBody;
                slots[i].NamePlate.Bind(hero);
            }

            string[] reserves = HeroProfile.UnlockedIds().Where(id => !_party.HeroIds.Contains(id)).ToArray();
            for (int i = 0; i < reserveCards.Length; i++)
            {
                HeroProfile hero = i < reserves.Length ? HeroProfile.Load(reserves[i], visuals) : null;
                reserveCards[i].Bind(hero, hero != null && hero.HeroId == _selectedReserveId, SelectReserve);
            }

            swapBtn.interactable = _selectedReserveId != null;
            detailBtn.interactable = _selectedReserveId != null || !string.IsNullOrEmpty(_party.HeroIds[_selectedSlot]);
            hintText.text = _selectedReserveId == null
                ? "Chọn hero dự bị"
                : HeroProfile.Load(_selectedReserveId, visuals).Name;
        }
    }
}
