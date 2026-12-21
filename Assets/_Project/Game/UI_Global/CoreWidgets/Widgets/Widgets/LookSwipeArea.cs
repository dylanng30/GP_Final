using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Dylanng;
using Game.Gameplay.Controllers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UIs.Widgets
{
    /// <summary>
    /// Vùng trong suốt nằm dưới mọi màn hình: vuốt một ngón hoặc kéo chuột để xoay camera, hai ngón zoom.
    /// Trên PC, bấm chuột trái mà không kéo là đánh. Đi qua EventSystem nên nút và joystick nằm trên không bị kéo nhầm.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class LookSwipeArea : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler, IPointerClickHandler
    {
        private const int PinchPointerCount = 2;
        private const float ClickMoveTolerance = 8f;

        private readonly Dictionary<int, Vector2> _pointers = new Dictionary<int, Vector2>();

        /// <summary>Đăng ký ở Awake vì UI khởi tạo trước InputManager trong lúc boot.</summary>
        private void Awake()
        {
            EventBus.Subscribe<InputModeChangedEvent>(OnInputModeChanged);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<InputModeChangedEvent>(OnInputModeChanged);
        }

        private void OnDisable()
        {
            _pointers.Clear();
        }

        private void OnInputModeChanged(InputModeChangedEvent evt)
        {
            _pointers.Clear();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pointers[eventData.pointerId] = eventData.position;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pointers.Remove(eventData.pointerId);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_pointers.TryGetValue(eventData.pointerId, out Vector2 previousPosition)) return;

            CameraController cameraController = CameraController.Instance;
            if (cameraController != null)
            {
                // Nút chuột có id âm, giữ hai nút cùng lúc không phải là chụm ngón.
                bool isPinching = eventData.pointerId >= 0 && _pointers.Count >= PinchPointerCount;
                if (isPinching) ApplyPinch(cameraController, eventData, previousPosition);
                else cameraController.AddSwipeLook(eventData.delta);
            }

            _pointers[eventData.pointerId] = eventData.position;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            float dragDistance = Vector2.Distance(eventData.pressPosition, eventData.position);
            if (eventData.button != PointerEventData.InputButton.Left || dragDistance > ClickMoveTolerance) return;
            if (Game.Combat.DebugUiHitArea.Contains(eventData.position)) return;

            InputManager input = ServiceLocator.Get<InputManager>();
            if (input != null && input.UsePCInput) StartCoroutine(TapAttack(input));
        }

        /// <summary>Giữ lệnh đánh đủ một frame để PlayerInputController đọc được.</summary>
        private static IEnumerator TapAttack(InputManager input)
        {
            input.SetAttackInput(true);
            yield return null;
            input.SetAttackInput(false);
        }

        private void ApplyPinch(CameraController cameraController, PointerEventData eventData, Vector2 previousPosition)
        {
            Vector2 otherPosition = _pointers.First(pointer => pointer.Key != eventData.pointerId).Value;

            float previousDistance = Vector2.Distance(previousPosition, otherPosition);
            float currentDistance = Vector2.Distance(eventData.position, otherPosition);

            cameraController.AddPinchZoom(currentDistance - previousDistance);
        }
    }
}
