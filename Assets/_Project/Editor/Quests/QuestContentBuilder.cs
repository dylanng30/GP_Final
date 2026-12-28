using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Data.Hero;
using Game.Quests;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Quests
{
    /// <summary>
    /// Sinh QuestSO và QuestDatabase từ tài liệu "Đặc tả NPC và Nhiệm vụ" v1.0.
    /// Menu: Tools > Elementia > Quests > Build Data. Chạy lại sẽ ghi đè asset, nên sửa lâu dài thì sửa trong file này.
    /// Mục tiêu dùng cơ chế game chưa có được thay bằng mục tiêu gần nhất, đánh dấu [THAY].
    /// </summary>
    public static class QuestContentBuilder
    {
        public const string DatabasePath = Folder + "/QuestDatabase.asset";
        private const string Folder = "Assets/_Project/Game/Features/Quests/Data";
        private const string MonsterFolder = "Assets/_Project/02_Prefabs/Monster/";

        public const string Bramwell = "N001", Mirel = "N002", Pell = "N003", Rowan = "N004", Bolt = "N005";
        public const string Elderthorn = "G001", Kael = "G002";
        private const string Lumi = "LUMI";

        private const string Crab = "E_CRAB", Turtle = "E_TURTLE", Elite1 = "E_ELITE_S1", Elite2 = "E_ELITE_S2", Boss1 = "B001", Boss2 = "B002";

        private static readonly Dictionary<string, string> EnemyIdByPrefab = new Dictionary<string, string>
        {
            { "Monster_Crab_Earth", Crab }, { "Monster_Crab_Fire", Crab }, { "Monster_Crab_Metal", Crab },
            { "Monster_Crab_Water", Crab }, { "Monster_Crab_Wood", Crab },
            { "Monster_Turtle_Fire", Turtle },
            { "Elite_Stage1", Elite1 },
            // Map đang đặt Boss_Fire ở LavaLakeOverlook với vai trò tinh anh của Stage 2.
            { "Boss_Fire", Elite2 },
            { "Boss_Stage1", Boss1 },
            { "Boss_Stage2", Boss2 },
        };

        [MenuItem("Tools/Elementia/Quests/Build Data")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();

            var database = LoadOrCreate<QuestDatabaseSO>(DatabasePath);
            database.Npcs = CreateNpcs();
            database.Guests = new List<GuestDefinition>
            {
                new GuestDefinition { Flag = "guest_elderthorn", HeroId = "hero_000001", DisplayName = "Elderthorn" },
                new GuestDefinition { Flag = "guest_kael", HeroId = "hero_000000", DisplayName = "Kael" },
            };
            database.Quests = MainQuests().Concat(SideQuests()).Select(Save).ToList();
            EditorUtility.SetDirty(database);

            AssignEnemyIds();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Quests] Đã dựng {database.Quests.Count} nhiệm vụ, {database.Npcs.Count} nhân vật.");
        }

        private static List<NpcDefinition> CreateNpcs() => new List<NpcDefinition>
        {
            Npc(Bramwell, "Trưởng làng Bramwell", "Làng nhỏ thôi, nhưng cửa nhà nào cũng mở cho người mang ánh sáng của Hội."),
            Npc(Mirel, "Thầy thuốc Mirel", "Bị thương thì ghé ta. Nhưng tốt nhất là đừng để bị thương."),
            Npc(Pell, "Thợ bánh Pell", "Bánh vừa ra lò! Ăn một miếng là chạy nhanh gấp đôi… ít nhất là ta tin vậy."),
            Npc(Rowan, "Thợ săn Rowan", "Đừng vào rừng tay không. Lũ cua trong đó không còn hiền như trước."),
            Npc(Bolt, "Đốc công Bolt", "Đường lên núi lửa giờ chỉ dành cho kẻ liều. Ngươi liều chứ?"),
            Npc(Elderthorn, "Elderthorn", "Rừng đang đau. Ta nghe thấy điều đó trong từng chiếc rễ."),
            Npc(Kael, "Kael", "Cha tôi từng rèn ở đây."),
            Npc(Lumi, "Lumi", string.Empty),
        };

        private static IEnumerable<QuestSO> MainQuests()
        {
            QuestSO q = Quest("Q001", "Tàn lửa giữa phế tích", "Embers in the Ruins", QuestCategory.Main, QuestStartMode.Auto);
            q.OfferDialogue = Lines(
                (Lumi, "Tỉnh rồi à? Tốt quá! Tớ là Lumi. Tớ vừa thả ba điểm sáng quanh quảng trường, thử đi tới chạm vào chúng xem."),
                (Lumi, "Xong thì tìm trưởng làng Bramwell cạnh bảng cáo thị nhé. Ông ấy đang lo lắm."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Chạm vào các điểm sáng của Lumi quanh quảng trường", "INT_PLAZA_LIGHT", required: 3),
                Goal(ObjectiveType.Talk, 0, "Nói chuyện với Trưởng làng Bramwell", Bramwell,
                    dialogue: Lines(
                        (null, "Người của Hội đây rồi! Mấy hôm nay lũ cua từ bìa rừng cứ kéo về gần làng."),
                        (null, "Cháu ra bìa rừng phía tây dẹp bớt giúp ta. Đi qua chỗ Rowan là tới."))),
                Goal(ObjectiveType.Reach, 1, "Tới bìa rừng phía tây", "LOC_FORESTEDGE"),
                Goal(ObjectiveType.Kill, 2, "Hạ Cua ở rừng Tây", Crab, "ZONE_06", 6),
                Option(ObjectiveType.UseUltimate, 1, "Dùng chiêu cuối", reward: Reward(gold: 100)));
            q.TurnInNpcId = Bramwell;
            q.TurnInDialogue = Lines((null, "Cả làng nghe tiếng giao tranh mà thót tim. Cháu không sao là tốt rồi, cầm lấy chút quà này."));
            q.Reward = Reward(200, 300, PotionSmall(3));
            q.GatesOpenedOnStart = List("G1");
            q.GrantedFlags = List("feature_skill", "feature_ultimate");
            yield return q;

            q = Quest("Q002", "Lối mòn thì thầm", "The Whispering Path", QuestCategory.Main, QuestStartMode.Auto, "Q001");
            q.GiverNpcId = Bramwell;
            q.OfferDialogue = Lines(
                (Bramwell, "Còn một chuyện nữa. Đêm qua có người thấy rễ cây phát sáng, bò về phía đầm lầy trong rừng."),
                (Bramwell, "Cháu lần theo dấu rễ giúp ta. Nếu gặp một ông lão bằng gỗ thì đừng sợ, đó là Elderthorn."));
            q.ActiveDialogue = Lines((null, "Dấu rễ sáng dẫn về đầm lầy phía tây nam đó cháu."));
            q.Objectives = List(
                Goal(ObjectiveType.Reach, 0, "Theo dấu rễ phát sáng tới đầm lầy", "LOC_MARSH",
                    dialogue: Lines((Elderthorn, "Kẻ mang ánh sáng… đứng cạnh ta. Chúng đang tới!"))),
                Goal(ObjectiveType.Survive, 1, "Trụ lại đầm lầy cùng Elderthorn", null, "LOC_MARSH", 45),
                Goal(ObjectiveType.Talk, 2, "Nói chuyện với Elderthorn", Elderthorn, flag: "guest_elderthorn",
                    dialogue: Lines(
                        (null, "Ngươi không bỏ chạy. Lâu lắm rồi ta mới thấy một kẻ như thế."),
                        (null, "Sự mục ruỗng này lan ra từ sâu trong rừng. Ta sẽ đi cùng ngươi."))),
                Goal(ObjectiveType.SwitchHero, 3, "Đổi nhân vật khi đang giao tranh", required: 3),
                // [THAY] Hạ 3 quái bằng Link Attack.
                Option(ObjectiveType.Kill, 1, "Hạ quái bằng đòn khắc hệ", required: 3, overcoming: true, reward: Reward(items: PotionSmall(1))));
            q.Reward = Reward(300, 300, Item("MAT_WOOD", "Vật liệu Mộc"));
            q.GatesOpenedOnComplete = List("G2");
            q.GrantedFlags = List("feature_switch");
            yield return q;

            q = Quest("Q003", "Mục ruỗng dưới rễ cây", "Rot Beneath the Roots", QuestCategory.Main, QuestStartMode.Npc, "Q002");
            q.GiverNpcId = Rowan;
            q.StartHint = "Gặp Thợ săn Rowan trên đường vào rừng";
            q.OfferDialogue = Lines(
                (null, "Rừng Đông có rễ đen. Con vật nào chạm vào cũng hóa điên."),
                (null, "Mang về ba khúc để xem nó là gì. Và coi chừng con to nhất bầy, nó đang canh ở hõm rừng."));
            q.ActiveDialogue = Lines((null, "Rễ đen mọc dọc đường mòn rừng Đông. Đi nhẹ thôi."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Nhặt Rễ Hắc Thực ở rừng Đông", "QI_BLIGHT_ROOT", required: 3),
                Goal(ObjectiveType.TargetEnemy, 1, "Nhắm mục tiêu vào tinh anh Rotbark Brute", Elite1),
                // [THAY] Element Break 1 lần.
                Goal(ObjectiveType.OvercomeHit, 2, "Đánh trúng Rotbark Brute bằng đòn khắc hệ", Elite1),
                Goal(ObjectiveType.Kill, 3, "Hạ Rotbark Brute", Elite1));
            q.TurnInDialogue = Lines((Lumi, "Nó gục rồi! Nhưng rễ đen vẫn còn… Chúng đều mọc ra từ khu rừng thiêng phía bắc."));
            q.Reward = Reward(400, 500, Item("EQ_WEAPON_UNCOMMON", "Vũ khí (Uncommon)"));
            q.GatesOpenedOnComplete = List("G3");
            q.GrantedFlags = List("feature_lockon");
            yield return q;

            q = Quest("Q004", "Lưỡi hái giữa rừng thiêng", "Reaper of the Grove", QuestCategory.Main, QuestStartMode.Location, "Q003");
            q.StartLocationIds = List("LOC_GROVE_SHRINE", "LOC_GROVE_ARENA");
            q.StartHint = "Tới ngôi đền trước Rừng Thiêng";
            q.OfferDialogue = Lines((Lumi, "Ngôi đền này còn ấm. Thắp hai chiếc đèn lồng lên đi, có gục thì mình còn chỗ mà quay về."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Thắp đèn lồng của đền", "INT_GROVE_LANTERN", required: 2),
                Goal(ObjectiveType.Kill, 1, "Hạ trùm Skarnhul ở Rừng Thiêng", Boss1),
                Option(ObjectiveType.NoDeath, 1, "Không để nhân vật nào gục", reward: Reward(items: Item("MAT_RARE", "Vật liệu Rare"))));
            q.TurnInDialogue = Lines((Elderthorn, "Hơi thở của rừng nhẹ hẳn rồi. Hãy báo tin cho trưởng làng."));
            q.Reward = Reward(800, 1000, Item("EQ_ACCESSORY_RARE", "Phụ kiện (Rare)"));
            yield return q;

            q = Quest("Q005", "Hạt mầm hy vọng", "A Seed of Hope", QuestCategory.Main, QuestStartMode.Auto, "Q004");
            q.TurnInNpcId = Bramwell;
            q.TurnInDialogue = Lines(
                (null, "Skarnhul… thật sự đã ngã xuống sao? Ta sống từng này tuổi mà chưa dám mơ tới ngày hôm nay."),
                (null, "Nhưng phía nam lại có khói. Đốc công Bolt đang chờ ở trạm nghỉ bên kia cầu, cháu ghé xem sao."));
            q.Reward = Reward(200, 300);
            q.GatesOpenedOnComplete = List("G4");
            q.GrantedFlags = List("chapter1_done");
            yield return q;

            q = Quest("Q006", "Khói trên hẻm núi", "Smoke over the Canyon", QuestCategory.Main, QuestStartMode.Npc, "Q005");
            q.GiverNpcId = Bolt;
            q.StartHint = "Gặp Đốc công Bolt ở trạm nghỉ bên kia cầu";
            q.OfferDialogue = Lines(
                (null, "Lò rèn Cinderforge tắt liên lạc ba ngày rồi! Thợ của ta còn kẹt trên đó!"),
                (null, "Thắp ba cột hiệu lửa dọc đường này lên, rồi trèo lên điểm ngắm mà nhìn cho rõ. Ngươi làm được chứ?"));
            q.ActiveDialogue = Lines((null, "Ba cột hiệu lửa, dọc theo đường xuống núi. Nhanh lên!"));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Thắp cột hiệu lửa dọc đường nối", "INT_BEACON", required: 3),
                // [THAY] Camera pan sang núi lửa.
                Goal(ObjectiveType.Reach, 1, "Lên điểm ngắm núi Ignis", "LOC_VIEWPOINT",
                    dialogue: Lines((Lumi, "Nhìn kìa… cả ngọn núi đỏ rực. Có ai đó vẫn đang bắn trả ở cánh đồng tro!"))));
            q.Reward = Reward(400, 500, Item("POTION_MEDIUM", "Bình hồi máu vừa", 2));
            yield return q;

            q = Quest("Q007", "Lửa trên tuyến đường", "Fire on the Line", QuestCategory.Main, QuestStartMode.Location, "Q006");
            q.StartLocationIds = List("LOC_VOLCANO", "LOC_ASHFIELD");
            q.StartHint = "Đi vào vùng núi lửa phía nam";
            q.OfferDialogue = Lines((Lumi, "Nóng quá! Tiếng súng phát ra từ cánh đồng tro phía trước, đi thôi."));
            q.Objectives = List(
                Goal(ObjectiveType.Reach, 0, "Tới cánh đồng tro", "LOC_ASHFIELD", flag: "guest_kael",
                    // [THAY] Cutscene Kael bắn nhầm.
                    dialogue: Lines(
                        (Kael, "Đứng lại! …Khoan, không phải rùa. Xin lỗi, tôi bắn suýt trúng mọi người."),
                        (Kael, "Tôi là Kael. Cha tôi làm ở lò rèn trên kia. Cho tôi đi cùng nhé."))),
                Elemental(Goal(ObjectiveType.Kill, 1, "Hạ Rùa bằng đòn hệ Thủy hoặc Thổ", Turtle, required: 5), GameElement.Water, GameElement.Earth),
                Goal(ObjectiveType.PartySynergy, 2, "Có một liên kết Tương Sinh trong đội"),
                Goal(ObjectiveType.Reach, 3, "Tới hang pha lê", "LOC_CRYSTAL"));
            q.Reward = Reward(500, 600, Item("EQ_ARMOR_UNCOMMON", "Giáp (Uncommon)"));
            yield return q;

            q = Quest("Q008", "Nhật ký của cha", "A Father's Journal", QuestCategory.Main, QuestStartMode.Auto, "Q007");
            q.OfferDialogue = Lines(
                (Kael, "Khoan đã… nét chữ này là của cha tôi. Ông ấy xé nhật ký ra, để lại từng trang."),
                (Kael, "Chắc còn hai trang ở vòm đá cổ và phế tích hắc thạch. Con Cinderhusk bên hồ dung nham cũng đang giữ một trang."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Tìm trang nhật ký", "QI_JOURNAL", required: 2),
                // Tài liệu đặt Cinderhusk ở ObsidianRuins, map hiện đặt tinh anh này ở LavaLakeOverlook.
                Goal(ObjectiveType.Kill, 0, "Hạ Cinderhusk bên hồ dung nham để lấy trang cuối", Elite2));
            q.TurnInDialogue = Lines(
                (Kael, "\"Nếu con đọc được những dòng này, đừng cố cứu cha. Hãy dập tắt lò rèn trước khi Magmor thức giấc hẳn.\""),
                (Kael, "…Cha biết trước cả rồi. Đi thôi. Tôi sẽ làm nốt việc của ông ấy."));
            q.Reward = Reward(700, 800, Item("EQ_WEAPON_RARE", "Vũ khí (Rare)"));
            q.GatesOpenedOnComplete = List("G5");
            yield return q;

            q = Quest("Q009", "Bạo chúa lò rèn", "The Forge Tyrant", QuestCategory.Main, QuestStartMode.Location, "Q008");
            q.StartLocationIds = List("LOC_FORGE_SHRINE", "LOC_BOSS_ARENA");
            q.StartHint = "Tới ngôi đền trước đấu trường dung nham";
            q.OfferDialogue = Lines((Lumi, "Chỗ nghỉ cuối cùng rồi đó. Thắp đèn lên, hít một hơi thật sâu… rồi mình vào."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Thắp đèn lồng của đền", "INT_FORGE_LANTERN"),
                Goal(ObjectiveType.Kill, 1, "Hạ trùm Magmor, Bạo chúa lò rèn", Boss2),
                Option(ObjectiveType.Kill, 1, "Kết liễu Magmor bằng chiêu cuối", Boss2, ultimate: true,
                    reward: Reward(items: Item("TITLE_FORGE_QUENCHER", "Danh hiệu \"Kẻ Dập Lò\""))),
                Option(ObjectiveType.WithinTime, 1, "Hạ Magmor dưới 4 phút", required: 240,
                    reward: Reward(items: Item("MAT_EPIC", "Vật liệu Epic"))));
            q.Reward = Reward(1500, 2000, Item("MAGMOR_CORE", "Lõi Dung Nham của Magmor (Epic)"));
            yield return q;

            q = Quest("Q010", "Tàn lửa nguội dần", "Cooling Embers", QuestCategory.Main, QuestStartMode.Auto, "Q009");
            q.Objectives = List(
                Goal(ObjectiveType.Talk, 0, "Nói chuyện với Kael tại đấu trường", Kael,
                    dialogue: Lines(
                        (null, "Lò tắt rồi. Lần đầu tiên tôi nghe được tiếng gió trên ngọn núi này."),
                        (null, "Về làng thôi. Trưởng làng chắc đang đứng ngóng ở quảng trường."))));
            q.TurnInNpcId = Bramwell;
            q.TurnInDialogue = Lines(
                (null, "Khói đã tan. Cháu nhìn xem, bọn trẻ lại ra quảng trường chơi rồi."),
                (null, "Từ nay cửa nhà nào trong làng cũng là cửa nhà cháu."),
                // [THAY] Màn hình Demo Complete.
                (Lumi, "Hết bản demo rồi! Cảm ơn bạn đã chơi. Cứ thong thả đi dạo và làm nốt mấy việc còn dang dở nhé."));
            q.Reward = Reward(500);
            q.GrantedFlags = List("demo_complete");
            yield return q;
        }

        private static IEnumerable<QuestSO> SideQuests()
        {
            QuestSO q = Quest("SQ001", "Thảo dược cho thầy thuốc", "Herbs for the Healer", QuestCategory.Side, QuestStartMode.Npc, "Q001");
            q.GiverNpcId = q.TurnInNpcId = Mirel;
            q.OfferDialogue = Lines(
                (null, "Kho thuốc của ta sắp cạn. Lá Nguyệt Quang chỉ mọc quanh hồ Gương, phía bắc rừng Tây."),
                (null, "Hái giúp ta năm lá nhé. Có con quái lớn quanh hồ, tránh được thì tránh."));
            q.ActiveDialogue = Lines((null, "Lá Nguyệt Quang sáng lên khi có người tới gần. Cẩn thận nhé."));
            q.TurnInDialogue = Lines((null, "Lá còn nguyên sương! Đủ thuốc cho cả làng rồi. Phần này là của ngươi."));
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Nhặt Lá Nguyệt Quang quanh hồ Gương", "QI_MOONLEAF", required: 5),
                Option(ObjectiveType.NoDamage, 0, "Không trúng đòn nào", reward: Reward(items: PotionSmall(2))));
            q.Reward = Reward(150, 0, PotionSmall(5));
            yield return q;

            q = Quest("SQ002", "Săn cua", "Crab Hunt", QuestCategory.Side, QuestStartMode.Npc, "Q001");
            q.GiverNpcId = q.TurnInNpcId = Rowan;
            q.OfferDialogue = Lines((null, "Cua đông quá. Năm con rừng Tây, năm con rừng Đông. Đủ thì quay lại đây."));
            q.ActiveDialogue = Lines((null, "Năm con mỗi bên. Đếm cho kỹ."));
            q.TurnInDialogue = Lines((null, "Gọn gàng. Cầm lấy."));
            q.Objectives = List(
                Goal(ObjectiveType.Kill, 0, "Hạ Cua ở rừng Tây", Crab, "ZONE_06", 5),
                Goal(ObjectiveType.Kill, 0, "Hạ Cua ở rừng Đông", Crab, "ZONE_07", 5),
                Option(ObjectiveType.Kill, 0, "Hạ Cua bằng đòn khắc hệ", Crab, required: 3, overcoming: true, reward: Reward(gold: 200)));
            q.Reward = Reward(0, 400, Upgrade());
            yield return q;

            q = Quest("SQ003", "Mầm cây lạc lối", "The Lost Sapling", QuestCategory.Side, QuestStartMode.Npc, "Q003");
            q.GiverNpcId = Mirel;
            q.OfferDialogue = Lines((null, "Có một mầm cây linh hồn bị lạc ở đầm lầy. Đưa nó về đền Rừng Thiêng giúp ta, nó chỉ sống được ở đó."));
            q.ActiveDialogue = Lines((null, "Mầm cây ở giữa đầm lầy. Đưa nó về đền phía bắc nhé."));
            // [THAY] Hộ tống mầm cây 300 máu qua 2 ổ phục kích.
            q.Objectives = List(
                Goal(ObjectiveType.Interact, 0, "Nhận mầm cây linh hồn ở đầm lầy", "QI_SAPLING"),
                Goal(ObjectiveType.Reach, 1, "Mang mầm cây về đền Rừng Thiêng", "LOC_GROVE_SHRINE"));
            q.TurnInDialogue = Lines((Lumi, "Nó bén rễ ngay kìa! Chắc Mirel sẽ vui lắm."));
            q.Reward = Reward(items: Item("EQ_ACCESSORY_RARE", "Phụ kiện (Rare)"));
            yield return q;

            q = Quest("SQ004", "Giao hàng nóng hổi", "Hot Delivery", QuestCategory.Side, QuestStartMode.Npc, "Q005");
            q.GiverNpcId = Pell;
            q.TimeLimit = 120f;
            q.OfferDialogue = Lines((null, "Bánh cho Bolt đây, vừa ra lò! Hai phút nữa là nguội, mà bánh nguội thì ông ấy mắng ta! Chạy được không?"));
            q.ActiveDialogue = Lines((null, "Còn đứng đây à? Bánh nguội bây giờ! Bolt ở trạm nghỉ bên kia cầu ấy!"));
            q.Objectives = List(
                Goal(ObjectiveType.Talk, 0, "Giao bánh mì nóng cho Đốc công Bolt", Bolt,
                    dialogue: Lines((null, "Bánh của Pell! Còn bốc khói nghi ngút! Ngươi chạy khỏe đấy!"))),
                Option(ObjectiveType.WithinTime, 0, "Giao dưới 80 giây", required: 80,
                    reward: Reward(items: Item("TITLE_STAR_SHIPPER", "Danh hiệu \"Shipper Tinh Tú\""))));
            q.Reward = Reward(200, 500);
            yield return q;

            q = Quest("SQ005", "Nhặt phế liệu", "Scrap Collector", QuestCategory.Side, QuestStartMode.Npc, "Q007");
            q.GiverNpcId = q.TurnInNpcId = Bolt;
            q.OfferDialogue = Lines((null, "Lũ rùa nuốt hết bánh răng của xưởng! Đập chúng ra, lấy về sáu cái, ta rèn cho nhóc Kael món đồ ra trò!"));
            q.ActiveDialogue = Lines((null, "Sáu bánh răng! Không phải con rùa nào cũng có đâu!"));
            q.TurnInDialogue = Lines((null, "Đúng loại ta cần! Đợi chút… xong! Đưa cho Kael, bảo nó bắn cho thẳng vào!"));
            QuestObjective gear = Goal(ObjectiveType.CollectDrop, 0, "Nhặt Bánh răng rơi từ Rùa", Turtle, required: 6);
            gear.DropChance = 0.5f;
            gear.DropPity = 2;
            q.Objectives = List(gear);
            q.Reward = Reward(items: Item("EQ_WEAPON_RARE_KAEL", "Vũ khí (Rare) cho Kael"));
            yield return q;

            q = Quest("SQ006", "Hộp đồ nghề thất lạc", "Bolt's Lost Toolbox", QuestCategory.Side, QuestStartMode.Npc, "Q007");
            q.GiverNpcId = q.TurnInNpcId = Bolt;
            q.OfferDialogue = Lines((null, "Hộp đồ nghề của ta rơi ở hang pha lê! Có con quái vỏ cứng cứ ôm khư khư lấy nó. Lấy về được ta hậu tạ!"));
            q.ActiveDialogue = Lines((null, "Hang pha lê ở phía đông núi lửa. Đánh vào chỗ nó sợ ấy!"));
            q.TurnInDialogue = Lines((null, "Cây búa của ông nội ta vẫn còn nguyên! Ngươi cứu cả xưởng rồi đấy!"));
            q.Objectives = List(
                Goal(ObjectiveType.Reach, 0, "Tìm hộp đồ nghề ở hang pha lê", "LOC_CRYSTAL"),
                // [THAY] Phá mai rùa bằng Element Break hệ Thủy. Quái ở hang hiện là Cua Kim tinh anh.
                Goal(ObjectiveType.OvercomeHit, 1, "Đánh trúng Cua Kim tinh anh bằng đòn khắc hệ", Crab, "LOC_CRYSTAL"),
                Goal(ObjectiveType.Kill, 2, "Hạ Cua Kim tinh anh", Crab, "LOC_CRYSTAL"),
                Goal(ObjectiveType.Interact, 3, "Nhặt hộp đồ nghề", "QI_TOOLBOX"));
            q.Reward = Reward(0, 300, Upgrade());
            yield return q;
        }

        // ---------------- Helpers ----------------

        private static QuestSO Quest(string id, string title, string englishTitle, QuestCategory category, QuestStartMode startMode, params string[] prerequisites)
        {
            var quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.QuestId = id;
            quest.Title = title;
            quest.EnglishTitle = englishTitle;
            quest.Category = category;
            quest.StartMode = startMode;
            quest.Prerequisites = prerequisites.ToList();
            return quest;
        }

        private static QuestObjective Goal(ObjectiveType type, int stage, string description, string target = null, string location = null,
            int required = 1, string flag = null, List<DialogueLine> dialogue = null) => new QuestObjective
        {
            Type = type,
            Stage = stage,
            Description = description,
            TargetId = target,
            LocationId = location,
            Required = required,
            GrantedFlag = flag,
            Dialogue = dialogue ?? new List<DialogueLine>()
        };

        private static QuestObjective Option(ObjectiveType type, int stage, string description, string target = null, int required = 1,
            bool overcoming = false, bool ultimate = false, QuestReward reward = null)
        {
            QuestObjective objective = Goal(type, stage, description, target, required: required);
            objective.Optional = true;
            objective.RequireOvercoming = overcoming;
            objective.RequireUltimate = ultimate;
            objective.Reward = reward ?? new QuestReward();
            return objective;
        }

        private static QuestObjective Elemental(QuestObjective objective, params GameElement[] elements)
        {
            objective.Elements = elements.ToList();
            return objective;
        }

        private static NpcDefinition Npc(string id, string displayName, string greeting) =>
            new NpcDefinition { NpcId = id, DisplayName = displayName, Greeting = greeting };

        private static List<DialogueLine> Lines(params (string Speaker, string Text)[] lines) =>
            lines.Select(line => new DialogueLine { SpeakerId = line.Speaker, Text = line.Text }).ToList();

        private static List<T> List<T>(params T[] items) => items.ToList();

        private static QuestReward Reward(int exp = 0, int gold = 0, params ItemAmount[] items) =>
            new QuestReward { Exp = exp, Gold = gold, Items = items.ToList() };

        private static QuestReward Reward(ItemAmount items) => Reward(0, 0, new[] { items });

        private static ItemAmount Item(string id, string displayName, int amount = 1) =>
            new ItemAmount { ItemId = id, DisplayName = displayName, Amount = amount };

        private static ItemAmount PotionSmall(int amount) => Item("POTION_SMALL", "Bình hồi máu nhỏ", amount);

        private static ItemAmount Upgrade() => Item("MAT_UPGRADE", "Vật liệu nâng cấp");

        /// <summary>Chép đè lên asset cũ để giữ GUID và tham chiếu.</summary>
        private static QuestSO Save(QuestSO quest)
        {
            string path = $"{Folder}/{quest.QuestId}.asset";
            var asset = LoadOrCreate<QuestSO>(path);
            EditorUtility.CopySerialized(quest, asset);
            asset.name = quest.QuestId;
            EditorUtility.SetDirty(asset);
            Object.DestroyImmediate(quest);
            return asset;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void AssignEnemyIds()
        {
            foreach (var (prefabName, enemyId) in EnemyIdByPrefab)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterFolder + prefabName + ".prefab");
                var monster = new SerializedObject(prefab.GetComponent<Game.Monster.MonsterInstance>());
                SerializedProperty property = monster.FindProperty("enemyId");
                if (property.stringValue == enemyId) continue;

                property.stringValue = enemyId;
                monster.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SavePrefabAsset(prefab);
            }
        }
    }
}
