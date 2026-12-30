using System;
using Dylanng;
using Game.Audio;
using Game.Data.Item;
using Game.Managers.Item;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.Inventory
{
    /// <summary>Một ô vật phẩm. Trang bị có dải góc và sao, vật phẩm khác có thanh số lượng, ô trống có tên ô.</summary>
    public class ItemCellView : MonoBehaviour
    {
        private const float DimmedAlpha = 0.4f;
        private const int MaxStars = 5;

        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private TMP_Text ribbonText;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private GameObject stars;
        [SerializeField] private Image starFill;
        [SerializeField] private GameObject selectedMark;

        [Header("--- KHUNG ---")]
        [Tooltip("Theo thứ tự ItemRarity")]
        [SerializeField] private Sprite[] rarityFrames;
        [SerializeField] private Sprite materialFrame;
        [SerializeField] private Sprite currencyFrame;
        [SerializeField] private Sprite emptyFrame;

        private Action _onClick;

        private void Awake()
        {
            button.onClick.AddListener(() => _onClick?.Invoke());
            UiClickSound.SetKey(button, SoundKeys.UiClick);
        }

        public void BindItem(BaseItemData item, int count, Action onClick)
        {
            bool isEquipment = item is EquipmentItemData;
            Sprite sprite = ServiceLocator.Get<ItemDataManager>().GetItemSprite(item.ItemId);

            _onClick = onClick;
            frame.sprite = isEquipment ? rarityFrames[Mathf.Min((int)item.Rarity, rarityFrames.Length - 1)]
                : item.Type == ItemType.Currency ? currencyFrame : materialFrame;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            amountText.text = isEquipment ? string.Empty : count.ToString("N0");
            ribbonText.text = isEquipment && count > 1 ? $"x{count}" : string.Empty;
            stars.SetActive(isEquipment);
            starFill.fillAmount = ((int)item.Rarity + 1f) / MaxStars;
            emptyText.text = string.Empty;
        }

        public void BindEmpty(string label, Action onClick)
        {
            _onClick = onClick;
            frame.sprite = emptyFrame;
            icon.enabled = false;
            amountText.text = ribbonText.text = string.Empty;
            stars.SetActive(false);
            emptyText.text = label;
        }

        public void SetSelected(bool isSelected) => selectedMark.SetActive(isSelected);

        public void SetDimmed(bool isDimmed) => group.alpha = isDimmed ? DimmedAlpha : 1f;
    }
}
