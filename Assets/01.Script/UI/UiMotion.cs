using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    /// <summary>
    /// Small motion vocabulary for UI (Docs/09 rule 4-4). Runs on unscaled time so it works while paused,
    /// owns the object's local scale and Z rotation, and switches itself off when idle.
    /// </summary>
    public class UiMotion : MonoBehaviour
    {
        private const float ShakeSec = 0.32f;

        private enum Phase { None, Waiting, Entering, Leaving }

        private Phase _phase;
        private float _phaseT;
        private float _delay;
        private float _hold = 1f;
        private float _holdTarget = 1f;
        private float _punchT = 1f;
        private float _punchAmp;
        private float _shakeT = 1f;
        private CanvasGroup _group;

        public static UiMotion On(GameObject go)
            => go.TryGetComponent<UiMotion>(out var m) ? m : go.AddComponent<UiMotion>();

        public static UiMotion On(Component c) => On(c.gameObject);

        /// <summary>Quick swell for "something was added here".</summary>
        public void Punch(float amount = 0.16f)
        {
            _punchT = 0f;
            _punchAmp = amount;
            enabled = true;
        }

        /// <summary>Head-shake for "this is what you are missing". Rotation keeps layout groups out of it.</summary>
        public void Shake()
        {
            _shakeT = 0f;
            enabled = true;
        }

        /// <summary>Resting scale used by hover, press and selection.</summary>
        public void Hold(float scale)
        {
            if (Mathf.Approximately(_holdTarget, scale)) return;
            _holdTarget = scale;
            enabled = true;
        }

        public void Show(float delay = 0f)
        {
            gameObject.SetActive(true);
            _phase = delay > 0f ? Phase.Waiting : Phase.Entering;
            _delay = delay;
            _phaseT = 0f;
            Group.alpha = 0f;
            enabled = true;
            Apply();
        }

        public void Hide()
        {
            if (!gameObject.activeSelf || _phase == Phase.Leaving) return;
            _phase = Phase.Leaving;
            _phaseT = 0f;
            enabled = true;
        }

        private CanvasGroup Group
        {
            get
            {
                if (_group == null && !TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
                return _group;
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _hold = Mathf.Lerp(_hold, _holdTarget, 1f - Mathf.Exp(-dt * 3f / UiTheme.Instant));
            if (Mathf.Abs(_hold - _holdTarget) < 0.002f) _hold = _holdTarget;
            _punchT = Mathf.Min(1f, _punchT + dt / UiTheme.Tap);
            _shakeT = Mathf.Min(1f, _shakeT + dt / ShakeSec);

            if (_phase == Phase.Waiting)
            {
                _delay -= dt;
                if (_delay <= 0f) _phase = Phase.Entering;
            }
            else if (_phase == Phase.Entering)
            {
                _phaseT = Mathf.Min(1f, _phaseT + dt / UiTheme.Enter);
                Group.alpha = Mathf.Clamp01(_phaseT * 2.2f);
                if (_phaseT >= 1f) _phase = Phase.None;
            }
            else if (_phase == Phase.Leaving)
            {
                _phaseT = Mathf.Min(1f, _phaseT + dt / UiTheme.Exit);
                Group.alpha = 1f - _phaseT;
                if (_phaseT >= 1f)
                {
                    _phase = Phase.None;
                    Apply();
                    gameObject.SetActive(false);
                    return;
                }
            }

            Apply();
            if (_phase == Phase.None && _punchT >= 1f && _shakeT >= 1f && _hold == _holdTarget) enabled = false;
        }

        private void Apply()
        {
            float s = _hold;
            if (_punchT < 1f) s *= 1f + _punchAmp * Mathf.Sin(_punchT * Mathf.PI) * (1f - _punchT * 0.4f);
            if (_phase == Phase.Waiting) s *= 0.86f;
            else if (_phase == Phase.Entering) s *= Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(_phaseT));
            else if (_phase == Phase.Leaving) s *= Mathf.Lerp(1f, 0.94f, _phaseT);
            transform.localScale = new Vector3(s, s, 1f);

            float z = _shakeT < 1f ? Mathf.Sin(_shakeT * Mathf.PI * 6f) * (1f - _shakeT) * 5f : 0f;
            transform.localRotation = Quaternion.Euler(0f, 0f, z);
        }

        public static float EaseOutBack(float t)
        {
            const float c = 1.9f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }
    }

    /// <summary>Hover lift and press dip for every button.</summary>
    public class UiButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float RestScale = 1f;

        private Button _button;
        private bool _hover;
        private bool _down;

        private void Awake() => _button = GetComponent<Button>();

        public void OnPointerEnter(PointerEventData e) { _hover = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; Refresh(); }
        public void OnPointerDown(PointerEventData e) { _down = true; Refresh(); }
        public void OnPointerUp(PointerEventData e) { _down = false; Refresh(); }

        private void OnDisable()
        {
            _hover = false;
            _down = false;
        }

        public void Refresh()
        {
            bool live = _button == null || _button.interactable;
            float s = !live ? 1f : _down ? 0.93f : _hover ? 1.04f : 1f;
            UiMotion.On(gameObject).Hold(s * RestScale);
        }
    }
}
