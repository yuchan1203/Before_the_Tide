using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BeforeTheTide.Core
{
    /// <summary>Turns click, tap or Space into presses. Holding repeats once the player has learned it.</summary>
    public class PressInput
    {
        private bool _holding;
        private float _repeatIn;

        /// <summary>True on every press; <paramref name="screenPos"/> is where it landed.</summary>
        public bool Poll(bool canHold, float holdInterval, float unscaledDt, out Vector2 screenPos)
        {
            var pointer = Pointer.current;
            var kb = Keyboard.current;
            bool space = kb != null && kb.spaceKey.isPressed;
            bool spaceDown = kb != null && kb.spaceKey.wasPressedThisFrame;
            bool down = pointer != null && pointer.press.wasPressedThisFrame;
            bool held = pointer != null && pointer.press.isPressed;
            screenPos = pointer != null && !space ? pointer.position.ReadValue() : new Vector2(Screen.width * 0.42f, Screen.height * 0.45f);

            // A press that began on a button never digs, even if it slides off
            if (down) _holding = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
            if (spaceDown) _holding = true;
            if (!_holding) return false;

            // Answered before the release check: at a low frame rate a quick tap goes down and up in one frame
            if (down || spaceDown)
            {
                _repeatIn = holdInterval;
                return true;
            }
            if (!held && !space)
            {
                _holding = false;
                return false;
            }
            if (!canHold) return false;
            _repeatIn -= unscaledDt;
            if (_repeatIn > 0f) return false;
            _repeatIn += holdInterval;
            return true;
        }
    }
}
