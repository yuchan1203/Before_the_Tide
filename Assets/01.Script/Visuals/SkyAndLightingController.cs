using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class SkyAndLightingController : MonoBehaviour
    {
        [SerializeField] private Light _sunLight;
        [SerializeField] private Camera _targetCamera;

        private Color _targetSky;
        private Color _targetSun;
        private Color _targetAmbient;
        private float _targetIntensity = 1.8f;
        private Quaternion _targetRot;

        public void Initialize(Light sunLight, Camera cam)
        {
            _sunLight = sunLight;
            _targetCamera = cam;
            if (_targetCamera != null)
            {
                _targetCamera.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        public void ApplyTide(TideData tide, bool instant = false)
        {
            if (tide == null) return;
            _targetSky = ProceduralMeshFactory.Hex(tide.SkyColorHex);
            _targetSun = ProceduralMeshFactory.Hex(tide.SunColorHex);
            _targetAmbient = ProceduralMeshFactory.Hex(tide.AmbientColorHex);
            _targetIntensity = tide.SunIntensity;
            _targetRot = Quaternion.Euler(tide.SunPitch, tide.SunYaw, 0f);

            if (instant)
            {
                if (_targetCamera != null) _targetCamera.backgroundColor = _targetSky;
                if (_sunLight != null)
                {
                    _sunLight.color = _targetSun;
                    _sunLight.intensity = _targetIntensity;
                    _sunLight.transform.rotation = _targetRot;
                }
                RenderSettings.ambientLight = _targetAmbient;
            }
        }

        private void Update()
        {
            float t = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
            if (_targetCamera != null)
                _targetCamera.backgroundColor = Color.Lerp(_targetCamera.backgroundColor, _targetSky, t);
            if (_sunLight != null)
            {
                _sunLight.color = Color.Lerp(_sunLight.color, _targetSun, t);
                _sunLight.intensity = Mathf.Lerp(_sunLight.intensity, _targetIntensity, t);
                _sunLight.transform.rotation = Quaternion.Slerp(_sunLight.transform.rotation, _targetRot, t);
            }
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, _targetAmbient, t);
        }
    }
}
