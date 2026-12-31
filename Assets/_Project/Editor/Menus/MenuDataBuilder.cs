using System.Collections.Generic;
using Game.Data.Hero;
using Game.Data.Item;
using Game.Managers.Item;
using Game.Quests;
using Game.UIs.Hud;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Menus
{
    /// <summary>
    /// Dữ liệu cho túi đồ và màn Heroes: khai báo các vật phẩm mà nhiệm vụ phát thưởng, và ảnh của từng hệ, vai trò.
    /// Menu: Tools > Elementia > Menus > Build Data. Chạy lại sẽ ghi đè ItemLocalDataSO, nên sửa số ở đây.
    /// </summary>
    public static class MenuDataBuilder
    {
        private const string ItemDataPath = "Assets/_Project/Game/Features/Inventory/Data/ItemLocalDataSO.asset";
        private const string VisualSetPath = "Assets/_Project/Game/UI_Global/GameplayHud/ElementVisualSet.asset";

        [MenuItem("Tools/Elementia/Menus/Build Data")]
        public static void Build()
        {
            BuildItems();
            BuildVisuals();
            AssetDatabase.SaveAssets();
            Debug.Log("[Menus] Đã dựng dữ liệu vật phẩm và ảnh hero.");
        }

        // ---------------- Vật phẩm ----------------

        private static void BuildItems()
        {
            var data = AssetDatabase.LoadAssetAtPath<ItemLocalDataSO>(ItemDataPath);
            data.ItemAssets.Clear();
            data.LocalItemData.EquipmentItems.Clear();
            data.LocalItemData.GeneralItems.Clear();

            // Tài liệu chưa ghi chỉ số trang bị nên các số dưới đây là tạm chọn.
            Equip(data, "EQ_WEAPON_UNCOMMON", "Vũ khí (Uncommon)", ItemRarity.Uncommon, EquipmentSlot.Weapon, "A002_Magmaws_Scale 1", atk: 15);
            Equip(data, "EQ_WEAPON_RARE", "Vũ khí (Rare)", ItemRarity.Rare, EquipmentSlot.Weapon, "A004_Eclipse_Shard 1", atk: 30, critRate: 0.03f);
            Equip(data, "EQ_WEAPON_RARE_KAEL", "Vũ khí (Rare) cho Kael", ItemRarity.Rare, EquipmentSlot.Weapon, "A010_Stormglass_Heart 1", atk: 35, critDamage: 0.1f);
            Equip(data, "EQ_ARMOR_UNCOMMON", "Giáp (Uncommon)", ItemRarity.Uncommon, EquipmentSlot.Armor, "A011_Iron_Oath 1", hp: 150, def: 10);
            Equip(data, "EQ_ACCESSORY_RARE", "Phụ kiện (Rare)", ItemRarity.Rare, EquipmentSlot.Accessory, "A007_Wardens_Pulse 1", hp: 80, critRate: 0.05f);

            const string artifact = "Iventory 4x/Artifact v2/", material = "Iventory 4x/Material/";
            Add(data, "MAT_WOOD", "Vật liệu Mộc", ItemType.Material, ItemRarity.Common, artifact + "A009_Verdant_Echo 1", "Vật liệu mang nguyên tố Mộc.");
            Add(data, "MAT_UPGRADE", "Vật liệu nâng cấp", ItemType.Material, ItemRarity.Uncommon, material + "Material-3", "Dùng để nâng cấp trang bị.");
            Add(data, "MAT_RARE", "Vật liệu Rare", ItemType.Material, ItemRarity.Rare, material + "Material-2", "Vật liệu hiếm.");
            Add(data, "MAT_EPIC", "Vật liệu Epic", ItemType.Material, ItemRarity.Epic, artifact + "A012_Astral_Convergence 1", "Vật liệu bậc sử thi.");
            Add(data, "MAGMOR_CORE", "Lõi Dung Nham của Magmor (Epic)", ItemType.Material, ItemRarity.Epic, artifact + "A005_Ashen_Core 1", "Lõi lửa còn cháy âm ỉ, lấy từ Magmor.");
            Add(data, "POTION_SMALL", "Bình hồi máu nhỏ", ItemType.Consumable, ItemRarity.Common, material + "Material-1", "Hồi một ít máu.");
            Add(data, "POTION_MEDIUM", "Bình hồi máu vừa", ItemType.Consumable, ItemRarity.Uncommon, material + "Material-1", "Hồi một lượng máu vừa.");
            Add(data, "TITLE_FORGE_QUENCHER", "Danh hiệu \"Kẻ Dập Lò\"", ItemType.Quest, ItemRarity.Epic, material + "Material", "Danh hiệu nhận từ nhiệm vụ.");
            Add(data, "TITLE_STAR_SHIPPER", "Danh hiệu \"Shipper Tinh Tú\"", ItemType.Quest, ItemRarity.Rare, material + "Material", "Danh hiệu nhận từ nhiệm vụ.");
            Add(data, InventoryService.GoldId, "Vàng", ItemType.Currency, ItemRarity.Common, "Iventory 4x/Currencies/Gold", "Tiền tệ nhận từ nhiệm vụ.");
            Add(data, InventoryService.SummonTicketId, "Vé triệu hồi", ItemType.Currency, ItemRarity.Rare, material + "Material", "Dùng để triệu hồi ở Cộng Hưởng Tinh Tú.");
            Add(data, InventoryService.StarlightId, "Tinh thể ánh sao", ItemType.Currency, ItemRarity.Epic, "Iventory 4x/Currencies/Starlight Crystal", "Thay vé triệu hồi khi hết vé.");
            EditorUtility.SetDirty(data);
        }

        private static void Equip(ItemLocalDataSO data, string id, string name, ItemRarity rarity, EquipmentSlot slot, string sprite,
            float hp = 0, float atk = 0, float def = 0, float critRate = 0, float critDamage = 0)
        {
            data.LocalItemData.EquipmentItems.Add(new EquipmentItemData
            {
                ItemId = id, ItemName = name, Type = ItemType.Equipment, Rarity = rarity, EquipSlot = slot,
                Description = "Trang bị nhận từ nhiệm vụ.",
                BonusHp = hp, BonusAtk = atk, BonusDef = def, BonusCritRate = critRate, BonusCritDamage = critDamage
            });
            data.ItemAssets.Add(new ItemAsset { ItemId = id, ItemSprite = MenuUi.Sprite("Iventory 4x/Artifact v2/" + sprite) });
        }

        private static void Add(ItemLocalDataSO data, string id, string name, ItemType type, ItemRarity rarity, string sprite, string description)
        {
            data.LocalItemData.GeneralItems.Add(new GeneralItemData
            {
                ItemId = id, ItemName = name, Type = type, Rarity = rarity, Description = description
            });
            data.ItemAssets.Add(new ItemAsset { ItemId = id, ItemSprite = MenuUi.Sprite(sprite) });
        }

        // ---------------- Ảnh hero ----------------

        private static void BuildVisuals()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElementVisualSetSO>(VisualSetPath);
            Element(set, GameElement.Metal, "Element-2", "Card kim", "Card kim x", "Metal 2");
            Element(set, GameElement.Water, "Element-4", "Card thủy", "Card thủy x", "Water");
            Element(set, GameElement.Wood, "Element-1", "Card mộc x-1", "Card mộc x", "Wood");
            Element(set, GameElement.Fire, "Element", "Card hỏa", "Card hỏa x", "Fire");
            Element(set, GameElement.Earth, "Element-3", "Card thổ x-1", "Card thổ x", "Earth");

            var serialized = new SerializedObject(set);
            SerializedProperty roles = serialized.FindProperty("roles");
            var rows = new List<(HeroRole Role, string Name, string Icon)>
            {
                (HeroRole.Protector, "Đỡ đòn", "Icon role-4"),
                (HeroRole.Supporter, "Hỗ trợ", "Icon role-1"),
                (HeroRole.Striker, "Chủ lực", "Icon role"),
                (HeroRole.Mage, "Khống chế", "Icon role-3"),
                (HeroRole.Assassin, "Phụ công", "Icon role")
            };
            roles.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                SerializedProperty role = roles.GetArrayElementAtIndex(i);
                role.FindPropertyRelative("Role").enumValueIndex = (int)rows[i].Role;
                role.FindPropertyRelative("DisplayName").stringValue = rows[i].Name;
                role.FindPropertyRelative("Icon").objectReferenceValue = MenuUi.Sprite("Heros/Icon Role/" + rows[i].Icon);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Element(ElementVisualSetSO set, GameElement element, string emblem, string card, string cardGray, string body)
        {
            ElementVisualSetSO.Entry entry = set.Find(element);
            entry.Emblem = MenuUi.Sprite("Heros/Icon Element/" + emblem);
            entry.Card = MenuUi.Sprite("Component/Card char/" + card);
            entry.CardGray = MenuUi.Sprite("Component/Card char/" + cardGray);
            entry.FullBody = MenuUi.Sprite("Detail Heros/Character/" + body);
            EditorUtility.SetDirty(set);
        }

        // ---------------- Thử nghiệm ----------------

        /// <summary>Thêm mỗi trang bị và vật liệu một món vào save đang chơi, để thử túi đồ mà không phải làm hết nhiệm vụ.</summary>
        [MenuItem("Tools/Elementia/Menus/Grant Test Items (Play Mode, ghi vào save)")]
        public static void GrantTestItems()
        {
            if (QuestManager.Current == null || QuestManager.Current.Log == null)
            {
                Debug.LogWarning("[Menus] Hãy vào Play Mode trên map trước.");
                return;
            }

            LocalItemData items = AssetDatabase.LoadAssetAtPath<ItemLocalDataSO>(ItemDataPath).LocalItemData;
            foreach (EquipmentItemData item in items.EquipmentItems) Grant(item);
            foreach (GeneralItemData item in items.GeneralItems)
            {
                if (item.ItemId != InventoryService.GoldId) Grant(item);
            }
        }

        private static void Grant(BaseItemData item)
        {
            List<ItemAmount> bag = QuestManager.Current.Log.Data.Items;
            ItemAmount owned = bag.Find(entry => entry.ItemId == item.ItemId);
            if (owned != null) owned.Amount++;
            else bag.Add(new ItemAmount { ItemId = item.ItemId, DisplayName = item.ItemName });
        }
    }
}
