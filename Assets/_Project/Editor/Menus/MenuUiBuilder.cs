using System.Linq;
using Dylanng;
using Game.UIs.Hud;
using Game.UIs.Screens.Hero;
using Game.UIs.Screens.Inventory;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Game.Editor.Menus.MenuUi;

namespace Game.Editor.Menus
{
    /// <summary>
    /// Dựng prefab túi đồ, màn Heroes, chi tiết hero theo các scene trong Assets/UI Demo, và gắn nút vào HUD.
    /// Menu: Tools > Elementia > Menus > Build UI. Chạy lại sẽ dựng lại ba prefab màn hình từ đầu.
    /// </summary>
    public static class MenuUiBuilder
    {
        private const string HudPath = "Assets/_Project/Game/UI_Global/GameplayHud/GameplayHud.prefab";
        private const string UiDatabasePath = "Assets/_Project/Game/UI_Global/SOs/NewUiDatabase.asset";
        private const string VisualSetPath = "Assets/_Project/Game/UI_Global/GameplayHud/ElementVisualSet.asset";
        private const string InventoryFolder = "Assets/_Project/Game/Features/Inventory/UIs/Prefabs";
        private const string HeroFolder = "Assets/_Project/Game/Features/Hero/UIs/Prefabs";
        private const string BagButtonName = "BagButton";

        // Thiết kế rộng 1920x886. Phóng 1.1 lần thì vừa khít bề ngang màn 16:9 và lấp thêm chiều cao.
        private const float FrameScale = 1.1f;

        private static ItemCellView _cell;
        private static ElementVisualSetSO _visuals;

        [MenuItem("Tools/Elementia/Menus/Build UI")]
        public static void Build()
        {
            System.IO.Directory.CreateDirectory(InventoryFolder);
            AssetDatabase.Refresh();
            _visuals = AssetDatabase.LoadAssetAtPath<ElementVisualSetSO>(VisualSetPath);

            _cell = BuildCell();
            Register(BuildInventory(), InventoryFolder + "/Screen_Inventory.prefab");
            Register(BuildHeroes(), HeroFolder + "/Screen_HeroCollection.prefab");
            Register(BuildDetail(), HeroFolder + "/Screen_HeroDetail.prefab");
            BuildHudButtons();
            AssetDatabase.SaveAssets();
            Debug.Log("[Menus] Đã dựng túi đồ, màn Heroes và nút trên HUD.");
        }

        internal static void Register(UIScreen screen, string path)
        {
            System.Type type = screen.GetType();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(screen.gameObject, path);
            Object.DestroyImmediate(screen.gameObject);

            var database = AssetDatabase.LoadAssetAtPath<UiDatabaseSO>(UiDatabasePath);
            database.ListUI.RemoveAll(ui => ui == null || ui.GetType() == type);
            database.ListUI.Add((UIBase)prefab.GetComponent(type));
            EditorUtility.SetDirty(database);
        }

        // ---------------- HUD ----------------

        private static void BuildHudButtons()
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(HudPath);
            Transform content = scope.prefabContentsRoot.transform.Find("Content");
            Transform menuPanel = content.Find("MenuPanel");

            // Túi đồ và Heroes luôn hiện cạnh nút menu như thiết kế, trong menu chỉ còn Shop.
            var heroes = (RectTransform)(menuPanel.Find("HerosButton") ?? content.Find("HerosButton"));
            heroes.SetParent(content, false);
            heroes.SetSiblingIndex(menuPanel.GetSiblingIndex());

            Transform oldBag = content.Find(BagButtonName);
            if (oldBag != null) Object.DestroyImmediate(oldBag.gameObject);
            var bag = (RectTransform)Object.Instantiate(heroes.gameObject, content).transform;
            bag.name = BagButtonName;
            bag.SetSiblingIndex(menuPanel.GetSiblingIndex());
            bag.anchoredPosition = heroes.anchoredPosition + new Vector2(-139f, 0f);
            bag.Find("Icon").GetComponent<Image>().sprite = Sprite("HUD 4x/White Icon");

