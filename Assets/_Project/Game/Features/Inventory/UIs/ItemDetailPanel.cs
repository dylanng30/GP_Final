using System;
using Dylanng;
using Game.Data.Item;
using Game.Managers.Item;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Inventory
{
    /// <summary>Khung bên phải: tên, hình, chỉ số, mô tả của món đang chọn và một nút hành động.</summary>
    public class ItemDetailPanel : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text kindText;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text statNames;
        [SerializeField] private TMP_Text statValues;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button actionBtn;
        [SerializeField] private TMP_Text actionLabel;

        private Action _onAction;

        private void Awake() => actionBtn.onClick.AddListener(() => _onAction?.Invoke());

        public void ShowMessage(string message)
        {
            content.SetActive(false);
            actionBtn.gameObject.SetActive(false);
            messageText.text = message;
        }

        /// <summary>Không có hành động thì ẩn nút.</summary>
        public void ShowItem(BaseItemData item, string action = null, Action onAction = null)
        {
            Sprite sprite = ServiceLocator.Get<ItemDataManager>().GetItemSprite(item.ItemId);

            content.SetActive(true);
            messageText.text = string.Empty;
            nameText.text = item.ItemName;
            kindText.text = ItemText.Kind(item);
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            (statNames.text, statValues.text) = ItemText.Bonuses(item, 1);
            descriptionText.text = item.Description;

            _onAction = onAction;
            actionBtn.gameObject.SetActive(onAction != null);
            actionLabel.text = action;
        }
    }
}
