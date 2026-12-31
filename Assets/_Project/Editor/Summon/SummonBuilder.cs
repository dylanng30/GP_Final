using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Gacha;
using Game.Gacha.UI;
using Game.Managers.Item;
using Game.UIs.Hud;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Game.Editor.Menus.MenuUi;

namespace Game.Editor.Menus
{
    /// <summary>
    /// Dựng màn triệu hồi theo video trong 05_Gacha. Menu: Tools > Elementia > Summon > Build UI.
    /// Ảnh thẻ thật chỉ cần thả vào 05_Gacha/Cards theo tên trong CardBacks rồi chạy lại, chưa có thì dùng bản ghép tạm.
    /// </summary>
    public static class SummonBuilder
    {
        private const string ArtFolder = "Assets/_Project/02_Art/2D/05_Gacha";
        private const string FeatureFolder = "Assets/_Project/Game/Features/Gacha";
        private const string BannerPath = FeatureFolder + "/Data/GachaBanner_Standard.asset";
        private const string CardPath = FeatureFolder + "/Prefabs/SummonCard.prefab";
        private const string ScreenPath = FeatureFolder + "/Prefabs/Screen_Summon.prefab";
        private const string VisualSetPath = "Assets/_Project/Game/UI_Global/GameplayHud/ElementVisualSet.asset";

        /// <summary>Theo thứ tự GachaTier.</summary>
        private static readonly string[] CardBacks = { "Card_Back_Silver", "Card_Back_Blue", "Card_Back_Gold" };

        private static readonly Color Gold = new Color(0.79f, 0.6f, 0.2f);
        private static readonly Vector2 CardSize = new Vector2(190f, 315f);

        private static Material _additive;
        private static Material _bright;
        private static Sprite _frame;
        private static Sprite _pill;

        [MenuItem("Tools/Elementia/Summon/Build UI")]
        public static void Build()
        {
            ImportArt();
            _additive = LoadAdditive("UIAdditive", 1.3f);
            _bright = LoadAdditive("UIAdditive_Bright", 3f);
            foreach (Sprite icon in new[] { TicketIcon, CrystalIcon }) EnableMipmaps(icon);
            _frame = Sliced("HUD 4x/Back gorund icon", 62f);
            _pill = Sliced("HUD 4x/Union", 78f);

            GachaBannerSO banner = LoadBanner();
            SummonCardView card = BuildCard();
            MenuUiBuilder.Register(BuildScreen(banner, card), ScreenPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Summon] Đã dựng màn triệu hồi.");
        }

        /// <summary>Thêm vé và tinh thể vào save đang chơi.</summary>
        [MenuItem("Tools/Elementia/Summon/Grant 50 Tickets (Play Mode, ghi vào save)")]
        public static void GrantTickets()
        {
            var bag = Application.isPlaying ? Dylanng.ServiceLocator.Get<InventoryService>() : null;
            if (bag == null)
            {
                Debug.LogWarning("[Summon] Hãy vào Play Mode trên map trước.");
                return;
            }
            bag.Add(InventoryService.SummonTicketId, 50);
            bag.Add(InventoryService.StarlightId, 5000);
        }

        // ---------------- Asset ----------------