            ((RectTransform)menuPanel.Find("ShopButton")).anchoredPosition = heroes.anchoredPosition + new Vector2(-278f, 0f);
            Assign(scope.prefabContentsRoot.GetComponent<GameplayHud>(), ("bagBtn", bag.GetComponent<Button>()));
        }

        // ---------------- Phần dùng chung ----------------

        private static T CreateScreen<T>(string background, out RectTransform frame, out Button close, float closeX, float closeY) where T : UIScreen
        {
            RectTransform root = Stretch(Rect(typeof(T).Name, null, 0, 0, 0, 0));
            Image art = Image("Background", root, Sprite(background), 0, 0, 1920, 886, true);
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.sprite.rect.width / art.sprite.rect.height;

            frame = Rect("Frame", root, 0, 0, 1920, 886);
            frame.localScale = Vector3.one * FrameScale;

            close = Button("CloseButton", frame, Sprite("Component/Button/Button back"), closeX, closeY, 73, 73);
            Image("Icon", close.transform, Sprite("Component/Button/Icon back"), 0, 0, 36, 36);
            return root.gameObject.AddComponent<T>();
        }

        private static ItemCellView BuildCell()
        {
            RectTransform root = Rect("ItemCell", null, 0, 0, 120, 120);
            RectTransform Part(string name, float x, float y, float width, float height) =>
                Fraction(Rect(name, root, 0, 0, 0, 0), x, y, width, height);

            Image glow = Part("Selected", 0.5f, 0.5f, 1.25f, 1.25f).gameObject.AddComponent<Image>();
            glow.sprite = Sprite("Iventory 4x/Select FX");
            glow.raycastTarget = false;

            Image frame = Part("Frame", 0.5f, 0.5f, 1f, 1f).gameObject.AddComponent<Image>();
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

            Image icon = Part("Icon", 0.5f, 0.57f, 0.68f, 0.68f).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            RectTransform stars = Part("Stars", 0.5f, 0.13f, 0.72f, 0.14f);
            Image starEmpty = stars.gameObject.AddComponent<Image>();
            starEmpty.sprite = Sprite("Iventory 4x/Star");
            starEmpty.raycastTarget = false;
            Image starFill = Stretch(Rect("Fill", stars, 0, 0, 0, 0)).gameObject.AddComponent<Image>();
            starFill.sprite = Sprite("Iventory 4x/Star Gold");
            starFill.type = UnityEngine.UI.Image.Type.Filled;
            starFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            starFill.raycastTarget = false;

            TMP_Text amount = CellText(root, "Amount", 0.5f, 0.19f, 0.9f, 0.15f, Color.white);
            TMP_Text ribbon = CellText(root, "Ribbon", 0.2f, 0.82f, 0.36f, 0.2f, Color.white);
            ribbon.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            TMP_Text empty = CellText(root, "Empty", 0.5f, 0.5f, 0.86f, 0.4f, Ink);

            var view = root.gameObject.AddComponent<ItemCellView>();
            string[] frames = { "Common", "Common", "Rare", "Epic", "Legendary", "Legendary" };
            Assign(view, ("button", button), ("group", root.gameObject.AddComponent<CanvasGroup>()), ("frame", frame), ("icon", icon),
                ("amountText", amount), ("ribbonText", ribbon), ("emptyText", empty), ("stars", stars.gameObject), ("starFill", starFill),
                ("selectedMark", glow.gameObject),
                ("rarityFrames", frames.Select(name => (Object)Sprite($"Iventory 4x/Iventory/{name} Artifact Item")).ToArray()),
                ("materialFrame", Sprite("Iventory 4x/Iventory/Card Material")),
                ("currencyFrame", Sprite("Iventory 4x/Iventory/Gold Currencies")),
                ("emptyFrame", Sprite("Detail Heros/Card item/Card Artifact Character")));

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, InventoryFolder + "/ItemCell.prefab");
            Object.DestroyImmediate(root.gameObject);
            return prefab.GetComponent<ItemCellView>();
        }

        private static TMP_Text CellText(Transform root, string name, float x, float y, float width, float height, Color color)
        {
            TMP_Text text = Text(name, root, Serif, 16, color, TextAlignmentOptions.Center, 0, 0, 0, 0);
            Fraction(text.rectTransform, x, y, width, height);
            text.enableAutoSizing = true;
            text.fontSizeMin = 8;
            text.fontSizeMax = 18;
            return text;
        }

        private static ItemCellView PlaceCell(Transform parent, float x, float y, float size)
        {
            var cell = (ItemCellView)PrefabUtility.InstantiatePrefab(_cell, parent);
            var rect = (RectTransform)cell.transform;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(size, size);
            return cell;
        }

        private static ItemDetailPanel BuildItemDetail(Transform parent, string background, float x, float y)
        {
            Image panel = Image("ItemDetail", parent, Sprite(background), x, y, 425, 630, true);
            TMP_Text message = Text("Message", panel.transform, Serif, 20, DarkInk, TextAlignmentOptions.Center, 0, 0, 340, 200);

            RectTransform content = Rect("Content", panel.transform, 0, 0, 425, 630);
            Image("Card", content, Sprite("Iventory 4x/Card name"), 0, 178, 360, 230);
            TMP_Text title = Text("Name", content, Serif, 23, Ink, TextAlignmentOptions.Center, 0, 260, 330, 56);
            title.enableAutoSizing = true;
            title.fontSizeMin = 16;
            title.fontSizeMax = 23;
            Image icon = Image("Icon", content, null, 0, 170, 124, 124);
            icon.preserveAspect = true;
            TMP_Text kind = Text("Kind", content, Sans, 17, Ink, TextAlignmentOptions.Center, 0, 86, 330, 28);
            TMP_Text names = Text("StatNames", content, Serif, 20, DarkInk, TextAlignmentOptions.TopLeft, -40, -5, 270, 110);
            TMP_Text values = Text("StatValues", content, Serif, 20, Ink, TextAlignmentOptions.TopRight, 40, -5, 270, 110);
            Text("Header", content, Serif, 20, DarkInk, TextAlignmentOptions.Left, 0, -85, 350, 30, "Mô tả").fontStyle = FontStyles.Bold;
            Image("Tick", content, Sprite("Iventory 4x/Icon/Icon tick"), -163, -117, 22, 22);
            TMP_Text description = Text("Description", content, Sans, 18, GreenInk, TextAlignmentOptions.TopLeft, 16, -158, 318, 104);
            Button action = LabelButton("ActionButton", panel.transform, Sprite("Component/Button/Button Sellect"), 0, -262, 240, 54,
                "Trang bị", Color.white, 21, out TMP_Text label);

            var view = panel.gameObject.AddComponent<ItemDetailPanel>();
            Assign(view, ("content", content.gameObject), ("messageText", message), ("nameText", title), ("kindText", kind), ("icon", icon),
                ("statNames", names), ("statValues", values), ("descriptionText", description), ("actionBtn", action), ("actionLabel", label));
            return view;
        }

        private static HeroCardView HeroCard(Transform parent, float x, float y, float height)
        {
            Button button = Button("HeroCard", parent, null, x, y, height * 0.965f, height);
            var view = button.gameObject.AddComponent<HeroCardView>();
            Assign(view, ("button", button), ("image", button.image));
            return view;
        }

        /// <summary>Tên, hệ, vai trò xếp hàng ngang theo độ dài chữ, cấp nằm dòng dưới.</summary>
        private static HeroNamePlate NamePlate(Transform parent, float x, float y, float width, float nameSize, string background)
        {
            RectTransform root = Rect("NamePlate", parent, x, y, width, 82);
            if (background != null) root.gameObject.AddComponent<Image>().sprite = Sprite(background);

            RectTransform row = Rect("Row", root, 0, 12, width - 32, 44);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 7;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childControlWidth = layout.childControlHeight = true;

            TMP_Text name = Text("Name", row, Serif, nameSize, Ink, TextAlignmentOptions.Left, 0, 0, 0, 0);
            Image element = PlateIcon(row, "ElementIcon");
            TMP_Text elementText = Text("Element", row, Serif, 17, DarkInk, TextAlignmentOptions.Left, 0, 0, 0, 0);
            Image role = PlateIcon(row, "RoleIcon");
            TMP_Text roleText = Text("Role", row, Serif, 17, DarkInk, TextAlignmentOptions.Left, 0, 0, 0, 0);
            foreach (TMP_Text text in new[] { name, elementText, roleText }) text.textWrappingMode = TextWrappingModes.NoWrap;
            name.fontStyle = FontStyles.Bold;

            TMP_Text level = Text("Level", root, Serif, 17, DarkInk, TextAlignmentOptions.Left, 0, -22, width - 32, 24);
            level.fontStyle = FontStyles.Bold;

            var view = root.gameObject.AddComponent<HeroNamePlate>();
            Assign(view, ("nameText", name), ("levelText", level), ("elementIcon", element), ("elementText", elementText),
                ("roleIcon", role), ("roleText", roleText));
            return view;
        }

        private static Image PlateIcon(Transform row, string name)
        {
            Image icon = Image(name, row, null, 0, 0, 30, 30);
            icon.preserveAspect = true;
            var size = icon.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 30;
            return icon;
        }

        // ---------------- Túi đồ ----------------

        private static UIScreen BuildInventory()
        {
            var screen = CreateScreen<Screen_Inventory>("Iventory 4x/BG Inventory", out RectTransform frame, out Button close, -812, 371);
            Sprite primary = Sprite("Component/Button/Button Sellect"), secondary = Sprite("Component/Button/Button");

            Image nav = Image("Tabs", frame, Sprite("Iventory 4x/Card Nav"), -708, -12, 298, 630);
            string[] names = { "Tất cả", "Trang bị", "Vũ khí", "Tiền tệ", "Vật phẩm" };
            var tabs = new Object[names.Length];
            var labels = new Object[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                tabs[i] = LabelButton("Tab_" + i, nav.transform, secondary, 2, 250 - 109 * i, 240, 54, names[i], Ink, 21, out TMP_Text label);
                labels[i] = label;
            }

            Image bag = Image("Bag", frame, Sprite("Iventory 4x/Card BG Item"), -77, -18, 890, 627);
            RectTransform grid = Grid(bag.transform, 0, 0, 860, 600, 118, 24, 6);
            TMP_Text empty = Text("EmptyText", bag.transform, Serif, 24, DarkInk, TextAlignmentOptions.Center, 0, 0, 700, 200);
            ItemDetailPanel detail = BuildItemDetail(frame, "Iventory 4x/Card Infor", 636, -16);

            RectTransform equip = Stretch(Rect("EquipPanel", screen.transform, 0, 0, 0, 0));
            equip.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            Image popup = Image("Popup", equip, Sprite("Iventory 4x/BG Popup"), 0, 0, 1000, 440, true);
            popup.transform.localScale = Vector3.one * FrameScale;
            Text("Title", popup.transform, Serif, 30, DarkInk, TextAlignmentOptions.Center, 0, 130, 860, 50, "Chọn hero để mặc trang bị này").fontStyle = FontStyles.Bold;
            ItemCellView item = PlaceCell(popup.transform, -349, 15, 120);
            Image("Next", popup.transform, Sprite("Iventory 4x/Icon/Icon next"), -225, 15, 40, 40);
            var cards = new Object[5];
            for (int i = 0; i < cards.Length; i++) cards[i] = HeroCard(popup.transform, -123 + 120 * i, 15, 100);
            TMP_Text replace = Text("Replace", popup.transform, Sans, 18, Ink, TextAlignmentOptions.Center, 117, -62, 640, 28);
            Button cancel = LabelButton("Cancel", popup.transform, secondary, -296, -140, 240, 54, "Hủy", Ink, 21, out _);
            Button confirm = LabelButton("Confirm", popup.transform, primary, 296, -140, 240, 54, "Trang bị", Color.white, 21, out _);
            equip.gameObject.SetActive(false);

            Assign(screen, ("visuals", _visuals), ("closeBtn", close), ("tabButtons", tabs), ("tabLabels", labels), ("tabNormal", secondary),
                ("tabSelected", primary), ("tabTextNormal", Ink), ("tabTextSelected", Color.white), ("grid", grid), ("cellPrefab", _cell),
                ("emptyText", empty), ("detail", detail), ("equipPanel", equip.gameObject), ("equipItem", item), ("heroCards", cards),
                ("replaceText", replace), ("cancelBtn", cancel), ("confirmBtn", confirm));
            return screen;
        }

        // ---------------- Màn Heroes ----------------

        private static UIScreen BuildHeroes()
        {
            var screen = CreateScreen<Screen_HeroCollection>("Heros/BG Inventory", out RectTransform frame, out Button close, -816, 370);

            const int slotCount = 3;
            var serialized = new SerializedObject(screen);
            SerializedProperty slots = serialized.FindProperty("slots");
            slots.arraySize = slotCount;
            for (int i = 0; i < slotCount; i++)
            {
                RectTransform slot = Rect("Slot_" + (i + 1), frame, -620 + 490 * i, -90, 480, 620);
                Image mark = Image("Selected", slot, Sprite("Heros/Chose"), 0, -205, 505, 354);
                Button figure = Button("Figure", slot, null, 0, 0, 480, 590);
                figure.image.preserveAspect = true;
                // preserveAspect căn ảnh theo pivot, đặt ở đáy để mọi hero đứng cùng mặt sàn.
                figure.image.rectTransform.pivot = new Vector2(0.5f, 0f);
                figure.image.rectTransform.anchoredPosition = new Vector2(0f, -310f);

                SerializedProperty view = slots.GetArrayElementAtIndex(i);
                Set(view.FindPropertyRelative("Button"), "Button", figure);
                Set(view.FindPropertyRelative("Figure"), "Figure", figure.image);
                Set(view.FindPropertyRelative("SelectedMark"), "SelectedMark", mark.gameObject);
                Set(view.FindPropertyRelative("NamePlate"), "NamePlate", NamePlate(slot, 0, 340, 470, 25, "Heros/Tittle"));
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Image panel = Image("Reserve", frame, Sprite("Heros/Khung Char"), 751, 9, 205, 497);
            TMP_Text hint = Text("Hint", panel.transform, Serif, 17, Ink, TextAlignmentOptions.Center, 0, 188, 180, 30);
            var cards = new Object[] { HeroCard(panel.transform, 0, 108, 118), HeroCard(panel.transform, 0, -18, 118) };
            Button swap = LabelButton("SwapButton", panel.transform, Sprite("Heros/Button choose-1"), 0, -112, 160, 48, "Đổi hero", Color.white, 17, out _);
            Button detail = LabelButton("DetailButton", panel.transform, Sprite("Heros/Button choose"), 0, -168, 160, 48, "Chi tiết", Ink, 17, out _);

            Assign(screen, ("visuals", _visuals), ("reserveCards", cards), ("closeBtn", close), ("swapBtn", swap), ("detailBtn", detail), ("hintText", hint));
            return screen;
        }

        // ---------------- Chi tiết hero ----------------

        private static UIScreen BuildDetail()
        {
            var screen = CreateScreen<Screen_HeroDetail>("Detail Heros/Background", out RectTransform frame, out Button close, -812, 371);

            Image figure = Image("Figure", frame, null, 160, -390, 540, 660);
            figure.preserveAspect = true;
            figure.rectTransform.pivot = new Vector2(0.5f, 0f);
            figure.rectTransform.anchoredPosition = new Vector2(160f, -400f);

            HeroNamePlate plate = NamePlate(frame, -390, 372, 580, 32, null);
            HudBar health = BuildHealthBar(frame);

            RectTransform overview = Rect("Overview", frame, 0, 0, 1920, 886);
            RectTransform skill = Rect("Skill", frame, 0, 0, 1920, 886);
            RectTransform equipment = Rect("Equipment", frame, 0, 0, 1920, 886);
            BuildTabs(screen, frame, overview, skill, equipment);
            BuildOverview(screen, overview);
            BuildSkills(screen, skill);
            BuildEquipment(screen, equipment);

            Assign(screen, ("visuals", _visuals), ("closeBtn", close), ("namePlate", plate), ("healthBar", health), ("figure", figure));
            return screen;
        }

        private static HudBar BuildHealthBar(Transform frame)
        {
            const float width = 394f;
            Image track = Image("HealthBar", frame, Sprite("Detail Heros/HP/HP fire 1"), -466, 317, width, 10);
            Image fill = Image("Fill", track.transform, Sprite("Detail Heros/HP/HP fire 2"), 0, 0, width, 10);
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = Vector2.zero;
            TMP_Text value = Text("Value", track.transform, Sans, 18, DarkInk, TextAlignmentOptions.Left, 272, 0, 130, 26);

            var bar = track.gameObject.AddComponent<HudBar>();
            Assign(bar, ("fill", fill.rectTransform), ("fullWidth", width), ("minWidth", 4f), ("valueText", value));
            return bar;
        }

        private static void BuildTabs(Screen_HeroDetail screen, Transform frame, params RectTransform[] contents)
        {
            // Ảnh nút có chữ tiếng Anh vẽ sẵn bên dưới, nên chỉ lấy phần icon và viết nhãn riêng.
            var normalUv = new Rect(0.2f, 0.26f, 0.6f, 0.58f);
            var selectedUv = new Rect(0.12f, 0.245f, 0.76f, 0.688f);
            (string Label, string Normal, string Selected)[] rows =
            {
                ("Tổng quan", "Button-7", "Button-6"), ("Kỹ năng", "Button-4", "Button-5"), ("Trang bị", "Button-2", "Button-3")
            };

            Image nav = Image("Tabs", frame, Sprite("Detail Heros/Nav button/Background Nav"), -802, 34, 125, 480);
            var serialized = new SerializedObject(screen);
            SerializedProperty tabs = serialized.FindProperty("tabs");
            tabs.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                Button button = Button("Tab_" + i, nav.transform, null, 0, 145 - 145 * i, 120, 130);
                button.image.color = Color.clear;
                var icon = Rect("Icon", button.transform, 0, 16, 92, 92).gameObject.AddComponent<RawImage>();
                icon.raycastTarget = false;
                Text("Label", button.transform, Serif, 19, Ink, TextAlignmentOptions.Center, 0, -46, 122, 28, rows[i].Label).fontStyle = FontStyles.Bold;

                SerializedProperty tab = tabs.GetArrayElementAtIndex(i);
                Set(tab.FindPropertyRelative("Button"), "Button", button);
                Set(tab.FindPropertyRelative("Icon"), "Icon", icon);
                Set(tab.FindPropertyRelative("Normal"), "Normal", Sprite("Detail Heros/Nav button/" + rows[i].Normal).texture);
                Set(tab.FindPropertyRelative("Selected"), "Selected", Sprite("Detail Heros/Nav button/" + rows[i].Selected).texture);
                Set(tab.FindPropertyRelative("NormalUv"), "NormalUv", normalUv);
                Set(tab.FindPropertyRelative("SelectedUv"), "SelectedUv", selectedUv);
                Set(tab.FindPropertyRelative("Content"), "Content", contents[i].gameObject);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildOverview(Screen_HeroDetail screen, Transform root)
        {
            string[] names = { "Máu", "Công", "Thủ", "Tốc độ", "Tỉ lệ chí mạng", "Sát thương chí mạng" };
            var values = new Object[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Image row = Image("Stat_" + i, root, Sprite("Detail Heros/Chỉ sổ"), -415, 262 - 44 * i, 503, 34);
                Text("Name", row.transform, Serif, 21, DarkInk, TextAlignmentOptions.Left, 20, 0, 400, 32, names[i]).fontStyle = FontStyles.Bold;
                values[i] = Text("Value", row.transform, Serif, 21, Ink, TextAlignmentOptions.Right, 110, 0, 260, 32);
            }

            Image panel = Image("Heroes", root, Sprite("Detail Heros/Card char"), 725, 6, 198, 830);
            var cards = new Object[5];
            for (int i = 0; i < cards.Length; i++) cards[i] = HeroCard(panel.transform, 0, 280 - 140 * i, 125);
            Assign(screen, ("statValues", values), ("heroCards", cards));
        }

        private static void BuildSkills(Screen_HeroDetail screen, Transform root)
        {
            Sprite normal = Sprite("Detail Heros/Card skill"), selected = Sprite("Detail Heros/Card skil choose");
            var serialized = new SerializedObject(screen);
            SerializedProperty rows = serialized.FindProperty("skillRows");
            rows.arraySize = 3;
            for (int i = 0; i < rows.arraySize; i++)
            {
                Button button = Button("Skill_" + i, root, normal, -479, 231 - 95 * i, 376, 77);
                Image icon = Image("Icon", button.transform, null, -143, 0, 56, 56);
                icon.preserveAspect = true;
                TMP_Text name = Text("Name", button.transform, Serif, 20, Ink, TextAlignmentOptions.Left, 36, 14, 260, 30);
                TMP_Text info = Text("Info", button.transform, Serif, 17, DarkInk, TextAlignmentOptions.Left, 36, -15, 260, 26);

                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                Set(row.FindPropertyRelative("Button"), "Button", button);
                Set(row.FindPropertyRelative("Icon"), "Icon", icon);
                Set(row.FindPropertyRelative("Name"), "Name", name);
                Set(row.FindPropertyRelative("Info"), "Info", info);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Image panel = Image("SkillDetail", root, Sprite("Detail Heros/Rectangle 39952"), 645, 11, 412, 600);
            TMP_Text title = Text("Name", panel.transform, Serif, 25, Ink, TextAlignmentOptions.Left, 0, 255, 350, 40);
            title.fontStyle = FontStyles.Bold;
            TMP_Text description = Text("Description", panel.transform, Sans, 20, GreenInk, TextAlignmentOptions.TopLeft, 0, -25, 350, 490);
            Assign(screen, ("skillNormal", normal), ("skillSelected", selected), ("skillName", title), ("skillDescription", description));
        }

        private static void BuildEquipment(Screen_HeroDetail screen, Transform root)
        {
            Image slotPanel = Image("Slots", root, Sprite("Detail Heros/Card item"), -416, 225, 500, 120);
            var cells = new Object[5];
            for (int i = 0; i < cells.Length; i++) cells[i] = PlaceCell(slotPanel.transform, -188 + 94 * i, 0, 84);

            Image bag = Image("Bag", root, Sprite("Detail Heros/Union"), -416, -60, 500, 400);
            RectTransform grid = Grid(bag.transform, 0, 0, 476, 376, 82, 12, 5);
            TMP_Text empty = Text("EmptyText", bag.transform, Serif, 20, DarkInk, TextAlignmentOptions.Center, 0, 0, 420, 100);
            ItemDetailPanel detail = BuildItemDetail(root, "Detail Heros/Rectangle 39952", 645, 0);
            Assign(screen, ("slotCells", cells), ("grid", grid), ("cellPrefab", _cell), ("emptyText", empty), ("itemDetail", detail));
        }
    }
}
