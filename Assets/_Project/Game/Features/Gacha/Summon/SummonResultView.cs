using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Game.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gacha.UI
{
    /// <summary>Màn kết quả: thẻ bay vào, lá quý nhất ở giữa bùng sáng lộ bậc, rồi người chơi lật từng lá.</summary>
    public class SummonResultView : MonoBehaviour
    {
        private const float FlyTime = 0.9f;
        private const float FlyStagger = 0.035f;
        private const float FlyDistance = 1500f;
        private const float HighlightScale = 1.15f;

        [SerializeField] private SummonCardView[] cards;
        [SerializeField] private CanvasGroup footer;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;

        [Header("--- LỘ LÁ GIỮA ---")]
        [SerializeField] private RectTransform burstRoot;
        [SerializeField] private Image burstFlash;
        [SerializeField] private Image burstRays;
        [SerializeField] private Image burstDust;
        [Tooltip("Ảnh lóe theo thứ tự GachaTier")]
        [SerializeField] private Sprite[] burstSprites;
        [Tooltip("Quầng sau lá giữa theo thứ tự GachaTier, để trống là không có")]
        [SerializeField] private Sprite[] glowSprites;

        private readonly List<SummonCardView> _active = new List<SummonCardView>();
        private Sequence _sequence;
        private Action _onClosed;

        private void Awake()
        {
            confirmButton.onClick.AddListener(OnConfirmClicked);
            foreach (SummonCardView card in cards) card.Revealed += RefreshConfirm;
        }

        private void OnDestroy() => _sequence.Kill();

        public void Show(IReadOnlyList<GachaPull> pulls, Action onClosed)
        {
            _onClosed = onClosed;
            _sequence.Kill();
            gameObject.SetActive(true);

            // Lá quý nhất luôn nằm ở ô đầu, các lá còn lại giữ thứ tự rút.
            GachaPull best = pulls.OrderByDescending(pull => pull.Drop.Tier).First();
            List<GachaPull> ordered = pulls.Where(pull => pull != best).Prepend(best).ToList();

            footer.alpha = 0f;
            confirmButton.interactable = false;
            confirmButton.transform.localScale = Vector3.zero;
            SetBurst(0f, 0.2f);

            _active.Clear();
            _sequence = DOTween.Sequence().SetUpdate(true);
            Vector2[] slots = GetSlots(ordered.Count);
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].gameObject.SetActive(i < ordered.Count);
                if (i >= ordered.Count) continue;

                cards[i].Bind(ordered[i]);
                _active.Add(cards[i]);
                FlyIn(cards[i], slots[i], i);
            }

            float landed = FlyTime + FlyStagger * (ordered.Count - 1) + 0.25f;
            HighlightBest(cards[0], best.Drop.Tier, slots[0], landed);

            _sequence.Insert(landed + 0.7f, footer.DOFade(1f, 0.4f));
            _sequence.InsertCallback(landed + 0.9f, () =>
            {
                foreach (SummonCardView card in _active) card.SetInteractable(true);
                confirmButton.interactable = true;
                RefreshConfirm();
            });
            _sequence.Insert(landed + 0.9f, confirmButton.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
        }

        public void Hide()
        {
            _sequence.Kill();
            gameObject.SetActive(false);
        }

        /// <summary>Ô đầu ở giữa hàng trên. Hàng trên có 5 ô, hàng dưới 5 ô.</summary>
        private static Vector2[] GetSlots(int count)
        {
            if (count == 1) return new[] { new Vector2(0f, 10f) };

            const float top = 165f, bottom = -190f, near = 270f, far = 510f;
            return new[]
            {
                new Vector2(0f, top),
                new Vector2(-near, top), new Vector2(near, top), new Vector2(-far, top), new Vector2(far, top),
                new Vector2(0f, bottom),
                new Vector2(-near, bottom), new Vector2(near, bottom), new Vector2(-far, bottom), new Vector2(far, bottom)
            };
        }

        private void FlyIn(SummonCardView card, Vector2 slot, int index)
        {
            RectTransform rect = card.Rect;
            Vector2 direction = new Vector2(slot.x * 0.8f, slot.y >= 0f ? 400f : -400f).normalized;
            rect.anchoredPosition = slot + direction * FlyDistance;
            rect.localScale = Vector3.one;
            rect.localEulerAngles = new Vector3(UnityEngine.Random.Range(-70f, 70f), UnityEngine.Random.Range(-75f, 75f), UnityEngine.Random.Range(-160f, 160f));

            float at = index * FlyStagger;
            _sequence.Insert(at, rect.DOAnchorPos(slot, FlyTime).SetEase(Ease.OutCubic));
            _sequence.Insert(at, rect.DOLocalRotate(Vector3.zero, FlyTime + 0.1f).SetEase(Ease.OutCubic));
        }

        private void HighlightBest(SummonCardView card, GachaTier tier, Vector2 slot, float at)
        {
            // Bay vào như thẻ thường, tới lúc lóe sáng mới lộ bậc.
            card.SetBack(tier == GachaTier.Silver ? GachaTier.Silver : GachaTier.Blue);
            card.transform.SetAsLastSibling();
            burstRoot.anchoredPosition = slot;

            // Tia sáng và bụi vàng chỉ dành cho Hero.
            bool isGold = tier == GachaTier.Gold;
            burstFlash.sprite = burstSprites[(int)tier];
            burstRays.gameObject.SetActive(isGold);
            burstDust.gameObject.SetActive(isGold);

            _sequence.Insert(at, burstFlash.DOFade(1f, 0.18f));
            _sequence.Insert(at, burstFlash.rectTransform.DOScale(1.3f, 0.3f).SetEase(Ease.OutQuad));
            _sequence.Insert(at, burstRays.DOFade(1f, 0.18f));
            _sequence.Insert(at, burstRays.rectTransform.DOScale(1.2f, 0.7f).SetEase(Ease.OutCubic));
            _sequence.Insert(at, burstDust.DOFade(1f, 0.25f));
            _sequence.Insert(at, burstDust.rectTransform.DOScale(1.3f, 1.2f).SetEase(Ease.OutCubic));
            _sequence.InsertCallback(at + 0.18f, () =>
            {
                card.SetBack(tier);
                card.ShowGlow(glowSprites[(int)tier]);
                GameSound.Play2D(isGold ? SoundKeys.GachaRare : SoundKeys.GachaNormal);
            });
            _sequence.Insert(at + 0.1f, card.Rect.DOScale(HighlightScale, 0.35f).SetEase(Ease.OutBack));
            foreach (Image image in new[] { burstFlash, burstRays, burstDust }) _sequence.Insert(at + 0.35f, image.DOFade(0f, 0.7f));
        }

        private void SetBurst(float alpha, float scale)
        {
            foreach (Image image in new[] { burstFlash, burstRays, burstDust })
            {
                Color color = image.color;
                color.a = alpha;
                image.color = color;
                image.rectTransform.localScale = Vector3.one * scale;
            }
        }

        private void RefreshConfirm() => confirmLabel.text = _active.All(card => card.IsRevealed) ? "Xác nhận" : "Lật tất cả";

        private void OnConfirmClicked()
        {
            if (_active.Any(card => !card.IsRevealed))
            {
                foreach (SummonCardView card in _active) card.Reveal();
                return;
            }

            Hide();
            _onClosed?.Invoke();
        }
    }
}
