using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Data.Hero;
using Game.Data.Item;
using Game.Gameplay.Entities;
using Game.Managers.Hero;
using Game.Managers.Party;
using Game.Quests;
using Game.Utilities;

namespace Game.Managers.Item
{
    /// <summary>Một loại vật phẩm trong túi và số lượng chưa có hero nào mặc.</summary>
    public sealed class InventoryEntry
    {
        public BaseItemData Data;
        public int Count;
    }

    /// <summary>
    /// Túi đồ của người chơi. Vàng và vật phẩm nằm trong save nhiệm vụ, vì đó là nơi duy nhất phát thưởng.
    /// Đồ đang mặc nằm trong save của hero, nên số còn trong túi = số sở hữu - số đang mặc.
    /// </summary>
    public sealed class InventoryService : IService
    {
        public const string GoldId = "CURRENCY_GOLD";
        public const string SummonTicketId = "CURRENCY_SUMMON_TICKET";
        public const string StarlightId = "CURRENCY_STARLIGHT";
        private const int StartItemLevel = 1;

        /// <summary>Có hero vừa mặc hoặc tháo đồ.</summary>
        public event Action EquipmentChanged;

        public void Initialize() => ServiceLocator.Register<InventoryService>(this);

        private static HeroDataManager Heroes => ServiceLocator.Get<HeroDataManager>();

        private static QuestSaveData Bag =>
            QuestManager.Current != null && QuestManager.Current.Log != null
                ? QuestManager.Current.Log.Data
                : ServiceLocator.Get<IDataStorageService>().Load(Constants.QUEST_KEY, StorageType.PlayerPrefs, new QuestSaveData());

        /// <summary>Mọi thứ đang có trong túi: vàng trước, rồi trang bị, rồi vật phẩm khác, hiếm trước thường sau.</summary>
        public List<InventoryEntry> GetEntries()
        {
            QuestSaveData bag = Bag;
            var entries = new List<InventoryEntry>();
            foreach (ItemAmount item in bag.Items)
            {
                int count = item.Amount - CountEquipped(item.ItemId);
                if (count > 0) entries.Add(new InventoryEntry { Data = GetData(item), Count = count });
            }

            entries = entries
                .OrderByDescending(entry => entry.Data is EquipmentItemData)
                .ThenByDescending(entry => entry.Data.Rarity)
                .ThenBy(entry => entry.Data.ItemId)
                .ToList();

            if (bag.Gold > 0) entries.Insert(0, new InventoryEntry { Data = GetData(new ItemAmount { ItemId = GoldId, DisplayName = "Vàng" }), Count = bag.Gold });
            return entries;
        }

        /// <summary>Tổng số đang sở hữu, tính cả món hero đang mặc.</summary>
        public int GetCount(string itemId) => Bag.Items.Find(item => item.ItemId == itemId)?.Amount ?? 0;

        public void Add(string itemId, int amount)
        {
            QuestSaveData bag = Bag;
            AddTo(bag, itemId, amount);
            SaveBag(bag);
        }

        /// <summary>Trừ vật phẩm, trả về false và không trừ gì nếu không đủ.</summary>
        public bool TrySpend(string itemId, int amount)
        {
            QuestSaveData bag = Bag;
            ItemAmount owned = bag.Items.Find(item => item.ItemId == itemId);
            if (owned == null || owned.Amount < amount) return false;

            owned.Amount -= amount;
            if (owned.Amount == 0) bag.Items.Remove(owned);
            SaveBag(bag);
            return true;
        }

        /// <summary>Phát quà một lần cho mỗi save, flag đánh dấu đã phát.</summary>
        public void GrantOnce(string flag, params (string ItemId, int Amount)[] items)
        {
            QuestSaveData bag = Bag;
            if (bag.Flags.Contains(flag)) return;

            bag.Flags.Add(flag);
            foreach (var (itemId, amount) in items) AddTo(bag, itemId, amount);
            SaveBag(bag);
        }

