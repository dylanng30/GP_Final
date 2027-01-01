using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Combat;
using Game.Combat.Abilities;
using Game.Combat.Stats;
using Game.Data.Item;
using Game.Managers.Hero;
using Game.Managers.Item;
using Game.UIs.Hud;
using Game.UIs.Screens.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Hero
{
    public enum HeroDetailTab
    {
        Overview, Skill, Equipment
    }

    /// <summary>Hero và tab cần mở, truyền qua UIManager.OpenScreen.</summary>
    public sealed class HeroDetailRequest
    {
        public readonly string HeroId;
        public readonly HeroDetailTab Tab;
        public readonly EquipmentSlot Slot;

        public HeroDetailRequest(string heroId, HeroDetailTab tab, EquipmentSlot slot = EquipmentSlot.Weapon)
        {
            HeroId = heroId;
            Tab = tab;
            Slot = slot;
        }
    }

    /// <summary>Chi tiết một hero: chỉ số, skill và trang bị.</summary>
    public class Screen_HeroDetail : UIScreen
    {
        [Serializable]
        public class TabView
        {
            public Button Button;
            public RawImage Icon;
            public Texture Normal, Selected;
            [Tooltip("Phần icon trong ảnh, bỏ chữ vẽ sẵn bên dưới")]
            public Rect NormalUv, SelectedUv;
            public GameObject Content;
        }

        [Serializable]
        public class SkillRow
        {
            public Button Button;
            public Image Icon;
            public TMP_Text Name, Info;
        }

        private static readonly EquipmentSlot[] Slots =
        {
            EquipmentSlot.Weapon, EquipmentSlot.Helmet, EquipmentSlot.Armor, EquipmentSlot.Boots, EquipmentSlot.Accessory
        };

        [SerializeField] private ElementVisualSetSO visuals;
        [SerializeField] private Button closeBtn;
        [SerializeField] private HeroNamePlate namePlate;
        [SerializeField] private HudBar healthBar;
        [SerializeField] private Image figure;
        [Tooltip("Theo thứ tự HeroDetailTab")]
        [SerializeField] private TabView[] tabs;

        [Header("--- TỔNG QUAN ---")]
        [SerializeField] private HeroCardView[] heroCards;
        [Tooltip("Máu, Công, Thủ, Tốc độ, Tỉ lệ chí mạng, Sát thương chí mạng")]
        [SerializeField] private TMP_Text[] statValues;

        [Header("--- SKILL ---")]
        [SerializeField] private SkillRow[] skillRows;
        [SerializeField] private Sprite skillNormal, skillSelected;
        [SerializeField] private TMP_Text skillName, skillDescription;

        [Header("--- TRANG BỊ ---")]
        [Tooltip("Vũ khí, Mũ, Giáp, Giày, Phụ kiện")]
        [SerializeField] private ItemCellView[] slotCells;
        [SerializeField] private RectTransform grid;
        [SerializeField] private ItemCellView cellPrefab;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private ItemDetailPanel itemDetail;

        private readonly List<ItemCellView> _cells = new List<ItemCellView>();
        private InventoryService _inventory;
        private HeroProfile _hero;
        private string _heroId;
        private HeroDetailTab _tab;
        private int _skill;
        private EquipmentSlot _slot = EquipmentSlot.Weapon;
        private string _bagItemId;

        public override void Initialize()
        {
            base.Initialize();
            _inventory = ServiceLocator.Get<InventoryService>();

            closeBtn.onClick.AddListener(() => ServiceLocator.Get<UIManager>().CloseCurrentScreen());
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = (HeroDetailTab)i;
                tabs[i].Button.onClick.AddListener(() => SelectTab(tab));
            }
            for (int i = 0; i < skillRows.Length; i++)
            {
                int skill = i;
                skillRows[i].Button.onClick.AddListener(() => SelectSkill(skill));
            }
        }

        public override void Setup(object data = null)
        {
            var request = (HeroDetailRequest)data;
            _heroId = request.HeroId;
            _tab = request.Tab;
            _slot = request.Slot;
            _skill = 0;
            _bagItemId = null;
        }

        protected override void OnShow() => Refresh();

        private void Update()
        {
            if (_hero != null) RefreshHealth();
        }

        private void SelectTab(HeroDetailTab tab)
        {
            _tab = tab;
            Refresh();
        }

        private void SelectHero(string heroId)
        {
            _heroId = heroId;
            _skill = 0;
            _bagItemId = null;
            Refresh();
        }

        private void Refresh()
        {
            _hero = HeroProfile.Load(_heroId, visuals);
            namePlate.Bind(_hero);
            figure.sprite = _hero.Element.FullBody;
            RefreshHealth();

            for (int i = 0; i < tabs.Length; i++)
            {
                bool isSelected = i == (int)_tab;
                tabs[i].Content.SetActive(isSelected);
                tabs[i].Icon.texture = isSelected ? tabs[i].Selected : tabs[i].Normal;
                tabs[i].Icon.uvRect = isSelected ? tabs[i].SelectedUv : tabs[i].NormalUv;
            }

            switch (_tab)
            {
                case HeroDetailTab.Overview: RefreshOverview(); break;
                case HeroDetailTab.Skill: RefreshSkills(); break;
                case HeroDetailTab.Equipment: RefreshEquipment(); break;
            }
        }

        private void RefreshHealth()
        {
            if (_hero.Actor != null)
            {
                healthBar.SetValue(_hero.Actor.Health.Current, _hero.Actor.Health.Max);
                return;
            }
            float max = _hero.GetStat(StatType.MaxHP);
            healthBar.SetValue(max, max);
        }

        private void RefreshOverview()
        {
            statValues[0].text = _hero.GetStat(StatType.MaxHP).ToString("0");
            statValues[1].text = _hero.GetStat(StatType.ATK).ToString("0");
            statValues[2].text = _hero.GetStat(StatType.DEF).ToString("0");
            statValues[3].text = _hero.GetStat(StatType.Speed).ToString("0");
            statValues[4].text = $"{_hero.GetStat(StatType.CritRate) * 100f:0.#}%";
            statValues[5].text = $"{_hero.GetStat(StatType.CritDamage) * 100f:0.#}%";

            string[] heroIds = HeroProfile.UnlockedIds().ToArray();
            for (int i = 0; i < heroCards.Length; i++)
            {
                HeroProfile hero = i < heroIds.Length ? HeroProfile.Load(heroIds[i], visuals) : null;
                heroCards[i].Bind(hero, hero != null && hero.HeroId == _heroId, SelectHero);
            }
        }

        #region --- SKILL ---
        private void SelectSkill(int skill)
        {
            _skill = skill;
            RefreshSkills();
        }

        private void RefreshSkills()
        {
            IReadOnlyList<AbilitySO> abilities = ServiceLocator.Get<HeroDataManager>().GetHeroModel(_heroId).BaseAbilities;
            // Kim có thêm dòng biến hình, hero khác chỉ có hai: đổi hero thì dòng đang chọn có thể không còn.
            if (_skill >= abilities.Count || abilities[_skill] == null) _skill = 0;

            for (int i = 0; i < skillRows.Length; i++)
            {
                AbilitySO ability = i < abilities.Count ? abilities[i] : null;
                skillRows[i].Button.gameObject.SetActive(ability != null);
                if (ability == null) continue;

                skillRows[i].Button.image.sprite = i == _skill ? skillSelected : skillNormal;
                skillRows[i].Icon.sprite = ability.Icon != null ? ability.Icon : _hero.Element.Emblem;
                skillRows[i].Name.text = ability.AbilityName;
                skillRows[i].Info.text = i == AbilitySlot.Transform ? "Biến hình" : $"Kỹ năng {i + 1}";
            }

            AbilitySO selected = abilities[_skill];
            skillName.text = selected.AbilityName;
            string energy = selected.EnergyCost > 0f ? $"\nTốn Nộ: {selected.EnergyCost:0}" : string.Empty;
            string unlock = selected.UnlockLevel > 1 ? $"\nMở khóa ở cấp {selected.UnlockLevel}" : string.Empty;
            skillDescription.text = $"{selected.Description}\n\nHồi chiêu: {selected.Cooldown:0.#} giây{energy}{unlock}";
        }
        #endregion

        #region --- TRANG BỊ ---
        private void SelectSlot(EquipmentSlot slot)
        {
            _slot = slot;
            _bagItemId = null;
            RefreshEquipment();
        }

        private void SelectBagItem(EquipmentItemData item)
        {
            _slot = item.EquipSlot;
            _bagItemId = item.ItemId;
            RefreshEquipment();
        }

        private void RefreshEquipment()
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                EquipmentSlot slot = Slots[i];
                EquipmentItemData worn = _inventory.GetEquipped(_heroId, slot);
                if (worn != null) slotCells[i].BindItem(worn, 1, () => SelectSlot(slot));
                else slotCells[i].BindEmpty(ItemText.Slot(slot), () => SelectSlot(slot));
                slotCells[i].SetSelected(slot == _slot);
            }

            List<InventoryEntry> bag = _inventory.GetEntries().Where(entry => entry.Data is EquipmentItemData).ToList();
            while (_cells.Count < bag.Count) _cells.Add(Instantiate(cellPrefab, grid));
            for (int i = 0; i < _cells.Count; i++)
            {
                _cells[i].gameObject.SetActive(i < bag.Count);
                if (i >= bag.Count) continue;

                var item = (EquipmentItemData)bag[i].Data;
                _cells[i].BindItem(item, bag[i].Count, () => SelectBagItem(item));
                _cells[i].SetSelected(item.ItemId == _bagItemId);
                _cells[i].SetDimmed(item.EquipSlot != _slot);
            }
            emptyText.text = bag.Count == 0 ? "Trong túi không còn trang bị" : string.Empty;

            RefreshItemDetail(bag);
        }

        private void RefreshItemDetail(List<InventoryEntry> bag)
        {
            BaseItemData candidate = bag.Find(entry => entry.Data.ItemId == _bagItemId)?.Data;
            EquipmentItemData current = _inventory.GetEquipped(_heroId, _slot);

            if (candidate != null) itemDetail.ShowItem(candidate, current != null ? "Thay" : "Trang bị", () => Equip(candidate.ItemId));
            else if (current != null) itemDetail.ShowItem(current, "Tháo", Unequip);
            else itemDetail.ShowMessage($"Ô {ItemText.Slot(_slot)} đang trống.\nChọn một món trong túi để mặc.");
        }

        private void Equip(string itemId)
        {
            _inventory.Equip(_heroId, itemId);
            _bagItemId = null;
            RefreshEquipment();
        }

        private void Unequip()
        {
            _inventory.Unequip(_heroId, _slot);
            RefreshEquipment();
        }
        #endregion
    }
}
