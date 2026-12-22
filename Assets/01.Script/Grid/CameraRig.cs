using BeforeTheTide.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BeforeTheTide.Grid
{
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [SerializeField] private float _pitchDeg = 36f;
        [SerializeField] private float _defaultYaw = -22f;
        [SerializeField] private float _distance = 34f;
        [SerializeField] private float _yawLimit = 45f;
        [SerializeField] private float _yawSpeed = 65f;
        [SerializeField] private float _panSpeed = 12f;
        [SerializeField] private float _zoomStep = 0.85f;

        private const float PanelShift = 0.30f;

        private Camera _cam;
        private BeachGrid _grid;
        private BalanceData _balance;
        private Vector3 _pivot;
        private Vector3 _targetPivot;
        private float _yaw;
        private float _targetYaw;
        private float _orthoSize = 5f;
        private float _targetOrthoSize = 5f;
        private float _maxOrthoForTier = 6f;

        private float _shakeTimeLeft;
        private float _shakeDuration;
        private float _shakeIntensity;
        private float _pullBack;
        private float _targetPullBack;
        private bool _isPanningWithMouse;
        private Vector2 _lastPointerPos;

        public Camera Camera => _cam;

        public void Initialize(BeachGrid grid, BalanceData balance)
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 120f;
            _grid = grid;
            _balance = balance;

            SnapToBeachTier(_grid.ActiveTier, false);
        }

        public void SnapToBeachTier(int tier, bool smooth = true)
        {
            if (_grid == null || _balance == null) return;
            int t = Mathf.Clamp(tier, 0, _balance.CameraSizeByTier.Length - 1);
            float baseOrtho = _balance.CameraSizeByTier[t];
            _maxOrthoForTier = baseOrtho * 1.45f;
            _targetOrthoSize = baseOrtho;
            _targetYaw = _defaultYaw;
            _targetPivot = FramedPivot(baseOrtho);

            if (!smooth)
            {
                _orthoSize = _targetOrthoSize;
                _pivot = _targetPivot;
                _yaw = _targetYaw;
                ApplyTransform();
            }
        }

        /// <summary>Between wall and castle, pushed left on screen because the hiring column covers the right side.</summary>
        private Vector3 FramedPivot(float orthoSize)
        {
            Vector3 focus = _grid.OnSand(_grid.CenterX, Mathf.Lerp(_grid.WallZ, _grid.CastleZ, 0.45f));
            Vector3 screenRight = Quaternion.Euler(0f, _defaultYaw, 0f) * Vector3.right;
            return focus + Vector3.up * (orthoSize * 0.16f) + screenRight * (orthoSize * PanelShift);
        }

        public void PlayExpansionZoomOut(int newTier)
        {
            if (_grid == null || _balance == null) return;
            int t = Mathf.Clamp(newTier, 0, _balance.CameraSizeByTier.Length - 1);
            float baseOrtho = _balance.CameraSizeByTier[t];
            _orthoSize = Mathf.Max(4.2f, baseOrtho * 0.72f);
            SnapToBeachTier(t, true);
        }

        public void FocusEndingOverview()
        {
            if (_balance == null || _grid == null) return;
            _targetOrthoSize = _balance.EndingCameraSize;
            _maxOrthoForTier = _balance.EndingCameraSize * 1.2f;
            _targetPivot = FramedPivot(_targetOrthoSize);
        }

        /// <summary>Only the strongest shake plays. A weaker one never inherits or prolongs it.</summary>
        public void TriggerShake(float intensity, float duration)
        {
            float current = _shakeTimeLeft > 0f ? _shakeIntensity * (_shakeTimeLeft / _shakeDuration) : 0f;
            if (intensity <= current) return;
            _shakeIntensity = intensity;
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimeLeft = _shakeDuration;
        }

        /// <summary>Leans the camera out while a wave gathers; releasing it lands with the crash.</summary>
        public void SetAnticipation(float amount01) => _targetPullBack = Mathf.Clamp01(amount01) * 0.05f;

        private void Update()
        {
            if (_grid == null || _cam == null) return;

            HandleKeyboard();
            HandleMouse();

            float lerpT = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            _orthoSize = Mathf.Lerp(_orthoSize, _targetOrthoSize, lerpT);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, lerpT);
            _pivot = Vector3.Lerp(_pivot, _targetPivot, lerpT);

            float pullSpeed = _targetPullBack > _pullBack ? 1.6f : 14f;
            _pullBack = Mathf.Lerp(_pullBack, _targetPullBack, 1f - Mathf.Exp(-pullSpeed * Time.unscaledDeltaTime));

            ApplyTransform();
        }

        private void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            float dt = Time.unscaledDeltaTime;
            if (kb.qKey.isPressed) _targetYaw = Mathf.Clamp(_targetYaw - _yawSpeed * dt, -_yawLimit, _yawLimit);
            if (kb.eKey.isPressed) _targetYaw = Mathf.Clamp(_targetYaw + _yawSpeed * dt, -_yawLimit, _yawLimit);
            if (kb.rKey.wasPressedThisFrame) SnapToBeachTier(_grid.ActiveTier, true);

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move += Vector3.back;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move += Vector3.left;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += Vector3.right;

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
                _targetPivot += yawRot * move.normalized * (_panSpeed * dt * (_orthoSize / 7f));
                ClampPivot();
            }
        }

        private void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!overUi)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float dir = scroll > 0f ? -1f : 1f;
                    _targetOrthoSize = Mathf.Clamp(_targetOrthoSize + dir * _zoomStep, 2.8f, _maxOrthoForTier);
                }
            }

            if (mouse.middleButton.wasPressedThisFrame)
            {
                _isPanningWithMouse = true;
                _lastPointerPos = mouse.position.ReadValue();
            }
            if (mouse.middleButton.wasReleasedThisFrame)
            {
                _isPanningWithMouse = false;
            }
            if (_isPanningWithMouse && mouse.middleButton.isPressed)
            {
                Vector2 cur = mouse.position.ReadValue();
                Vector2 delta = cur - _lastPointerPos;
                _lastPointerPos = cur;
                float scale = (_orthoSize * 2f) / Mathf.Max(1f, Screen.height);
                Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
                _targetPivot -= yawRot * new Vector3(delta.x * scale, 0f, delta.y * scale * 1.35f);
                ClampPivot();
            }
        }

        private void ClampPivot()
        {
            float minX = _grid.ActiveMinX - 2f;
            float maxX = _grid.ActiveMaxX + 6f;
            float minZ = _grid.ActiveMinY - 1f;
            float maxZ = _grid.ActiveMaxY + 3f;
            _targetPivot.x = Mathf.Clamp(_targetPivot.x, minX, maxX);
            _targetPivot.z = Mathf.Clamp(_targetPivot.z, minZ, maxZ);
        }

        private void ApplyTransform()
        {
            _cam.orthographicSize = _orthoSize * (1f + _pullBack);
            Quaternion rot = Quaternion.Euler(_pitchDeg, _yaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_distance);

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimeLeft > 0f)
            {
                _shakeTimeLeft = Mathf.Max(0f, _shakeTimeLeft - Time.unscaledDeltaTime);
                float k = _shakeTimeLeft / _shakeDuration;
                float amp = _shakeIntensity * k * k * 1.6f;
                float t = Time.unscaledTime * 22f;
                shakeOffset = rot * new Vector3(
                    (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * amp,
                    (Mathf.PerlinNoise(0.7f, t) - 0.5f) * amp,
                    0f);
            }

            transform.position = _pivot + offset + shakeOffset;
            transform.rotation = rot;
        }
    }
}
