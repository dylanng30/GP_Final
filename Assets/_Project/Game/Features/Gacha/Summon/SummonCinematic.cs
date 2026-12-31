using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Gacha.UI
{
    /// <summary>
    /// Đoạn diễn từ lúc bấm triệu hồi tới lúc màn trắng xóa: gợn sáng, trời tối, xoáy vàng xanh, sen nở, nổ sáng.
    /// Chạy theo thời gian thực vì màn này tạm dừng game.
    /// </summary>
    public class SummonCinematic : MonoBehaviour
    {
        // Trống trong ảnh nền rộng 719/1920 bề ngang, còn trong ảnh trống rời thì chiếm 0.892 khung ảnh.
        private const float DrumWidthRatio = 719f / 1920f / 0.892f;

        private const float DarkStart = 1.2f;
        private const float VortexStart = 1.5f;
        private const float BloomStart = 2.6f;
        private const float RaysStart = 3.5f;
        private const float BurstStart = 3.8f;
        private const float CollapseStart = 4.2f;
        private const float WhiteStart = 4.75f;
        private const float WhiteFull = 5.1f;
        private const float WhiteGone = 5.8f;

        [Header("--- NỀN ---")]
        [SerializeField] private Image darkness;
        [SerializeField] private Image drum;
        [Tooltip("Ảnh nền có sẵn trống chìm, trống sáng phải trùm khít lên đó ở mọi tỉ lệ màn hình")]
        [SerializeField] private RectTransform stageArt;
        [SerializeField] private Image whiteout;

        [Header("--- SEN ---")]
        [SerializeField] private RectTransform lotus;
        [Tooltip("Lớp cánh thứ hai phía sau, xoay ra khi sen nở")]
        [SerializeField] private Image innerPetals;
        [SerializeField] private Image lotusGlow;

        [Header("--- HIỆU ỨNG ---")]
        [SerializeField] private Image ripple;
        [SerializeField] private Image goldVortex;
        [SerializeField] private Image blueVortex;
        [SerializeField] private Image goldStars;
        [SerializeField] private Image blueStars;
        [SerializeField] private Image halo;
        [SerializeField] private Image orbitBack;
        [SerializeField] private Image orbitFront;
        [SerializeField] private Image dust;
        [SerializeField] private Image rays;
        [SerializeField] private Image sparks;
        [SerializeField] private Image shockwave;
        [SerializeField] private Image flash;

        [Tooltip("Chim lạc bay xoắn vào tâm, vệt sao chổi là con của chim")]
        [SerializeField] private CanvasGroup[] birds;

        private Sequence _sequence;

        public bool IsPlaying => _sequence != null && _sequence.IsActive();

        private void OnDestroy() => Stop();

        /// <summary>onCovered gọi đúng lúc màn trắng che kín, là lúc đổi sang màn kết quả.</summary>
        public void Play(Action onCovered, Action onFinished)
        {
            ResetState();
            gameObject.SetActive(true);
            drum.rectTransform.sizeDelta = Vector2.one * (stageArt.rect.width * DrumWidthRatio);

            _sequence = DOTween.Sequence().SetUpdate(true);
            BuildOpening();
            BuildVortex();
            BuildBloom();
            BuildBurst();

            _sequence.Insert(WhiteStart, whiteout.DOFade(1f, WhiteFull - WhiteStart).SetEase(Ease.InQuad));
            _sequence.InsertCallback(WhiteFull, () =>
            {
                HideAllButWhiteout();
                onCovered();
            });
            _sequence.Insert(WhiteFull + 0.05f, whiteout.DOFade(0f, WhiteGone - WhiteFull - 0.05f).SetEase(Ease.OutQuad));
            _sequence.OnComplete(() =>
            {
                gameObject.SetActive(false);
                onFinished?.Invoke();
            });
        }

        /// <summary>Nhảy tới lúc trắng màn, không có tác dụng nếu đã qua đoạn đó.</summary>
        public void Skip()
        {
            if (IsPlaying && _sequence.Elapsed(false) < WhiteStart) _sequence.Goto(WhiteStart, true);
        }

        public void Stop()
        {
            _sequence.Kill();
            _sequence = null;
            ResetState();
            gameObject.SetActive(false);
        }

        // ---------------- Các đoạn ----------------

        private void BuildOpening()
        {
            Appear(ripple, 0.1f, 0.35f, 1f, 0.3f, 1.15f, 1f);
            _sequence.Insert(0.85f, ripple.DOFade(0f, 0.6f));

            for (int i = 0; i < birds.Length; i++)
            {
                CanvasGroup bird = birds[i];
                float startAngle = 360f / birds.Length * i + 20f;
                _sequence.Insert(0.6f, bird.DOFade(1f, 0.5f));
                _sequence.Insert(0.6f, DOVirtual.Float(0f, 1f, 3.3f, t => PlaceBird((RectTransform)bird.transform, startAngle, t)).SetEase(Ease.InOutSine));
                _sequence.Insert(3.4f, bird.DOFade(0f, 0.4f));
            }
        }

        private static void PlaceBird(RectTransform bird, float startAngle, float t)
        {
            const float sweep = 300f;
            float angle = startAngle + sweep * t;
            float radius = Mathf.Lerp(900f, 330f, t);
            float radians = angle * Mathf.Deg2Rad;
            // Màn hình rộng nên quỹ đạo lúc ở xa bẹt theo chiều ngang.
            float squash = Mathf.Lerp(0.55f, 1f, t);
            bird.anchoredPosition = new Vector2(Mathf.Cos(radians) * radius, Mathf.Sin(radians) * radius * squash);

            float heading = angle + 90f;
            bird.localEulerAngles = new Vector3(0f, 0f, heading);
            // Bay sang trái thì lật lại để chim không ngửa bụng.
            float flap = 1f + 0.18f * Mathf.Sin(t * 60f);
            bird.localScale = new Vector3(1f, Mathf.Cos(heading * Mathf.Deg2Rad) < 0f ? -flap : flap, 1f);
        }

        private void BuildVortex()
        {
            _sequence.Insert(DarkStart, darkness.DOFade(1f, 0.75f));
            _sequence.Insert(DarkStart, drum.DOFade(1f, 0.8f));
            _sequence.Insert(DarkStart, drum.rectTransform.DOLocalRotate(new Vector3(0f, 0f, 60f), 3.6f, RotateMode.FastBeyond360).SetEase(Ease.InOutSine));

            float spinTime = CollapseStart + 0.3f - VortexStart;
            Appear(goldVortex, VortexStart, 0.6f, 1f, 1.6f, 1f, spinTime);
            Spin(goldVortex, VortexStart, 330f, spinTime);
            Appear(blueVortex, VortexStart + 0.1f, 0.7f, 0.9f, 1.8f, 1.15f, spinTime);
            Spin(blueVortex, VortexStart, 260f, spinTime);
            Appear(goldStars, VortexStart, 0.6f, 1f, 1.3f, 1f, 3f);
            Spin(goldStars, VortexStart, 70f, 3.5f);
            Appear(blueStars, VortexStart + 0.2f, 0.6f, 1f, 1.4f, 1f, 3f);
            Spin(blueStars, VortexStart, 40f, 3.5f);
            Appear(halo, VortexStart, 0.5f, 1f, 1.1f, 1f, 1f);
            Spin(halo, VortexStart, 200f, 3.4f);

            foreach (Image image in new[] { goldVortex, blueVortex }) _sequence.Insert(CollapseStart, image.DOFade(0f, 0.4f));
        }

        private void BuildBloom()
        {
            // Lớp cánh sau xoay ra khỏi lớp trước rồi khép lại vào đúng chỗ.
            _sequence.Insert(BloomStart, innerPetals.DOFade(1f, 0.2f));
            _sequence.Insert(BloomStart, innerPetals.rectTransform.DOLocalRotate(new Vector3(0f, 0f, 90f), 1f, RotateMode.FastBeyond360).SetEase(Ease.InOutCubic));
            _sequence.Insert(BloomStart, lotus.DOScale(1.1f, 0.6f).SetEase(Ease.OutBack));
            Appear(lotusGlow, BloomStart, 0.8f, 0.55f, 0.5f, 1f, 1f);
        }

        private void BuildBurst()
        {
            Appear(rays, RaysStart, 0.35f, 1f, 0.3f, 2f, 1.5f);
            Spin(rays, RaysStart, 18f, 1.6f);
            Appear(flash, BurstStart, 0.2f, 1f, 0.4f, 1.6f, 0.5f);
            Appear(sparks, BurstStart, 0.15f, 1f, 0.3f, 2.3f, 1.2f);
            Appear(dust, BurstStart, 0.3f, 1f, 0.5f, 1.8f, 1.3f);
            Appear(orbitBack, BurstStart, 0.25f, 1f, 0.4f, 1.25f, 0.9f);
            Appear(orbitFront, BurstStart, 0.25f, 1f, 0.4f, 1.25f, 0.9f);

            // Hoa thu lại thành một ngôi sao trước khi sóng sáng quét ra.
            _sequence.Insert(CollapseStart, lotus.DOScale(0.1f, 0.5f).SetEase(Ease.InBack));
            _sequence.Insert(CollapseStart, flash.rectTransform.DOScale(0.7f, 0.45f).SetEase(Ease.InOutQuad));
            _sequence.Insert(CollapseStart + 0.45f, flash.rectTransform.DOScale(4f, 0.5f).SetEase(Ease.InQuad));
            Appear(shockwave, CollapseStart + 0.4f, 0.1f, 1f, 0.15f, 2.6f, 0.5f);
        }

        // ---------------- Phần dùng chung ----------------

        private void Appear(Image image, float at, float fadeTime, float alpha, float fromScale, float toScale, float scaleTime)
        {
            image.rectTransform.localScale = Vector3.one * fromScale;
            _sequence.Insert(at, image.DOFade(alpha, fadeTime));
            _sequence.Insert(at, image.rectTransform.DOScale(toScale, scaleTime).SetEase(Ease.OutCubic));
        }

        private void Spin(Image image, float at, float degrees, float time) =>
            _sequence.Insert(at, image.rectTransform.DOLocalRotate(new Vector3(0f, 0f, degrees), time, RotateMode.FastBeyond360).SetEase(Ease.Linear));

        private Image[] Effects => new[]
        {
            darkness, drum, innerPetals, lotusGlow, ripple, goldVortex, blueVortex, goldStars, blueStars,
            halo, orbitBack, orbitFront, dust, rays, sparks, shockwave, flash
        };

        private void HideAllButWhiteout()
        {
            foreach (Image image in Effects) SetAlpha(image, 0f);
            foreach (CanvasGroup bird in birds) bird.alpha = 0f;
            lotus.localScale = Vector3.one;
        }

        private void ResetState()
        {
            _sequence.Kill();
            HideAllButWhiteout();
            SetAlpha(whiteout, 0f);
            foreach (Image image in Effects) image.rectTransform.localEulerAngles = Vector3.zero;
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
