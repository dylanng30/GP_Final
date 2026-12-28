using System.Linq;
using Dylanng;
using Game.UIs.Hud;
using Game.UIs.Popups.Quests;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor.Quests
{
    /// <summary>
    /// Gắn UI nhiệm vụ vào GameplayHud và dựng hộp thoại NPC. Menu: Tools > Elementia > Quests > Build UI.
    /// Dùng lại QuestCard_1, QuestCard_2 có sẵn. Chạy lại chỉ dựng lại các phần do tool này tạo.
    /// </summary>
    public static class QuestUiBuilder
    {
        private const string HudPrefabPath = "Assets/_Project/Game/UI_Global/GameplayHud/GameplayHud.prefab";
        private const string PopupFolder = "Assets/_Project/Game/Features/Quests/UIs/Prefabs";
        private const string PopupPath = PopupFolder + "/Popup_QuestDialogue.prefab";
        private const string UiDatabasePath = "Assets/_Project/Game/UI_Global/SOs/NewUiDatabase.asset";
        private const string PanelSpritePath = "Assets/UI Demo/2D/HUD 4x/BG.png";
        private const string DiamondSpritePath = "Assets/UI Demo/2D/HUD 4x/Icon card.png";
        private const string FontFolder = "Assets/_Project/Game/UI_Global/GameplayHud/Fonts/";

        private const string TrackerName = "QuestTracker", WaypointName = "QuestWaypoint", ToastName = "QuestToast", PromptName = "InteractButton";
        private const int CardCount = 3;

        // Góc khoét của ảnh nền rộng 70 px, thu còn khoảng 22 đơn vị để hợp với thẻ nhỏ.
        private const float PanelBorder = 70f;
        private const float PanelPixelsPerUnit = 3.2f;

        private static readonly Color Ink = new Color(0.12f, 0.27f, 0.6f);
        private static readonly Color HintColor = new Color(0.2f, 0.42f, 0.85f);
        private static readonly Color DarkInk = new Color(0.1f, 0.12f, 0.2f);
        private static readonly Color Gold = new Color(1f, 0.78f, 0.2f);

        private static Sprite _panel;
        private static TMP_FontAsset _sans, _serif;

        [MenuItem("Tools/Elementia/Quests/Build UI")]
        public static void Build()
        {
            LoadAssets();
            BuildHud();
            BuildPopup();
            AssetDatabase.SaveAssets();
            Debug.Log("[Quests] Đã dựng UI nhiệm vụ.");
        }

        private static void LoadAssets()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(PanelSpritePath);
            if (importer.spriteBorder == Vector4.zero)
            {
                importer.spriteBorder = Vector4.one * PanelBorder;
                importer.SaveAndReimport();
            }
            _panel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            _sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "IBMPlexSans-Regular TMP.asset");
            _serif = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "Fraunces_72pt-Regular TMP.asset");
        }

        // ---------------- HUD ----------------

        private static void BuildHud()
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(HudPrefabPath);
            GameObject root = scope.prefabContentsRoot;
            Transform content = root.transform.Find("Content");

            BuildWaypoint(content);
            BuildTracker(content);
            BuildToast(root, content);
            BuildPrompt(root, content);
        }

        private static void BuildTracker(Transform content)
        {
            Transform existing = content.Find(TrackerName);
            RectTransform tracker = existing != null ? (RectTransform)existing : CreateRect(TrackerName, content);
            tracker.SetSiblingIndex(content.Find("Compass").GetSiblingIndex() + 1);
            Place(tracker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(74f, -300f), new Vector2(448f, 400f));

            var layout = GetOrAdd<VerticalLayoutGroup>(tracker.gameObject);
            Configure(layout, new RectOffset(), 12f);

            var cards = new QuestCardWidget[CardCount];
            for (int i = 0; i < CardCount; i++)
            {
                string cardName = "QuestCard_" + (i + 1);
                Transform card = tracker.Find(cardName) ?? content.Find(cardName);
                if (card == null)
                {
                    card = Object.Instantiate(cards[0].gameObject, tracker).transform;
                    card.name = cardName;
                }
                card.SetParent(tracker, false);
                card.SetSiblingIndex(i);
                cards[i] = SetupCard(card);
            }

            var widget = new SerializedObject(GetOrAdd<QuestTrackerWidget>(tracker.gameObject));
            SerializedProperty list = widget.FindProperty("cards");
            list.arraySize = CardCount;
            for (int i = 0; i < CardCount; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            widget.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Thẻ co giãn theo số dòng mục tiêu, nên nền chuyển sang 9 mảnh để góc không bị méo.</summary>
        private static QuestCardWidget SetupCard(Transform card)
        {
            Transform oldHint = card.Find("Hint");
            if (oldHint != null) Object.DestroyImmediate(oldHint.gameObject);
            card.gameObject.SetActive(true);
            var background = card.GetComponent<Image>();
            SetPanel(background);
            background.raycastTarget = true;
            var button = GetOrAdd<Button>(card.gameObject);
            button.targetGraphic = background;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            Configure(GetOrAdd<VerticalLayoutGroup>(card.gameObject), new RectOffset(40, 34, 14, 16), 4f);

            var title = card.Find("Title").GetComponent<TMP_Text>();
            StyleText(title, 21f, Ink, TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            title.text = "[ Chính ]  Tên nhiệm vụ";

            var description = card.Find("Description").GetComponent<TMP_Text>();
            StyleText(description, 21f, Ink, TextAlignmentOptions.TopLeft);
            description.text = "Mục tiêu đang làm (0/3)";

            TMP_Text hint = CreateText("Hint", card, _sans, 17f, HintColor, TextAlignmentOptions.TopLeft, "Chạm để tự chạy tới");

            // Hai viên kim cương bám mép trái và phải, không tham gia xếp dòng.
            Transform[] ornaments = card.Cast<Transform>().Where(child => child.name == "Ornament").ToArray();
            for (int i = 0; i < ornaments.Length; i++)
            {
                GetOrAdd<LayoutElement>(ornaments[i].gameObject).ignoreLayout = true;
                var anchor = new Vector2(i, 0.5f);
                Place((RectTransform)ornaments[i], anchor, new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? 22f : -22f, 0f), new Vector2(20f, 20f));
            }

            var widget = GetOrAdd<QuestCardWidget>(card.gameObject);
            Assign(widget, ("title", title), ("description", description), ("hint", hint), ("button", button));
            return widget;
        }

        private static void BuildWaypoint(Transform content)
        {
            RectTransform holder = Recreate(WaypointName, content);
            holder.SetAsFirstSibling();
            Stretch(holder);

            RectTransform marker = CreateRect("Marker", holder);
            Place(marker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
            var icon = marker.gameObject.AddComponent<Image>();
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DiamondSpritePath);
            icon.color = Gold;
            icon.raycastTarget = false;

            TMP_Text distance = CreateText("Distance", marker, _sans, 22f, Color.white, TextAlignmentOptions.Center, "0 m");
            distance.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FontFolder + "IBMPlexSans-Regular Outline.mat");
            Place(distance.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(140f, 30f));

            var widget = holder.gameObject.AddComponent<QuestWaypointWidget>();
            Assign(widget, ("marker", marker), ("distanceText", distance));
        }

        private static void BuildToast(GameObject root, Transform content)
        {
            RectTransform panel = Recreate(ToastName, content);
            Place(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(760f, 0f));
            SetPanel(panel.gameObject.AddComponent<Image>());
            Configure(panel.gameObject.AddComponent<VerticalLayoutGroup>(), new RectOffset(50, 50, 16, 18), 4f);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            TMP_Text header = CreateText("Header", panel, _sans, 22f, Ink, TextAlignmentOptions.Center, "Nhiệm vụ mới");
            TMP_Text body = CreateText("Body", panel, _serif, 28f, DarkInk, TextAlignmentOptions.Center, "Tên nhiệm vụ");

            // Đặt trên gốc HUD vì Content bị tắt lúc vào game, khi thông báo đầu tiên được gửi.
            Assign(GetOrAdd<QuestToastWidget>(root), ("content", group), ("header", header), ("body", body));
        }

        private static void BuildPrompt(GameObject root, Transform content)
        {
            RectTransform rect = Recreate(PromptName, content);
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130f, 40f), new Vector2(0f, 68f));
            Button button = CreateButton(rect, out TMP_Text label, "[F]  Nói chuyện", 24f);

            // Rộng theo chữ để tên NPC dài không bị cắt.
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            Configure(layout, new RectOffset(38, 38, 0, 0), 0f);
            layout.childForceExpandHeight = true;
            layout.childForceExpandWidth = false;
            rect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            Assign(GetOrAdd<InteractPromptWidget>(root), ("button", button), ("label", label));
        }

        // ---------------- Popup ----------------

        private static void BuildPopup()
        {
            System.IO.Directory.CreateDirectory(PopupFolder);
            AssetDatabase.Refresh();

            var root = new GameObject("Popup_QuestDialogue", typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            Stretch((RectTransform)root.transform);

            // Nền trong suốt phủ kín: chặn joystick, nút đánh và là vùng chạm để đọc tiếp.
            var backdrop = root.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 0.25f);
            var advance = root.AddComponent<Button>();
            advance.transition = Selectable.Transition.None;

            RectTransform panel = CreateRect("Panel", root.transform);
            Place(panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1240f, 250f));
            Image panelImage = panel.gameObject.AddComponent<Image>();
            SetPanel(panelImage);
            panelImage.pixelsPerUnitMultiplier = 2f;

            // Ảnh nền hơi trong, lót thêm một lớp để chữ thoại dễ đọc.
            RectTransform backing = CreateRect("Backing", panel);
            Stretch(backing);
            Image backingImage = backing.gameObject.AddComponent<Image>();
            SetPanel(backingImage);
            backingImage.pixelsPerUnitMultiplier = 2f;

            TMP_Text speaker = CreateText("Speaker", panel, _sans, 28f, Ink, TextAlignmentOptions.TopLeft, "Tên NPC");
            speaker.fontStyle = FontStyles.Bold;
            Place(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -26f), new Vector2(900f, 40f));

            TMP_Text body = CreateText("Body", panel, _serif, 30f, DarkInk, TextAlignmentOptions.TopLeft, "Lời thoại");
            Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -72f), new Vector2(1112f, 130f));

            TMP_Text hint = CreateText("ContinueHint", panel, _sans, 20f, Ink, TextAlignmentOptions.BottomRight, "Chạm hoặc bấm F để tiếp tục");
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-64f, 20f), new Vector2(500f, 30f));

            RectTransform choices = CreateRect("Choices", panel);
            Place(choices, new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 16f), new Vector2(620f, 72f));
            Button decline = CreateChoice("DeclineButton", choices, new Vector2(0f, 0f), "Để sau");
            Button accept = CreateChoice("AcceptButton", choices, new Vector2(320f, 0f), "[F]  Nhận nhiệm vụ");

            var popup = root.AddComponent<Popup_QuestDialogue>();
            Assign(popup, ("speakerText", speaker), ("bodyText", body), ("continueHint", hint.gameObject), ("advanceBtn", advance),
                ("choicePanel", choices.gameObject), ("acceptBtn", accept), ("declineBtn", decline));

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PopupPath);
            Object.DestroyImmediate(root);

            var database = AssetDatabase.LoadAssetAtPath<UiDatabaseSO>(UiDatabasePath);
            var prefabPopup = prefab.GetComponent<Popup_QuestDialogue>();
            if (database.ListUI.Contains(prefabPopup)) return;

            database.ListUI.Add(prefabPopup);
            EditorUtility.SetDirty(database);
        }

        private static Button CreateChoice(string name, Transform parent, Vector2 position, string text)
        {
            RectTransform rect = CreateRect(name, parent);
            Place(rect, new Vector2(0f, 0f), new Vector2(0f, 0f), position, new Vector2(300f, 72f));
            Button button = CreateButton(rect, out TMP_Text label, text, 24f);
            Stretch(label.rectTransform);
            return button;
        }

        // ---------------- Helpers ----------------

        private static Button CreateButton(RectTransform rect, out TMP_Text label, string text, float size)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            SetPanel(image);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Phím Space và Enter không được bấm lại nút vừa chạm.
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            label = CreateText("Label", rect, _sans, size, Ink, TextAlignmentOptions.Center, text);
            return button;
        }

        private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions alignment, string text)
        {
            var label = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            StyleText(label, size, color, alignment);
            return label;
        }

        private static void StyleText(TMP_Text text, float size, Color color, TextAlignmentOptions alignment)
        {
            text.enableAutoSizing = false;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
        }

        private static void SetPanel(Image image)
        {
            image.sprite = _panel;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = PanelPixelsPerUnit;
            image.raycastTarget = false;
        }

        private static void Configure(HorizontalOrVerticalLayoutGroup layout, RectOffset padding, float spacing)
        {
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static RectTransform Recreate(string name, Transform parent)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            return CreateRect(name, parent);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") }.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component => go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();

        internal static void Assign(Object target, params (string Name, Object Value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields) serialized.FindProperty(name).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