        private static void ImportArt()
        {
            foreach (string file in Directory.GetFiles(ArtFolder, "*.png", SearchOption.AllDirectories))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                // Ảnh hiệu ứng mờ nhòe sẵn nên 1024 là đủ, nền phủ cả màn hình cần 2048.
                importer.maxTextureSize = file.Contains("Background") ? 2048 : 1024;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static Sprite Art(string name)
        {
            string wanted = (name + ".png").Normalize(NormalizationForm.FormC);
            string file = Directory.GetFiles(ArtFolder, "*.png", SearchOption.AllDirectories)
                .FirstOrDefault(path => Path.GetFileName(path).Normalize(NormalizationForm.FormC) == wanted);
            return file == null ? null : AssetDatabase.LoadAssetAtPath<Sprite>(file.Replace('\\', '/'));
        }

        /// <summary>Đặt viền 9 mảnh cho ảnh khung dùng chung. Chỗ đang vẽ kiểu Simple không bị ảnh hưởng.</summary>
        private static Sprite Sliced(string path, float border)
        {
            Sprite sprite = Sprite(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
            if (importer.spriteBorder != Vector4.one * border)
            {
                importer.spriteBorder = Vector4.one * border;
                importer.SaveAndReimport();
            }
            return Sprite(path);
        }

        private static Material LoadAdditive(string name, float intensity)
        {
            string path = $"{FeatureFolder}/Data/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Game/UI/Additive"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Ảnh vật phẩm thu nhỏ còn vài chục điểm ảnh, không có mipmap thì bị răng cưa.</summary>
        private static void EnableMipmaps(Sprite sprite)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite));
            if (importer.mipmapEnabled) return;

            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        /// <summary>Chỉ tạo khi chưa có, để số chỉnh tay trong Inspector không bị ghi đè.</summary>
        private static GachaBannerSO LoadBanner()
        {
            var banner = AssetDatabase.LoadAssetAtPath<GachaBannerSO>(BannerPath);
            if (banner != null) return banner;

            banner = ScriptableObject.CreateInstance<GachaBannerSO>();
            for (int i = 0; i < 5; i++) Drop(banner, $"hero_{i:000000}", GachaTier.Gold, 0.4f, 1, true);
            Drop(banner, "EQ_WEAPON_RARE", GachaTier.Blue, 4f);
            Drop(banner, "EQ_ACCESSORY_RARE", GachaTier.Blue, 4f);
            Drop(banner, "MAT_EPIC", GachaTier.Blue, 4f);
            Drop(banner, "MAT_RARE", GachaTier.Blue, 6f, 2);
            Drop(banner, "EQ_WEAPON_UNCOMMON", GachaTier.Silver, 10f);
            Drop(banner, "EQ_ARMOR_UNCOMMON", GachaTier.Silver, 10f);
            Drop(banner, "MAT_UPGRADE", GachaTier.Silver, 20f, 3);
            Drop(banner, "MAT_WOOD", GachaTier.Silver, 20f, 3);
            Drop(banner, "POTION_MEDIUM", GachaTier.Silver, 20f, 2);
            AssetDatabase.CreateAsset(banner, BannerPath);
            return banner;
        }

        private static void Drop(GachaBannerSO banner, string id, GachaTier tier, float weight, int amount = 1, bool isHero = false) =>
            banner.Pool.Add(new GachaDrop { Id = id, Tier = tier, Weight = weight, Amount = amount, IsHero = isHero });

        // ---------------- Thẻ ----------------

        private static SummonCardView BuildCard()
        {
            RectTransform root = Rect("SummonCard", null, 0, 0, CardSize.x, CardSize.y);
            Image hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

            Image glow = Image("Glow", root, null, 0, 0, 300, 440);
            glow.color = new Color(1f, 1f, 1f, 0.55f);

            RectTransform back = Rect("Back", root, 0, 0, CardSize.x, CardSize.y);
            Image backFrame = Frame("Frame", back, 0, 0, CardSize.x, CardSize.y);
            Image emblem = Image("Emblem", back, null, 0, 0, 122, 140);
            emblem.preserveAspect = true;

            RectTransform front = Rect("Front", root, 0, 0, CardSize.x, CardSize.y);
            Image frontFrame = Frame("Frame", front, 0, 0, CardSize.x, CardSize.y);
            Image art = Image("Art", front, null, 0, 48, 140, 145);
            art.preserveAspect = true;
            TMP_Text tier = Text("Tier", front, Serif, 20, Ink, TextAlignmentOptions.Center, 0, -42, 160, 28);
            tier.fontStyle = FontStyles.Bold;
            TMP_Text title = Text("Name", front, Serif, 18, DarkInk, TextAlignmentOptions.Center, 0, -80, 156, 48);
            Shrink(title, 12, 18);
            TMP_Text note = Text("Note", front, Sans, 16, Ink, TextAlignmentOptions.Center, 0, -121, 150, 36);
            Shrink(note, 11, 16);

            var view = root.gameObject.AddComponent<SummonCardView>();
            Assign(view, ("button", button), ("group", root.gameObject.AddComponent<CanvasGroup>()), ("glow", glow),
                ("back", back.gameObject), ("backFrame", backFrame), ("emblem", emblem),
                ("front", front.gameObject), ("frontFrame", frontFrame), ("art", art),
                ("nameText", title), ("tierText", tier), ("noteText", note));

            Sprite crest = Sprite("HUD 4x/Skill/Metal-3");
            var serialized = new SerializedObject(view);
            SerializedProperty looks = serialized.FindProperty("looks");
            looks.arraySize = 3;
            Look(looks, GachaTier.Silver, "Thường", crest, new Color(1f, 0.98f, 0.92f), new Color(0.36f, 0.5f, 0.78f), Color.white, new Color(0.4f, 0.45f, 0.55f));
            Look(looks, GachaTier.Blue, "Hiếm", crest, new Color(0.66f, 0.78f, 0.98f), Color.white, new Color(0.85f, 0.91f, 1f), new Color(0.12f, 0.36f, 0.8f));
            Look(looks, GachaTier.Gold, "Hero", Art("Biểu tượng sen vàng ngà bốn cánh"), new Color(0.8f, 0.6f, 0.27f), Color.white, new Color(1f, 0.93f, 0.72f), new Color(0.7f, 0.46f, 0.05f));
            serialized.ApplyModifiedPropertiesWithoutUndo();

            front.gameObject.SetActive(false);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, CardPath);
            Object.DestroyImmediate(root.gameObject);
            return prefab.GetComponent<SummonCardView>();
        }

