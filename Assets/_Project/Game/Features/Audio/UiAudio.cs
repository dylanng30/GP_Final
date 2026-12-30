using Dylanng;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>Tiếng mở, đóng màn hình và popup, đồng thời gắn tiếng bấm cho mọi nút do UIManager tạo ra.</summary>
    public sealed class UiAudio : MonoBehaviour
    {
        private UIManager _uiManager;

        private void Start()
        {
            _uiManager = ServiceLocator.Get<UIManager>();
            if (_uiManager == null) return;

            // HUD có sẵn dưới UIManager từ đầu, các màn hình khác được gắn khi tạo.
            UiClickSound.AttachTo(_uiManager.gameObject);
            _uiManager.UiCreated += OnUiCreated;
            _uiManager.WindowOpened += OnWindowOpened;
            _uiManager.WindowClosed += OnWindowClosed;
        }

        private void OnDestroy()
        {
            if (_uiManager == null) return;

            _uiManager.UiCreated -= OnUiCreated;
            _uiManager.WindowOpened -= OnWindowOpened;
            _uiManager.WindowClosed -= OnWindowClosed;
        }

        private static void OnUiCreated(UIBase ui) => UiClickSound.AttachTo(ui.gameObject);
        private static void OnWindowOpened() => GameSound.Play2D(SoundKeys.UiOpen);
        private static void OnWindowClosed() => GameSound.Play2D(SoundKeys.UiClose);
    }
}
