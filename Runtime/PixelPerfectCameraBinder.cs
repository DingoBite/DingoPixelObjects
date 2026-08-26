using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DingoPixelObjects
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Dingo/Pixel Objects/Pixel Perfect Camera Binder")]
    public class PixelPerfectCameraBinder : MonoBehaviour
    {
        [Tooltip("Camera pushed into child pixel objects.")]
        [SerializeField] private Camera _pixelCamera;
        [Tooltip("Bind child pixel objects automatically when this component is enabled.")]
        [SerializeField] private bool _bindOnEnable = true;
        [Tooltip("Include disabled child GameObjects when binding.")]
        [SerializeField] private bool _includeInactiveObjects = true;

        public Camera Camera
        {
            get => _pixelCamera;
            set
            {
                _pixelCamera = value;
                BindChildren();
            }
        }

        public bool IncludeInactiveObjects => _includeInactiveObjects;

        private void OnEnable()
        {
            if (!_bindOnEnable)
            {
                return;
            }

            if (!Application.isPlaying && _pixelCamera == null)
            {
                return;
            }

            BindChildren();
        }

        public void BindChildren()
        {
            if (_pixelCamera == null)
            {
                Debug.LogError("PixelPerfectCameraBinder requires an explicitly assigned Camera.", this);
                return;
            }

            if (!_pixelCamera.TryGetComponent<PixelPerfectCamera>(out _))
            {
                Debug.LogError($"{_pixelCamera.name} must have a {nameof(PixelPerfectCamera)} component before it can be used by {nameof(PixelPerfectCameraBinder)}.", this);
                return;
            }

            var behaviours = GetComponentsInChildren<MonoBehaviour>(_includeInactiveObjects);

            foreach (var behaviour in behaviours)
            {
                if (behaviour is IPixelPerfectCameraDepend cameraDepend)
                {
                    cameraDepend.SetupPixelPerfectCamera(_pixelCamera);
                }
            }
        }
    }
}