        private static void Look(SerializedProperty looks, GachaTier tier, string label, Sprite emblem, Color back, Color emblemTint, Color front, Color labelColor)
        {
            SerializedProperty look = looks.GetArrayElementAtIndex((int)tier);
            Sprite painted = Art(CardBacks[(int)tier]);
            look.FindPropertyRelative("Label").stringValue = label;
            look.FindPropertyRelative("Back").objectReferenceValue = painted != null ? painted : _frame;
            look.FindPropertyRelative("BackTint").colorValue = painted != null ? Color.white : back;
            look.FindPropertyRelative("Emblem").objectReferenceValue = painted != null ? null : emblem;
            look.FindPropertyRelative("EmblemTint").colorValue = emblemTint;
            look.FindPropertyRelative("FrontTint").colorValue = front;
            look.FindPropertyRelative("LabelColor").colorValue = labelColor;
        }

        // ---------------- Màn hình ----------------

        private static Screen_Summon BuildScreen(GachaBannerSO banner, SummonCardView cardPrefab)
        {
            RectTransform root = Stretch(Rect(nameof(Screen_Summon), null, 0, 0, 0, 0));
            var screen = root.gameObject.AddComponent<Screen_Summon>();

            // Nền kết quả nằm dưới cùng, sân khấu che lên trên cho tới lúc trắng màn.
            Background(root, "Background");
            foreach (var (x, y, width, angle) in new[] { (-590f, 330f, 270f, 8f), (610f, 330f, 300f, -12f), (-760f, -190f, 330f, 6f), (790f, -110f, 380f, 14f) })
            {
                Image bird = Image("Bird", root, Art("Vector"), x, y, width, width * 395f / 1202f);
                bird.color = new Color(0.9f, 0.72f, 0.35f, 0.22f);
                bird.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
            }

            RectTransform stage = Stretch(Rect("Stage", root, 0, 0, 0, 0));
            Image stageArt = Background(stage, "Background họa tiết");
            Image darkness = Stretch(Rect("Darkness", stage, 0, 0, 0, 0)).gameObject.AddComponent<Image>();
            darkness.color = new Color(0.02f, 0.014f, 0.01f, 0f);
            darkness.raycastTarget = false;

            Image blueVortex = Fx(stage, "02_Blue_Vortex", 1900);
            Image goldVortex = Fx(stage, "01_Gold_Vortex", 1900);
            goldVortex.color = new Color(1f, 0.84f, 0.7f, 0f);
            Image blueStars = Fx(stage, "06_Blue_Stars", 1900);
            Image goldStars = Fx(stage, "05_Gold_Stars", 1700);
            // Ảnh trống màu đồng tối, cộng sáng mạnh để thành vàng rực trên nền đen. SummonCinematic đặt lại cỡ theo ảnh nền.
            Image drum = Image("Drum", stage, Art("trống đồng"), 0, 0, 983, 983);
            drum.material = _bright;
            drum.color = new Color(1f, 0.7f, 0.42f, 0f);
            Image halo = Fx(stage, "07_Spark_Halo", 1200);
            Image ripple = Fx(stage, "11_Base_Ripple", 1300, 0, -285, false);
            Image orbitBack = Fx(stage, "08_Orbit_Back", 1700);

            RectTransform lotusFloat = Rect("LotusFloat", stage, 0, 6, 0, 0);
            RectTransform lotus = Rect("Lotus", lotusFloat, 0, 0, 560, 560);
            Sprite lotusArt = Art("Biểu tượng sen vàng ngà bốn cánh");
            Image inner = Image("InnerPetals", lotus, lotusArt, 0, 0, 670, 670);
            inner.color = new Color(0.95f, 0.8f, 0.6f, 0f);
            Image("Petals", lotus, lotusArt, 0, 0, 560, 560);
            Image lotusGlow = Fx(lotus, "12_Flash", 900);

            var birds = new List<Object>();
            for (int i = 0; i < 2; i++)
            {
                RectTransform bird = Rect("Bird" + i, stage, 0, 0, 0, 0);
                birds.Add(bird.gameObject.AddComponent<CanvasGroup>());
                bird.GetComponent<CanvasGroup>().blocksRaycasts = false;
                // Đầu sao chổi nằm ở 0.865 bề ngang ảnh, kéo lùi để đầu trùng với chim.
                Image comet = Fx(bird, "13_Comet", 620, -226);
                comet.color = Color.white;
                Image("Body", bird, Art("Vector"), 0, 0, 250, 82).color = new Color(1f, 0.85f, 0.45f);
                // Lớp cộng sáng để chim sáng lên khi trời tối.
                Image("BodyGlow", bird, Art("Vector"), 0, 0, 250, 82).material = _bright;
            }

            Image dust = Fx(stage, "16_Fairy_Dust", 1700);
            Image rays = Fx(stage, "04_Light_Rays", 1300);
            Image sparks = Fx(stage, "03_Burst_Sparks", 1200);
            Image orbitFront = Fx(stage, "09_Orbit_Front", 1700);
            Image shockwave = Fx(stage, "10_Shockwave", 1000);
            Image flash = Fx(stage, "12_Flash", 1300);

            CanvasGroup main = BuildMain(root, screen);
            SummonResultView results = BuildResults(root, cardPrefab, screen);

            RectTransform skipRect = Stretch(Rect("Skip", root, 0, 0, 0, 0));
            Image skipHit = skipRect.gameObject.AddComponent<Image>();
            skipHit.color = Color.clear;
            var skip = skipRect.gameObject.AddComponent<Button>();
            skip.targetGraphic = skipHit;
            skip.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            Text("Label", Corner(skipRect, 1f, 0f, -150, 50), Serif, 24, new Color(1f, 0.92f, 0.7f, 0.8f), TextAlignmentOptions.Center, 0, 0, 260, 40, "Chạm để bỏ qua");

            RectTransform cinematicRect = Stretch(Rect("Cinematic", root, 0, 0, 0, 0));
            Image whiteout = Stretch(Rect("Whiteout", cinematicRect, 0, 0, 0, 0)).gameObject.AddComponent<Image>();
            whiteout.color = new Color(1f, 0.98f, 0.9f, 0f);
            whiteout.raycastTarget = false;
            var cinematic = cinematicRect.gameObject.AddComponent<SummonCinematic>();
            Assign(cinematic, ("darkness", darkness), ("drum", drum), ("stageArt", stageArt.rectTransform), ("whiteout", whiteout), ("lotus", lotus), ("innerPetals", inner),
                ("lotusGlow", lotusGlow), ("ripple", ripple), ("goldVortex", goldVortex), ("blueVortex", blueVortex), ("goldStars", goldStars),
                ("blueStars", blueStars), ("halo", halo), ("orbitBack", orbitBack), ("orbitFront", orbitFront), ("dust", dust), ("rays", rays),
                ("sparks", sparks), ("shockwave", shockwave), ("flash", flash), ("birds", birds.ToArray()));

            BuildInfo(root, screen);
            Assign(screen, ("banner", banner), ("visuals", AssetDatabase.LoadAssetAtPath<ElementVisualSetSO>(VisualSetPath)),
                ("mainGroup", main), ("lotusFloat", lotusFloat), ("ticketIcon", TicketIcon), ("crystalIcon", CrystalIcon),
                ("stage", stage.gameObject), ("cinematic", cinematic), ("skipButton", skip), ("results", results));

            // Hiệu ứng và bảng phụ chỉ bật khi cần.
            foreach (Image image in stage.GetComponentsInChildren<Image>(true))
            {
                image.canvasRenderer.cullTransparentMesh = true;
            }
            skip.gameObject.SetActive(false);
            cinematicRect.gameObject.SetActive(false);
            return screen;
        }

