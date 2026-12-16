using Game.Gameplay.Controllers;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIs.Screens.CombatHUD
{
    /// <summary>Tâm ngắm ở giữa màn hình, chỉ hiện khi camera ở góc nhìn thứ 3.</summary>
    public class CombatCrosshair : MonoBehaviour
    {
        private const float CrosshairSize = 8f;

        private Image _crosshair;

        private void Awake()
        {
            _crosshair = CreateCrosshair();
        }

        private void LateUpdate()
        {
            CameraController cameraController = CameraController.Instance;
            _crosshair.enabled = cameraController != null && cameraController.Mode == CameraMode.ThirdPerson;
        }

        private Image CreateCrosshair()
        {
            var crosshairObject = new GameObject("Crosshair", typeof(RectTransform));
            crosshairObject.transform.SetParent(transform, false);

            var rect = (RectTransform)crosshairObject.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * CrosshairSize;

            var image = crosshairObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
