using System.Collections.Generic;
using Dylanng;
using Game.Events;
using TMPro;
using UnityEngine;

namespace Game.UIs.Hud
{
    /// <summary>Hiện lần lượt các thông báo nhiệm vụ ở phía trên màn hình.</summary>
    public sealed class QuestToastWidget : MonoBehaviour
    {
        private const float ShowDuration = 3f;
        private const float FadeDuration = 0.25f;

        [SerializeField] private CanvasGroup content;
        [SerializeField] private TMP_Text header;
        [SerializeField] private TMP_Text body;

        private readonly Queue<QuestToastEvent> _queue = new Queue<QuestToastEvent>();
        private float _remaining;

        // Nhận thông báo cả khi HUD đang ẩn (mở Shop) nên đăng ký theo vòng đời của object.
        private void Awake()
        {
            content.alpha = 0f;
            EventBus.Subscribe<QuestToastEvent>(OnToast);
        }

        private void OnDestroy() => EventBus.Unsubscribe<QuestToastEvent>(OnToast);

        private void OnToast(QuestToastEvent evt) => _queue.Enqueue(evt);

        private void Update()
        {
            if (_remaining <= 0f)
            {
                if (_queue.Count == 0) return;

                QuestToastEvent toast = _queue.Dequeue();
                header.text = toast.Header;
                body.text = toast.Body;
                _remaining = ShowDuration;
            }

            _remaining -= Time.unscaledDeltaTime;
            float shown = ShowDuration - _remaining;
            content.alpha = Mathf.Clamp01(Mathf.Min(shown, _remaining) / FadeDuration);
        }
    }
}