        private static Sprite TicketIcon => Sprite("Iventory 4x/Material/Material");
        private static Sprite CrystalIcon => Sprite("Iventory 4x/Currencies/Starlight Crystal");

        private static CanvasGroup BuildMain(RectTransform root, Screen_Summon screen)
        {
            RectTransform main = Stretch(Rect("Main", root, 0, 0, 0, 0));
            var group = main.gameObject.AddComponent<CanvasGroup>();

            Button close = Button("CloseButton", Corner(main, 0f, 1f, 85, -115), Sprite("Component/Button/Button back"), 0, 0, 80, 80);
            Image("Icon", close.transform, Sprite("Component/Button/Icon back"), 0, 0, 38, 38);
            Header(main, "Cộng Hưởng Tinh Tú", 64);
            BuildWallet(main, -115, out TMP_Text tickets, out TMP_Text crystals);

            Button details = PillButton(main, "DetailsButton", 0f, 130, "Chi tiết");
            Button history = PillButton(main, "HistoryButton", 0f, 345, "Lịch sử");
            BuildPity(Corner(main, 0.5f, 0f, 0, 130), TextAlignmentOptions.Center, out TMP_Text pity, out Image fill);

            RectTransform right = Corner(main, 1f, 0f, 0, 140);
            Button single = BuildPull(right, "SinglePull", -545, "Heros/Button choose", "Triệu hồi ×1", Ink, out Image singleIcon, out TMP_Text singlePrice);
            Button ten = BuildPull(right, "TenPull", -195, "Heros/Button choose-1", "Triệu hồi ×10", Color.white, out Image tenIcon, out TMP_Text tenPrice);

            RectTransform toastRect = Corner(main, 0.5f, 0.5f, 0, -60);
            Image toastBack = Sliced("Back", toastRect, _pill, 0, 0, 620, 78, 2.05f);
            toastBack.color = new Color(1f, 1f, 1f, 0.96f);
            Text("Label", toastRect, Serif, 28, new Color(0.75f, 0.2f, 0.15f), TextAlignmentOptions.Center, 0, 0, 600, 60, "Không đủ vé và tinh thể");
            var toast = toastRect.gameObject.AddComponent<CanvasGroup>();
            toast.blocksRaycasts = false;
            toast.alpha = 0f;

            Assign(screen, ("closeButton", close), ("detailsButton", details), ("historyButton", history), ("toast", toast));
            var serialized = new SerializedObject(screen);
            Pull(serialized.FindProperty("singlePull"), single, singleIcon, singlePrice, 1);
            Pull(serialized.FindProperty("tenPull"), ten, tenIcon, tenPrice, 10);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Append(screen, tickets, crystals, pity, fill);
            return group;
        }

