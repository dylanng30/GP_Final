using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Combat.Stats;
using Game.Data.Hero;
using Game.Data.Item;
using Game.Gameplay.Entities;
using Game.Inventory;
using Game.Managers.Hero;
using Game.Managers.Item;
using Game.Managers.Party;
using Game.UIs.Hud;

namespace Game.UIs.Screens.Hero
{
    /// <summary>Thông tin một hero gom từ dữ liệu, save và trận đấu để các màn hình hiển thị.</summary>
    public sealed class HeroProfile
    {
        public string HeroId { get; private set; }
        public string Name { get; private set; }
        public int Level { get; private set; }
        public ElementVisualSetSO.Entry Element { get; private set; }
        public ElementVisualSetSO.RoleEntry Role { get; private set; }

        /// <summary>Hero đang có mặt trong trận, null nếu không ở trong đội.</summary>
        public HeroInstance Actor { get; private set; }

        private HeroDataInstance _saved;

        public static HeroProfile Load(string heroId, ElementVisualSetSO visuals)
        {
            var heroes = ServiceLocator.Get<HeroDataManager>();
            BaseHeroData data = heroes.GetHeroData(heroId);
            HeroDataInstance saved = heroes.SaveData.Heros.Find(hero => hero.HeroId == heroId);
            ElementVisualSetSO.Entry element = visuals.Find(data.Faction);

            return new HeroProfile
            {
                HeroId = heroId,
                Name = string.IsNullOrEmpty(data.HeroName) ? $"Hero {element.DisplayName}" : data.HeroName,
                Level = saved.HeroLevel,
                Element = element,
                Role = visuals.FindRole(data.Role),
                Actor = ServiceLocator.Get<PartyCombatManager>().ActiveHeroes.FirstOrDefault(hero => hero != null && hero.HeroId == heroId),
                _saved = saved
            };
        }

        /// <summary>Chỉ số gốc theo cấp cộng đồ đang mặc, không tính hiệu ứng tạm trong trận.</summary>
        public float GetStat(StatType type)
        {
            RemoteBaseHeroData stats = ServiceLocator.Get<IStatRepository>().GetHeroStatData(HeroId);
            float total = type switch
            {
                StatType.MaxHP => Grow(stats.BaseHp, stats.HpGrowthPerLevel, stats),
                StatType.ATK => Grow(stats.BaseAtk, stats.AtkGrowthPerLevel, stats),
                StatType.DEF => Grow(stats.BaseDef, stats.DefGrowthPerLevel, stats),
                StatType.Speed => stats.BaseSpeed,
                StatType.CritRate => stats.BaseCritRate,
                StatType.CritDamage => stats.BaseCritDamage,
                _ => 0f
            };

            foreach (var (item, level) in ServiceLocator.Get<InventoryService>().GetAllEquipped(HeroId))
            {
                total += EquipmentStatCalculator.GetScaledBonus(GetBonus(item, type), level);
            }
            return total;
        }

        private float Grow(float baseValue, float growth, RemoteBaseHeroData stats) =>
            StatGrowthCalculator.CalculateStat(baseValue, growth, Level, _saved.HeroStarLevel, stats.StarUpMultiplier);

        private static float GetBonus(EquipmentItemData item, StatType type) => type switch
        {
            StatType.MaxHP => item.BonusHp,
            StatType.ATK => item.BonusAtk,
            StatType.DEF => item.BonusDef,
            StatType.Speed => item.BonusSpeed,
            StatType.CritRate => item.BonusCritRate,
            StatType.CritDamage => item.BonusCritDamage,
            _ => 0f
        };

        public static IEnumerable<string> UnlockedIds() =>
            ServiceLocator.Get<HeroDataManager>().SaveData.Heros.Where(hero => hero.IsUnlocked).Select(hero => hero.HeroId);
    }
}
