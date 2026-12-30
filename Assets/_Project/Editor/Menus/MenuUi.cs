using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor.Menus
{
    /// <summary>Hàm dựng UI cho các màn menu. Vị trí tính từ tâm khung 1920x886 của bản thiết kế.</summary>
    internal static class MenuUi
    {
        private const string ArtRoot = "Assets/UI Demo/2D/";
        private const string FontFolder = "Assets/_Project/Game/UI_Global/GameplayHud/Fonts/";

        public static readonly Color Ink = new Color(0.12f, 0.27f, 0.6f);
        public static readonly Color DarkInk = new Color(0.1f, 0.12f, 0.2f);
        public static readonly Color GreenInk = new Color(0.1f, 0.33f, 0.17f);

        public static TMP_FontAsset Serif => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "Fraunces_72pt-Regular TMP.asset");
        public static TMP_FontAsset Sans => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontFolder + "IBMPlexSans-Regular TMP.asset");

        /// <summary>Tên file tiếng Việt có thể lưu dấu dựng sẵn hoặc dấu rời, nên so sau khi chuẩn hóa.</summary>
        public static Sprite Sprite(string path)
        {
            string full = ArtRoot + path + ".png";
            string wanted = Path.GetFileName(full).Normalize(NormalizationForm.FormC);
            string file = Directory.GetFiles(Path.GetDirectoryName(full), "*.png")
                .FirstOrDefault(candidate => Path.GetFileName(candidate).Normalize(NormalizationForm.FormC) == wanted);
            Sprite sprite = file != null ? AssetDatabase.LoadAssetAtPath<Sprite>(file.Replace('\\', '/')) : null;
            if (sprite == null) Debug.LogError("[Menus] Không tìm thấy ảnh " + full);
            return sprite;
        }

        public static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") }.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        /// <summary>Đặt theo tỉ lệ của cha, để ô vật phẩm dùng được ở nhiều cỡ.</summary>
        public static RectTransform Fraction(RectTransform rect, float centerX, float centerY, float width, float height)
        {
            rect.anchorMin = new Vector2(centerX - width / 2f, centerY - height / 2f);
            rect.anchorMax = new Vector2(centerX + width / 2f, centerY + height / 2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect) => Fraction(rect, 0.5f, 0.5f, 1f, 1f);

        public static Image Image(string name, Transform parent, Sprite sprite, float x, float y, float width, float height, bool raycast = false)
        {
            Image image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = raycast;
            return image;
        }

        public static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions alignment, float x, float y, float width, float height, string text = "")
        {
            var label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.text = text;
            label.raycastTarget = false;
            return label;
        }

        public static Button Button(string name, Transform parent, Sprite sprite, float x, float y, float width, float height)
        {
            Image image = Image(name, parent, sprite, x, y, width, height, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Phím Space và Enter không được bấm lại nút vừa chạm.
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            return button;
        }

        public static Button LabelButton(string name, Transform parent, Sprite sprite, float x, float y, float width, float height,
            string text, Color color, float size, out TMP_Text label)
        {
            Button button = Button(name, parent, sprite, x, y, width, height);
            label = Text("Label", button.transform, Serif, size, color, TextAlignmentOptions.Center, 0, 0, width, height, text);
            label.fontStyle = FontStyles.Bold;
            return button;
        }

        /// <summary>Lưới cuộn dọc, trả về khung chứa các ô.</summary>
        public static RectTransform Grid(Transform parent, float x, float y, float width, float height, float cell, float spacing, int columns)
        {
            RectTransform view = Rect("Grid", parent, x, y, width, height);
            view.gameObject.AddComponent<RectMask2D>();
            // Ảnh trong suốt để vuốt được cả ở khoảng trống giữa các ô.
            view.gameObject.AddComponent<Image>().color = Color.clear;

            RectTransform content = Rect("Content", view, 0, 0, 0, 0);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;

            var layout = content.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(cell, cell);
            layout.spacing = new Vector2(spacing, spacing);
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            return content;
        }

        /// <summary>Gán field private. Mảng object truyền dạng Object[].</summary>
        public static void Assign(Object target, params (string Name, object Value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields) Set(serialized.FindProperty(name), name, value);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(SerializedProperty property, string name, object value)
        {
            if (property == null) throw new System.ArgumentException("Không có field " + name);

            switch (value)
            {
                case Object[] list:
                    property.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                    break;
                case Color color: property.colorValue = color; break;
                case float number: property.floatValue = number; break;
                case Rect rect: property.rectValue = rect; break;
                default: property.objectReferenceValue = (Object)value; break;
            }
        }
    }
}