        private static SummonResultView BuildResults(RectTransform root, SummonCardView cardPrefab, Screen_Summon screen)
        {
            RectTransform rect = Stretch(Rect("Results", root, 0, 0, 0, 0));
            Header(rect, "Kết quả Triệu hồi", 56);

            RectTransform cardRoot = Rect("Cards", rect, 0, 0, 0, 0);
            var cards = new List<Object>();
            for (int i = 0; i < 10; i++)
            {
                var card = (SummonCardView)PrefabUtility.InstantiatePrefab(cardPrefab, cardRoot);
                card.name = "Card" + i;
                cards.Add(card);
            }

            // Nền sáng nên lóe dùng alpha thường, cộng sáng sẽ không thấy gì.
            RectTransform burst = Rect("Burst", rect, 0, 0, 0, 0);
            Image rays = Fx(burst, "04_Light_Rays", 900, 0, 0, false);
            Image dust = Fx(burst, "16_Fairy_Dust", 800, 0, 0, false);
            Image flash = Fx(burst, "12_Flash", 900, 0, 0, false);

            RectTransform footer = Stretch(Rect("Footer", rect, 0, 0, 0, 0));
            var footerGroup = footer.gameObject.AddComponent<CanvasGroup>();
            footerGroup.blocksRaycasts = false;
            BuildWallet(footer, -65, out TMP_Text tickets, out TMP_Text crystals);
            BuildPity(Corner(footer, 0f, 0f, 330, 105), TextAlignmentOptions.Left, out TMP_Text pity, out Image fill);

            Button confirm = LabelButton("ConfirmButton", Corner(rect, 0.5f, 0f, 0, 100), Sprite("Detail Heros/Button Primary"), 0, 0, 360, 82,
                "Lật tất cả", Color.white, 32, out TMP_Text label);

            var view = rect.gameObject.AddComponent<SummonResultView>();
            Assign(view, ("cards", cards.ToArray()), ("footer", footerGroup), ("confirmButton", confirm), ("confirmLabel", label),
                ("burstRoot", burst), ("burstFlash", flash), ("burstRays", rays), ("burstDust", dust),
                ("burstSprites", new Object[] { Art("15_Blue_Spark"), Art("15_Blue_Spark"), Art("12_Flash") }),
                ("glowSprites", new Object[] { null, Sprite("HUD 4x/Element/Element"), Sprite("Iventory 4x/Select FX") }));
            Append(screen, tickets, crystals, pity, fill);
            rect.gameObject.SetActive(false);
            return view;
        }

