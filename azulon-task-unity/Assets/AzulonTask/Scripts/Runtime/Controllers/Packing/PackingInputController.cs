using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AzulonTask.Packing
{
    public sealed class PackingInputController
    {
        private const float WheelRepeat = 0.12f;
        private float _nextWheelTurn;

        public void Tick(PackingController controller, Camera camera, bool active, float now)
        {
            var pointer = Pointer.current;
            if (pointer == null || camera == null)
                return;
            if (!active)
            {
                controller.ClearHover();
                return;
            }

            var ray = camera.ScreenPointToRay(pointer.position.ReadValue());
            if (pointer.press.wasPressedThisFrame && !IsOverUi())
                controller.Press(ray);

            controller.Point(ray);

            if (WantsTurn(now))
                controller.Rotate();

            if (pointer.press.wasReleasedThisFrame)
                controller.Release();
        }

        private bool WantsTurn(float now)
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var touch = Touchscreen.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                return true;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                return true;
            if (touch != null && touch.touches.Count > 1 && touch.touches[1].press.wasPressedThisFrame)
                return true;

            if (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f && now >= _nextWheelTurn)
            {
                _nextWheelTurn = now + WheelRepeat;
                return true;
            }

            return false;
        }

        private static bool IsOverUi()
        {
            var events = EventSystem.current;
            return events != null && events.IsPointerOverGameObject();
        }
    }
}
