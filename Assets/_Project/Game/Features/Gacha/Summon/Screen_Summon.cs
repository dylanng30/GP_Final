using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DG.Tweening;
using Dylanng;
using Game.Audio;
using Game.Managers.Item;
using Game.UIs.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gacha.UI
{
    /// <summary>Màn triệu hồi. Điều phối ba phần: màn chính, đoạn diễn và màn kết quả.</summary>
    public class Screen_Summon : UIScreen
    {
        [Serializable]
        public class PullButton
        {
            public Button Button;
            public Image PriceIcon;
            public TMP_Text PriceText;
            public int Count;
        }

        private static readonly Color NormalPrice = new Color(0.1f, 0.2f, 0.45f);
        private static readonly Color ShortPrice = new Color(0.8f, 0.2f, 0.15f);

        [SerializeField] private GachaBannerSO banner;
        [SerializeField] private ElementVisualSetSO visuals;

        [Header("--- MÀN CHÍNH ---")]
        [SerializeField] private CanvasGroup mainGroup;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button detailsButton;
        [SerializeField] private Button historyButton;
        [SerializeField] private PullButton singlePull;
        [SerializeField] private PullButton tenPull;
        [Tooltip("Nút rút tiếp ở màn kết quả, Count theo lượt vừa rút")]
        [SerializeField] private PullButton againPull;
        [SerializeField] private RectTransform lotusFloat;
        [SerializeField] private CanvasGroup toast;
        [SerializeField] private Sprite ticketIcon;
        [SerializeField] private Sprite crystalIcon;

        [Header("--- HIỆN Ở CẢ HAI MÀN ---")]
        [SerializeField] private TMP_Text[] ticketTexts;
        [SerializeField] private TMP_Text[] crystalTexts;
        [SerializeField] private TMP_Text[] pityTexts;
        [SerializeField] private Image[] pityFills;

        [Header("--- DIỄN VÀ KẾT QUẢ ---")]
        [SerializeField] private GameObject stage;
        [SerializeField] private SummonCinematic cinematic;
        [SerializeField] private Button skipButton;
        [SerializeField] private SummonResultView results;

        [Header("--- BẢNG CHI TIẾT, LỊCH SỬ ---")]
        [SerializeField] private GameObject infoPanel;
        [SerializeField] private TMP_Text infoTitle;
        [SerializeField] private TMP_Text infoBody;
        [SerializeField] private ScrollRect infoScroll;
        [SerializeField] private Button infoCloseButton;

        private PullButton[] PullButtons => new[] { singlePull, tenPull, againPull };

        private GachaService _service;
        private Tween _floatTween;
        private Tween _mainFade;
        private Tween _toastTween;

        public override void Initialize()
        {
            base.Initialize();
            _service = new GachaService(banner, visuals);

            closeButton.onClick.AddListener(() => ServiceLocator.Get<UIManager>().CloseCurrentScreen());
            detailsButton.onClick.AddListener(ShowDetails);
            historyButton.onClick.AddListener(ShowHistory);
            infoCloseButton.onClick.AddListener(() => infoPanel.SetActive(false));
            skipButton.onClick.AddListener(cinematic.Skip);
            foreach (PullButton pull in PullButtons)
            {
                PullButton captured = pull;
                captured.Button.onClick.AddListener(() => StartPull(captured.Count));
            }
        }

        public override void Show()
        {
            // Rút trong lúc quái vẫn đánh thì người chơi chết oan, nên dừng game như shop cũ.
            ServiceLocator.Get<PauseSystem>()?.SetPause(true);
            base.Show();
        }

        public override void Hide()
        {
            ServiceLocator.Get<PauseSystem>()?.SetPause(false);
            base.Hide();
        }

        protected override void OnShow()
        {
            _service.GrantStarterOnce();
            infoPanel.SetActive(false);
            toast.alpha = 0f;
            ShowMain();
            _floatTween = lotusFloat.DOAnchorPosY(lotusFloat.anchoredPosition.y + 12f, 1.8f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        protected override void OnHide()
        {
            _floatTween.Rewind();
            _floatTween.Kill();
            _mainFade.Kill();
            _toastTween.Kill();
            cinematic.Stop();
            results.Hide();
        }

        private void ShowMain()
        {
            cinematic.Stop();
            results.Hide();
            stage.SetActive(true);
            skipButton.gameObject.SetActive(false);
            _mainFade.Kill();
            mainGroup.alpha = 1f;
            mainGroup.blocksRaycasts = true;
            Refresh();
        }

        private void Refresh()
        {
            foreach (TMP_Text text in ticketTexts) text.text = _service.Tickets.ToString("N0");
            foreach (TMP_Text text in crystalTexts) text.text = _service.Crystals.ToString("N0");
            foreach (TMP_Text text in pityTexts) text.text = $"Bảo hiểm Hero   {_service.Pity}/{_service.PityLimit}";
            foreach (Image fill in pityFills) fill.fillAmount = (float)_service.Pity / _service.PityLimit;

            foreach (PullButton pull in PullButtons)
            {
                var (itemId, amount) = _service.GetPrice(pull.Count);
                pull.PriceIcon.sprite = itemId == InventoryService.SummonTicketId ? ticketIcon : crystalIcon;
                pull.PriceText.text = amount.ToString("N0");
                pull.PriceText.color = _service.CanAfford(pull.Count) ? NormalPrice : ShortPrice;
            }
        }

        private void StartPull(int count)
        {
            List<GachaPull> pulls = _service.Pull(count);
            if (pulls == null)
            {
                ShowToast();
                return;
            }

            // Thưởng đã vào save từ đây, nên thoát game giữa đoạn diễn cũng không mất.
            againPull.Count = count;
            results.Hide();
            stage.SetActive(true);
            mainGroup.blocksRaycasts = false;
            _mainFade.Kill();
            _mainFade = mainGroup.DOFade(0f, 0.4f).SetUpdate(true);
            skipButton.gameObject.SetActive(true);
            GameSound.Play2D(SoundKeys.GachaRoll);
            cinematic.Play(() =>
            {
                stage.SetActive(false);
                skipButton.gameObject.SetActive(false);
                Refresh();
                results.Show(pulls, ShowMain);
            }, null);
        }

        private void ShowToast()
        {
            GameSound.Play2D(SoundKeys.UiError);
            _toastTween.Kill();
            toast.alpha = 1f;
            _toastTween = toast.DOFade(0f, 0.4f).SetDelay(1.4f).SetUpdate(true);
        }

        private void ShowDetails()
        {
            var text = new StringBuilder();
            text.AppendLine($"Mỗi lượt tốn 1 vé, thiếu vé thì dùng {banner.CrystalsPerPull} tinh thể.");
            text.AppendLine($"Sau {banner.PityLimit - 1} lượt liên tiếp không ra Hero, lượt thứ {banner.PityLimit} chắc chắn ra Hero.");
            text.AppendLine($"Hero đã có được đổi thành {banner.DuplicateHeroCrystals} tinh thể.");

            foreach (var tier in _service.Pool.GroupBy(drop => drop.Tier).OrderByDescending(group => group.Key))
            {
                float total = tier.Sum(drop => GachaRoller.GetPercent(_service.Pool, drop));
                text.AppendLine($"\n<b>{GetTierName(tier.Key)}   {total:0.##}%</b>");
                foreach (GachaDrop drop in tier)
                {
                    string amount = drop.Amount > 1 ? $" x{drop.Amount}" : string.Empty;
                    text.AppendLine($"{_service.GetName(drop)}{amount}   {GachaRoller.GetPercent(_service.Pool, drop):0.##}%");
                }
            }
            ShowInfo("Chi tiết", text.ToString());
        }

        private void ShowHistory()
        {
            string body = _service.History.Count == 0
                ? "Chưa có lượt triệu hồi nào."
                : string.Join("\n", _service.History.Select(record => $"{record.Time}   {GetTierName(record.Tier)}   {record.Name}"));
            ShowInfo("Lịch sử", body);
        }

        private void ShowInfo(string title, string body)
        {
            infoTitle.text = title;
            infoBody.text = body;
            infoPanel.SetActive(true);
            infoScroll.verticalNormalizedPosition = 1f;
        }

        private static string GetTierName(GachaTier tier) => tier switch
        {
            GachaTier.Gold => "Hero",
            GachaTier.Blue => "Hiếm",
            _ => "Thường"
        };
    }
}
