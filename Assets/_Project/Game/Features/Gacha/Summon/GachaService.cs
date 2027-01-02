using System;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Data.Hero;
using Game.Data.Item;
using Game.Managers.Hero;
using Game.Managers.Item;
using Game.UIs.Hud;
using Game.Utilities;
using UnityEngine;

namespace Game.Gacha
{
    /// <summary>Kết quả một lượt rút, đã cộng vào save.</summary>
    public sealed class GachaPull
    {
        public GachaDrop Drop;
        public string Name;
        public Sprite Art;

        /// <summary>Null khi rút ra hero.</summary>
        public BaseItemData Item;

        /// <summary>Lớn hơn 0 khi hero bị trùng và được đổi thành tinh thể.</summary>
        public int RefundCrystals;
    }

    /// <summary>Trừ vé hoặc tinh thể, rút, phát thưởng rồi lưu. Không biết gì về giao diện.</summary>
    public sealed class GachaService
    {
        private const string StarterFlag = "GACHA_STARTER_GRANTED";
        private const int HistoryLimit = 50;

        private readonly GachaBannerSO _banner;
        private readonly ElementVisualSetSO _visuals;
        private readonly GachaSaveData _save;

        private static InventoryService Bag => ServiceLocator.Get<InventoryService>();
        private static HeroDataManager Heroes => ServiceLocator.Get<HeroDataManager>();
        private static ItemDataManager Items => ServiceLocator.Get<ItemDataManager>();
        private static IDataStorageService Storage => ServiceLocator.Get<IDataStorageService>();

        public GachaService(GachaBannerSO banner, ElementVisualSetSO visuals)
        {
            _banner = banner;
            _visuals = visuals;
            _save = Storage.Load(Constants.GACHA_KEY, StorageType.PlayerPrefs, new GachaSaveData());
        }

        public int Pity => _save.Pity;
        public int PityLimit => _banner.PityLimit;
        public IReadOnlyList<GachaRecord> History => _save.History;
        public IReadOnlyList<GachaDrop> Pool => _banner.Pool;
        public int Tickets => Bag.GetCount(InventoryService.SummonTicketId);
        public int Crystals => Bag.GetCount(InventoryService.StarlightId);

        /// <summary>Quà khởi đầu đi theo save nhiệm vụ, nên Reset Save của nhiệm vụ sẽ được phát lại.</summary>
        public void GrantStarterOnce()
        {
            Bag.GrantOnce(StarterFlag,
                (InventoryService.SummonTicketId, _banner.StarterTickets),
                (InventoryService.StarlightId, _banner.StarterCrystals));
        }

        /// <summary>Đủ vé thì trả bằng vé, thiếu vé thì trả toàn bộ bằng tinh thể.</summary>
        public (string ItemId, int Amount) GetPrice(int count) =>
            Tickets >= count
                ? (InventoryService.SummonTicketId, count)
                : (InventoryService.StarlightId, count * _banner.CrystalsPerPull);

        public bool CanAfford(int count)
        {
            var (itemId, amount) = GetPrice(count);
            return Bag.GetCount(itemId) >= amount;
        }

        /// <summary>Trả về null nếu không đủ vé và tinh thể.</summary>
        public List<GachaPull> Pull(int count)
        {
            var (itemId, amount) = GetPrice(count);
            if (!Bag.TrySpend(itemId, amount)) return null;

            // Random.value có thể trả về đúng 1, GachaRoller đã xử lý trường hợp đó.
            List<GachaPull> pulls = GachaRoller
                .Roll(_banner.Pool, count, _banner.PityLimit, ref _save.Pity, () => UnityEngine.Random.value)
                .Select(Grant)
                .ToList();

            string time = DateTime.Now.ToString("dd/MM HH:mm");
            foreach (GachaPull pull in pulls)
            {
                _save.History.Insert(0, new GachaRecord { Name = pull.Name, Tier = pull.Drop.Tier, Time = time });
            }
            if (_save.History.Count > HistoryLimit) _save.History.RemoveRange(HistoryLimit, _save.History.Count - HistoryLimit);
            Storage.Save(Constants.GACHA_KEY, _save, StorageType.PlayerPrefs);
            return pulls;
        }

        public string GetName(GachaDrop drop)
        {
            if (!drop.IsHero) return Items.GetItemData(drop.Id)?.ItemName ?? drop.Id;

            BaseHeroData hero = Heroes.GetHeroData(drop.Id);
            if (hero == null) return drop.Id;
            return string.IsNullOrEmpty(hero.HeroName) ? $"Hero {_visuals.Find(hero.Faction)?.DisplayName}" : hero.HeroName;
        }

        private GachaPull Grant(GachaDrop drop)
        {
            var pull = new GachaPull { Drop = drop, Name = GetName(drop) };
            if (!drop.IsHero)
            {
                pull.Item = Items.GetItemData(drop.Id);
                pull.Art = Items.GetItemSprite(drop.Id);
                Bag.Add(drop.Id, drop.Amount);
                return pull;
            }

            BaseHeroData data = Heroes.GetHeroData(drop.Id);
            pull.Art = data != null ? _visuals.Find(data.Faction)?.GachaCard : null;

            HeroDataInstance saved = Heroes.SaveData.Heros.Find(hero => hero.HeroId == drop.Id);
            if (saved != null && !saved.IsUnlocked)
            {
                saved.IsUnlocked = true;
                Heroes.Save();
            }
            else
            {
                pull.RefundCrystals = _banner.DuplicateHeroCrystals;
                Bag.Add(InventoryService.StarlightId, pull.RefundCrystals);
            }
            return pull;
        }
    }
}
