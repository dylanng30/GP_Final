using System;
using DG.Tweening;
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
            public string Label;
            public Sprite Back;
            public Color BackTint = Color.white;

            [Tooltip("Để trống khi ảnh mặt sau đã vẽ sẵn biểu tượng")]
            public Sprite Emblem;
            public Color EmblemTint = Color.white;
            public Color FrontTint = Color.white;
            public Color LabelColor = Color.black;
        }

        private const float FlipHalfTime = 0.16f;

        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image glow;

        [Header("--- MẶT SAU ---")]
        [SerializeField] private GameObject back;
        [SerializeField] private Image backFrame;
        [SerializeField] private Image emblem;

        [Header("--- MẶT TRƯỚC ---")]
        [SerializeField] private GameObject front;
        [SerializeField] private Image frontFrame;
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text tierText;
        [SerializeField] private TMP_Text noteText;

        [Tooltip("Theo thứ tự GachaTier")]
        [SerializeField] private TierLook[] looks;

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

            TierLook look = looks[(int)pull.Drop.Tier];
            frontFrame.color = look.FrontTint;
            art.sprite = pull.Art;
            art.enabled = pull.Art != null;
            nameText.text = pull.Name;
            tierText.text = pull.Drop.IsHero ? "Hero" : look.Label;
            tierText.color = look.LabelColor;
            noteText.text = pull.RefundCrystals > 0 ? $"Đã có, đổi {pull.RefundCrystals} tinh thể"
                : pull.Drop.Amount > 1 ? $"x{pull.Drop.Amount}" : string.Empty;

            glow.gameObject.SetActive(false);
            SetInteractable(false);
        }

        /// <summary>Đổi riêng mặt sau, để lá giữa bay vào như thẻ thường rồi mới lộ bậc thật.</summary>
        public void SetBack(GachaTier tier)
        {
            TierLook look = looks[(int)tier];
            backFrame.sprite = look.Back;
            backFrame.color = look.BackTint;
            emblem.sprite = look.Emblem;
            emblem.color = look.EmblemTint;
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
