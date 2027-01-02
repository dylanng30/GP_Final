using System;
using DG.Tweening;
using Game.Data.Item;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gacha.UI
{
    /// <summary>Một lá bài kết quả: bay vào với mặt sau, chạm thì lật ra phần thưởng.</summary>
    public class SummonCardView : MonoBehaviour
    {
        [Serializable]
        public class TierLook
        {
            public Sprite Back;
            public Color BackTint = Color.white;

            [Tooltip("Để trống khi ảnh mặt sau đã vẽ sẵn biểu tượng")]
            public Sprite Emblem;
        }

        private const float FlipHalfTime = 0.16f;
        private const int MaxStars = 5;

        // Ảnh ô được xuất gấp 4 lần cỡ thiết kế. Khung có thanh số lượng kèm viền sáng nên ảnh to hơn các khung khác.
        private const float SlotArtScale = 0.25f;
        private const float SlotY = 16f;

        // Khung trong ảnh này nằm thấp hơn tâm ảnh, nâng lên để các ô thẳng hàng.
        private const float AmountSlotY = 25f;

        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image glow;

        [Header("--- MẶT SAU ---")]
        [SerializeField] private GameObject back;
        [SerializeField] private Image backFrame;
        [SerializeField] private Image emblem;

        [Tooltip("Theo thứ tự GachaTier")]
        [SerializeField] private TierLook[] looks;

        [Header("--- MẶT TRƯỚC ---")]
        [SerializeField] private GameObject front;
        [SerializeField] private Image slot;
        [SerializeField] private Image icon;
        [SerializeField] private GameObject stars;
        [SerializeField] private Image starFill;
        [SerializeField] private TMP_Text ribbonText;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text noteText;

        [Tooltip("Khung có dải góc, theo thứ tự ItemRarity")]
        [SerializeField] private Sprite[] rarityFrames;
        [Tooltip("Khung có thanh số lượng, cho tiền tệ và vật phẩm tiêu hao")]
        [SerializeField] private Sprite amountFrame;

        private Tween _flip;

        public bool IsRevealed { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        public event Action Revealed;

        private void Awake() => button.onClick.AddListener(Reveal);

        private void OnDestroy() => _flip.Kill();

        public void Bind(GachaPull pull)
        {
            _flip.Kill();
            IsRevealed = false;
            ShowFace(false);
            SetBack(pull.Drop.Tier);
            BindSlot(pull);
            nameText.text = pull.Name;
            noteText.text = pull.RefundCrystals > 0 ? $"Đổi {pull.RefundCrystals} tinh thể" : string.Empty;

            glow.gameObject.SetActive(false);
            SetInteractable(false);
        }

        /// <summary>Hero dùng chân dung có sẵn khung. Vật phẩm dùng khung theo độ hiếm, riêng đồ đếm số lượng có thanh ngang.</summary>
        private void BindSlot(GachaPull pull)
        {
            bool isItem = pull.Item != null;
            bool isCounted = isItem && pull.Item.Type is ItemType.Currency or ItemType.Consumable;

            slot.sprite = !isItem ? pull.Art
                : isCounted ? amountFrame
                : rarityFrames[Mathf.Min((int)pull.Item.Rarity, rarityFrames.Length - 1)];
            slot.enabled = slot.sprite != null;
            if (slot.enabled) slot.rectTransform.sizeDelta = slot.sprite.rect.size * SlotArtScale;
            slot.rectTransform.anchoredPosition = new Vector2(0f, isCounted ? AmountSlotY : SlotY);

            icon.sprite = pull.Art;
            icon.enabled = isItem && pull.Art != null;
            stars.SetActive(isItem && !isCounted);
            if (isItem) starFill.fillAmount = ((int)pull.Item.Rarity + 1f) / MaxStars;
            ribbonText.text = isCounted ? string.Empty : $"+{pull.Drop.Amount}";
            amountText.text = isCounted ? pull.Drop.Amount.ToString("N0") : string.Empty;
        }

        /// <summary>Đổi riêng mặt sau, để lá giữa bay vào như thẻ thường rồi mới lộ bậc thật.</summary>
        public void SetBack(GachaTier tier)
        {
            TierLook look = looks[(int)tier];
            backFrame.sprite = look.Back;
            backFrame.color = look.BackTint;
            emblem.sprite = look.Emblem;
            emblem.enabled = look.Emblem != null;
        }

        public void ShowGlow(Sprite sprite)
        {
            glow.gameObject.SetActive(sprite != null);
            glow.sprite = sprite;
        }

        public void SetInteractable(bool isInteractable) => group.blocksRaycasts = isInteractable;

        public void Reveal()
        {
            if (IsRevealed) return;

            IsRevealed = true;
            _flip = DOTween.Sequence().SetUpdate(true)
                .Append(transform.DOLocalRotate(new Vector3(0f, 90f, 0f), FlipHalfTime).SetEase(Ease.InQuad))
                .AppendCallback(() =>
                {
                    ShowFace(true);
                    // Lật tiếp từ phía bên kia để chữ mặt trước không bị ngược.
                    transform.localEulerAngles = new Vector3(0f, -90f, 0f);
                })
                .Append(transform.DOLocalRotate(Vector3.zero, FlipHalfTime).SetEase(Ease.OutQuad));
            Revealed?.Invoke();
        }

        private void ShowFace(bool isFront)
        {
            front.SetActive(isFront);
            back.SetActive(!isFront);
        }
    }
}
