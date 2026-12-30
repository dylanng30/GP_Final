using System.Collections.Generic;
using System.Text;
using Game.Data.Item;
using Game.Inventory;

namespace Game.UIs.Screens.Inventory
{
    /// <summary>Chữ hiển thị của vật phẩm, dùng chung cho túi đồ và màn chi tiết hero.</summary>
    public static class ItemText
    {
        public static string Slot(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Weapon => "Vũ khí",
            EquipmentSlot.Helmet => "Mũ",
            EquipmentSlot.Armor => "Giáp",
            EquipmentSlot.Boots => "Giày",
            EquipmentSlot.Accessory => "Phụ kiện",
            _ => string.Empty
        };

        public static string Rarity(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => "Thường",
            ItemRarity.Uncommon => "Khá",
            ItemRarity.Rare => "Hiếm",
            ItemRarity.Epic => "Sử thi",
            ItemRarity.Legendary => "Huyền thoại",
            _ => "Thần thoại"
        };

        public static string Kind(BaseItemData item) => item is EquipmentItemData equipment
            ? $"{Slot(equipment.EquipSlot)} - {Rarity(item.Rarity)}"
            : item.Type switch
            {
                ItemType.Currency => "Tiền tệ",
                ItemType.Consumable => "Tiêu hao",
                ItemType.Quest => "Danh hiệu",
                _ => $"Vật liệu - {Rarity(item.Rarity)}"
            };

        /// <summary>Hai cột tên chỉ số và giá trị, mỗi dòng một chỉ số món đồ cộng thêm.</summary>
        public static (string Names, string Values) Bonuses(BaseItemData item, int level)
        {
            if (!(item is EquipmentItemData equipment)) return (string.Empty, string.Empty);

            var names = new StringBuilder();
            var values = new StringBuilder();
            foreach (var (name, bonus, isPercent) in Rows(equipment))
            {
                if (bonus <= 0f) continue;

                float scaled = EquipmentStatCalculator.GetScaledBonus(bonus, level);
                names.AppendLine(name);
                values.AppendLine(isPercent ? $"+{scaled * 100f:0.#}%" : $"+{scaled:0.#}");
            }
            return (names.ToString().TrimEnd(), values.ToString().TrimEnd());
        }

        private static IEnumerable<(string Name, float Bonus, bool IsPercent)> Rows(EquipmentItemData item)
        {
            yield return ("Máu", item.BonusHp, false);
            yield return ("Công", item.BonusAtk, false);
            yield return ("Thủ", item.BonusDef, false);
            yield return ("Tốc độ", item.BonusSpeed, false);
            yield return ("Tỉ lệ chí mạng", item.BonusCritRate, true);
            yield return ("Sát thương chí mạng", item.BonusCritDamage, true);
        }
    }
}
