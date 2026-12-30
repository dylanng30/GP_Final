using Game.Utilities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Audio
{
    /// <summary>Tiếng bấm của một nút. UiAudio tự gắn cho mọi nút, chỗ nào cần tiếng khác thì gọi SetKey trước hoặc sau đều được.</summary>
    [DisallowMultipleComponent]
    public sealed class UiClickSound : MonoBehaviour, IPointerClickHandler
    {
        public string Key = SoundKeys.UiClick;

        /// <summary>Key rỗng là nút im lặng, dùng khi hành động của nút đã có tiếng riêng.</summary>
        public static void SetKey(Selectable button, string key)
        {
            if (button != null) GetOrAdd(button.gameObject).Key = key;
        }

        public static void AttachTo(GameObject root)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true)) GetOrAdd(button.gameObject);
            foreach (CustomToggle toggle in root.GetComponentsInChildren<CustomToggle>(true)) GetOrAdd(toggle.gameObject);
        }

        private static UiClickSound GetOrAdd(GameObject target)
        {
            return target.TryGetComponent(out UiClickSound sound) ? sound : target.AddComponent<UiClickSound>();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (TryGetComponent(out Selectable selectable) && !selectable.IsInteractable()) return;

            GameSound.Play2D(Key);
        }
    }
}