        private static void AddTo(QuestSaveData bag, string itemId, int amount)
        {
            if (amount <= 0) return;

            ItemAmount owned = bag.Items.Find(item => item.ItemId == itemId);
            if (owned != null) owned.Amount += amount;
            else bag.Items.Add(new ItemAmount { ItemId = itemId, DisplayName = ServiceLocator.Get<ItemDataManager>().GetItemData(itemId)?.ItemName ?? itemId, Amount = amount });
        }

        private static void SaveBag(QuestSaveData bag)
        {
            if (QuestManager.Current != null && QuestManager.Current.Log != null) QuestManager.Current.Save();
            else ServiceLocator.Get<IDataStorageService>().Save(Constants.QUEST_KEY, bag, StorageType.PlayerPrefs);
        }

        public EquipmentItemData GetEquipped(string heroId, EquipmentSlot slot) =>
            FindEquipped(FindHero(heroId), slot) is { } item ? GetEquipment(item.ItemId) : null;

        public IEnumerable<(EquipmentItemData Data, int Level)> GetAllEquipped(string heroId)
        {
            foreach (ItemDataInstance item in FindHero(heroId)?.HeroItems ?? new List<ItemDataInstance>())
            {
                EquipmentItemData data = GetEquipment(item.ItemId);
                if (data != null) yield return (data, item.ItemLevel);
            }
        }

        /// <summary>Mặc một món còn trong túi cho hero. Món cũ cùng ô tự về túi.</summary>
        public bool Equip(string heroId, string itemId)
        {
            HeroDataInstance hero = FindHero(heroId);
            EquipmentItemData data = GetEquipment(itemId);
            if (hero == null || data == null || data.EquipSlot == EquipmentSlot.None) return false;

            ItemAmount owned = Bag.Items.Find(item => item.ItemId == itemId);
            if (owned == null || owned.Amount <= CountEquipped(itemId)) return false;

            hero.HeroItems ??= new List<ItemDataInstance>();
            ItemDataInstance current = FindEquipped(hero, data.EquipSlot);
            if (current != null) hero.HeroItems.Remove(current);
            hero.HeroItems.Add(new ItemDataInstance { ItemId = itemId, ItemLevel = StartItemLevel });

            HeroInstance actor = FindActor(heroId);
            if (actor != null) actor.Equipments.EquipItem(data, StartItemLevel);
            Commit();
            return true;
        }

        public void Unequip(string heroId, EquipmentSlot slot)
        {
            HeroDataInstance hero = FindHero(heroId);
            ItemDataInstance current = FindEquipped(hero, slot);
            if (current == null) return;

            hero.HeroItems.Remove(current);
            HeroInstance actor = FindActor(heroId);
            if (actor != null) actor.Equipments.UnequipSlot(slot);
            Commit();
        }

        private void Commit()
        {
            Heroes.Save();
            EquipmentChanged?.Invoke();
        }

        private static BaseItemData GetData(ItemAmount item) =>
            ServiceLocator.Get<ItemDataManager>().GetItemData(item.ItemId)
            // Phần thưởng chưa khai báo trong ItemLocalDataSO vẫn hiện trong túi với tên của nhiệm vụ.
            ?? new GeneralItemData { ItemId = item.ItemId, ItemName = item.DisplayName, Type = ItemType.Material };

        private static EquipmentItemData GetEquipment(string itemId) =>
            ServiceLocator.Get<ItemDataManager>().GetItemData(itemId) as EquipmentItemData;

        private static HeroDataInstance FindHero(string heroId) => Heroes.SaveData.Heros.Find(hero => hero.HeroId == heroId);

        private static HeroInstance FindActor(string heroId) =>
            ServiceLocator.Get<PartyCombatManager>()?.ActiveHeroes.FirstOrDefault(hero => hero != null && hero.HeroId == heroId);

        private static ItemDataInstance FindEquipped(HeroDataInstance hero, EquipmentSlot slot) =>
            hero?.HeroItems?.Find(item => GetEquipment(item.ItemId)?.EquipSlot == slot);

        private static int CountEquipped(string itemId) =>
            Heroes.SaveData.Heros.Sum(hero => hero.HeroItems?.Count(item => item.ItemId == itemId) ?? 0);
    }
}