        private static void BuildInfo(RectTransform root, Screen_Summon screen)
        {
            RectTransform panel = Stretch(Rect("Info", root, 0, 0, 0, 0));
            Image dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0.05f, 0.06f, 0.12f, 0.6f);

            Image("Paper", panel, Sprite("Iventory 4x/Card name"), 0, 0, 980, 760, true);
            TMP_Text title = Text("Title", panel, Serif, 44, Ink, TextAlignmentOptions.Center, 0, 315, 800, 64);
            title.fontStyle = FontStyles.Bold;
            Image("Divider", panel, Sprite("Detail Heros/Divider"), 0, 268, 800, 31);

            RectTransform view = Rect("Scroll", panel, 0, -10, 820, 520);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear;
            TMP_Text body = Text("Body", view, Sans, 26, DarkInk, TextAlignmentOptions.TopLeft, 0, 0, 0, 0);
            body.lineSpacing = 12f;
            RectTransform content = body.rectTransform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;

            Button close = LabelButton("CloseInfo", panel, Sprite("Detail Heros/Button Primary"), 0, -322, 300, 69, "Đóng", Color.white, 28, out _);
            Assign(screen, ("infoPanel", panel.gameObject), ("infoTitle", title), ("infoBody", body), ("infoScroll", scroll), ("infoCloseButton", close));
            panel.gameObject.SetActive(false);
        }

        // ---------------- Mảnh ghép ----------------

        private static Image Background(Transform parent, string name)
        {
            Image art = Image("Background", parent, Art(name), 0, 0, 1920, 886, true);
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 1920f / 886f;
            return art;
        }

        /// <summary>Ảnh hiệu ứng ẩn sẵn, SummonCinematic điều khiển alpha.</summary>
        private static Image Fx(Transform parent, string art, float size, float x = 0, float y = 0, bool isAdditive = true)
        {
            Image image = Image(art.Substring(3), parent, Art(art), x, y, size, size);
            image.color = new Color(1f, 1f, 1f, 0f);
            if (isAdditive) image.material = _additive;
            return image;
        }

