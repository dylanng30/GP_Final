using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Audio;
using Game.Data.Item;
using Game.Managers.Item;
using Game.UIs.Hud;
using Game.UIs.Screens.Hero;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Inventory
{
    /// <summary>Túi đồ: lọc theo nhóm, xem chi tiết, chọn hero để mặc trang bị.</summary>
    public class Screen_Inventory : UIScreen
    {
        private const string EmptyBagText = "Chưa có vật phẩm nào.\nHoàn thành nhiệm vụ để nhận thưởng.";
        private const string EmptyTabText = "Chưa có vật phẩm loại này";
        private const string PickItemText = "Chọn một vật phẩm để xem";

        // Theo thứ tự các tab trong prefab.
        private static readonly Func<BaseItemData, bool>[] TabFilters =
        {
            _ => true,
            item => item is EquipmentItemData equipment && equipment.EquipSlot != EquipmentSlot.Weapon,
            item => item is EquipmentItemData { EquipSlot: EquipmentSlot.Weapon },
            item => item.Type == ItemType.Currency,
            item => !(item is EquipmentItemData) && item.Type != ItemType.Currency
        };

        [SerializeField] private ElementVisualSetSO visuals;
        [SerializeField] private Button closeBtn;

        [Header("--- TAB ---")]
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private Sprite tabNormal, tabSelected;
        [SerializeField] private Color tabTextNormal, tabTextSelected;

        [Header("--- LƯỚI ---")]
        [SerializeField] private RectTransform grid;
        [SerializeField] private ItemCellView cellPrefab;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private ItemDetailPanel detail;

        [Header("--- CHỌN HERO ---")]
        [SerializeField] private GameObject equipPanel;
        [SerializeField] private ItemCellView equipItem;
        [SerializeField] private HeroCardView[] heroCards;
        [SerializeField] private TMP_Text replaceText;
        [SerializeField] private Button cancelBtn, confirmBtn;

        private readonly List<ItemCellView> _cells = new List<ItemCellView>();
        private InventoryService _inventory;
        private int _tab;
        private string _selectedItemId;
        private EquipmentItemData _equipping;
        private string _selectedHeroId;

        public override void Initialize()
        {
            base.Initialize();
            _inventory = ServiceLocator.Get<InventoryService>();

            closeBtn.onClick.AddListener(() => ServiceLocator.Get<UIManager>().CloseCurrentScreen());
            cancelBtn.onClick.AddListener(() => equipPanel.SetActive(false));
            confirmBtn.onClick.AddListener(ConfirmEquip);
            UiClickSound.SetKey(confirmBtn, SoundKeys.UiConfirm);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int tab = i;
                tabButtons[i].onClick.AddListener(() => SelectTab(tab));
            }
        }

        protected override void OnShow()
        {
            equipPanel.SetActive(false);
            SelectTab(_tab);
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            _selectedItemId = null;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                tabButtons[i].image.sprite = i == tab ? tabSelected : tabNormal;
                tabLabels[i].color = i == tab ? tabTextSelected : tabTextNormal;
            }
            Refresh();
        }

        private void Refresh()
        {
            List<InventoryEntry> all = _inventory.GetEntries();
            List<InventoryEntry> shown = all.Where(entry => TabFilters[_tab](entry.Data)).ToList();

            while (_cells.Count < shown.Count) _cells.Add(Instantiate(cellPrefab, grid));
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].gameObject.SetActive(i < shown.Count);
                if (i >= shown.Count) continue;

                BaseItemData item = shown[i].Data;
                _cells[i].BindItem(item, shown[i].Count, () => SelectItem(item));
                _cells[i].SetSelected(item.ItemId == _selectedItemId);
            }

            emptyText.text = all.Count == 0 ? EmptyBagText : shown.Count == 0 ? EmptyTabText : string.Empty;
            BaseItemData selected = shown.Find(entry => entry.Data.ItemId == _selectedItemId)?.Data;
            if (selected == null) detail.ShowMessage(shown.Count > 0 ? PickItemText : string.Empty);
            else if (selected is EquipmentItemData equipment) detail.ShowItem(selected, "Trang bị", () => OpenEquipPanel(equipment));
            else detail.ShowItem(selected);
        }

        private void SelectItem(BaseItemData item)
        {
            _selectedItemId = item.ItemId;
            Refresh();
        }

        #region --- CHỌN HERO ---
        private void OpenEquipPanel(EquipmentItemData item)
        {
            _equipping = item;
            equipItem.BindItem(item, 1, null);
            equipPanel.SetActive(true);
            SelectHero(null);
        }

        private void SelectHero(string heroId)
        {
            _selectedHeroId = heroId;
            string[] heroIds = HeroProfile.UnlockedIds().ToArray();
            for (int i = 0; i < heroCards.Length; i++)
            {
                HeroProfile hero = i < heroIds.Length ? HeroProfile.Load(heroIds[i], visuals) : null;
                heroCards[i].Bind(hero, hero != null && hero.HeroId == heroId, SelectHero);
            }

            confirmBtn.interactable = heroId != null;
            EquipmentItemData current = heroId != null ? _inventory.GetEquipped(heroId, _equipping.EquipSlot) : null;
            replaceText.text = heroId == null ? string.Empty
                : current == null ? HeroProfile.Load(heroId, visuals).Name
                : $"{HeroProfile.Load(heroId, visuals).Name}: thay cho {current.ItemName}";
        }

        private void ConfirmEquip()
        {
            if (!_inventory.Equip(_selectedHeroId, _equipping.ItemId)) return;

            equipPanel.SetActive(false);
            ServiceLocator.Get<UIManager>().OpenScreen<Screen_HeroDetail>(new HeroDetailRequest(_selectedHeroId, HeroDetailTab.Equipment, _equipping.EquipSlot));
        }
        #endregion
    }
}
