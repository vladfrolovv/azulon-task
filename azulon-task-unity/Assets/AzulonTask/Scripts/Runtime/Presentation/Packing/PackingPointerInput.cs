using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Reads the pointer (mouse or touch) and keys and turns them into <see cref="PackingHand"/> calls.
    /// Left press grabs, release drops; right click, <c>R</c>, the wheel or a second finger turns the item.
    /// </summary>
    public sealed class PackingPointerInput
    {
        private const float WheelRepeat = 0.12f;
        private float _nextWheelTurn;

        public void Tick(PackingHand hand, Camera camera, bool active, float now)
        {
            var pointer = Pointer.current;
            if (pointer == null || camera == null)
                return;
            if (!active)
            {
                hand.ClearHover();
                return;
            }

            var ray = camera.ScreenPointToRay(pointer.position.ReadValue());
            if (pointer.press.wasPressedThisFrame && !IsOverUi())
                hand.Press(ray);

            hand.Point(ray);

            if (WantsTurn(now))
                hand.Rotate();

            if (pointer.press.wasReleasedThisFrame)
                hand.Release();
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