        private static RectTransform Corner(Transform parent, float anchorX, float anchorY, float x, float y)
        {
            RectTransform rect = Rect("Corner", parent, 0, 0, 0, 0);
            rect.anchorMin = rect.anchorMax = new Vector2(anchorX, anchorY);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static Image Sliced(string name, Transform parent, Sprite sprite, float x, float y, float width, float height, float density)
        {
            Image image = Image(name, parent, sprite, x, y, width, height);
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = density;
            return image;
        }

        private static Image Frame(string name, Transform parent, float x, float y, float width, float height) =>
            Sliced(name, parent, _frame, x, y, width, height, 2f);

        private static void Header(RectTransform parent, string title, float size)
        {
            RectTransform top = Corner(parent, 0.5f, 1f, 0, 0);
            TMP_Text text = Text("Title", top, Serif, size, new Color(0.1f, 0.2f, 0.45f), TextAlignmentOptions.Center, 0, -100, 900, 90, title);
            text.fontStyle = FontStyles.Bold;
            Image("Divider", top, Sprite("Detail Heros/Divider"), 0, -166, 740, 29);
        }

        private static void BuildWallet(RectTransform parent, float y, out TMP_Text tickets, out TMP_Text crystals)
        {
            RectTransform corner = Corner(parent, 1f, 1f, 0, y);
            tickets = WalletSlot(corner, "Tickets", -350, TicketIcon);
            crystals = WalletSlot(corner, "Crystals", -140, CrystalIcon);
        }

        private static TMP_Text WalletSlot(Transform parent, string name, float x, Sprite icon)
        {
            RectTransform slot = Rect(name, parent, x, 0, 190, 58);
            Sliced("Back", slot, _pill, 0, 0, 190, 58, 2.75f).color = new Color(1f, 0.99f, 0.95f);
            Image("Icon", slot, icon, -58, 0, 54, 54).preserveAspect = true;
            TMP_Text text = Text("Amount", slot, Serif, 27, new Color(0.1f, 0.2f, 0.45f), TextAlignmentOptions.Center, 24, 0, 110, 44);
            text.fontStyle = FontStyles.Bold;
            Shrink(text, 16, 27);
            return text;
        }

        private static Button PillButton(RectTransform parent, string name, float anchorX, float x, string label)
        {
            RectTransform corner = Corner(parent, anchorX, 0f, x, 130);
            Button button = LabelButton(name, corner, _pill, 0, 0, 195, 60, label, new Color(0.1f, 0.2f, 0.45f), 26, out _);
            var image = (Image)button.targetGraphic;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.65f;
            return button;
        }

        private static void BuildPity(RectTransform parent, TextAlignmentOptions alignment, out TMP_Text text, out Image fill)
        {
            text = Text("Label", parent, Serif, 27, new Color(0.1f, 0.2f, 0.45f), alignment, 0, 22, 440, 40);
            text.fontStyle = FontStyles.Bold;
            Image("Track", parent, Sprite("HUD 4x/HP hero"), 0, -16, 440, 16).color = new Color(0.86f, 0.84f, 0.8f);
            fill = Image("Fill", parent, Sprite("HUD 4x/HP hero 2"), 0, -16, 440, 16);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
        }

        private static Button BuildPull(Transform parent, string name, float x, string sprite, string label, Color color, out Image icon, out TMP_Text price)
        {
            Button button = LabelButton(name, parent, Sprite(sprite), x, 0, 330, 98, label, color, 33, out _);
            // Hai bông hoa nhỏ hai bên chữ như bản thiết kế.
            foreach (float side in new[] { -132f, 132f }) Image("Flower", button.transform, Sprite("HUD 4x/Icon card"), side, 0, 26, 26);
            icon = Image("PriceIcon", button.transform, TicketIcon, -28, 82, 56, 56);
            icon.preserveAspect = true;
            price = Text("Price", button.transform, Serif, 30, new Color(0.1f, 0.2f, 0.45f), TextAlignmentOptions.Left, 60, 82, 110, 44);
            price.fontStyle = FontStyles.Bold;
            return button;
        }

        private static void Pull(SerializedProperty property, Button button, Image icon, TMP_Text price, int count)
        {
            property.FindPropertyRelative("Button").objectReferenceValue = button;
            property.FindPropertyRelative("PriceIcon").objectReferenceValue = icon;
            property.FindPropertyRelative("PriceText").objectReferenceValue = price;
            property.FindPropertyRelative("Count").intValue = count;
        }

        /// <summary>Ví và thanh bảo hiểm có ở cả màn chính lẫn màn kết quả.</summary>
        private static void Append(Screen_Summon screen, TMP_Text tickets, TMP_Text crystals, TMP_Text pity, Image fill)
        {
            var serialized = new SerializedObject(screen);
            foreach (var (name, value) in new (string, Object)[] { ("ticketTexts", tickets), ("crystalTexts", crystals), ("pityTexts", pity), ("pityFills", fill) })
            {
                SerializedProperty list = serialized.FindProperty(name);
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Shrink(TMP_Text text, float min, float max)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
        }
    }
}
