using UnityEngine;

namespace NewWorld.InputSystem
{
    /// <summary>
    /// Controlador de cámara ortográfica 2D:
    /// - Paneo: clic derecho/central o WASD/flechas.
    /// - Zoom: Rueda del ratón suelta (hacia el cursor) o teclas Q (alejar) / E (acercar).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController2D : MonoBehaviour
    {
        [SerializeField] private float keyboardPanSpeed = 80f;
        [SerializeField] private float zoomStep = 0.12f;
        [SerializeField] private float keyboardZoomSpeed = 1.6f;
        [SerializeField] private float minOrthoSize = 8f;
        [SerializeField] private float maxOrthoSize = 220f;

        private Camera _camera;
        private Vector3 _dragOriginWorld;
        private bool _isDragging;
        private float _dynamicMaxOrthoSize = 220f;

        public bool InputEnabled { get; set; } = true;

        /// <summary>
        /// Fuente única de verdad para el modificador de tamaño de pincel con rueda (Ctrl),
        /// compartida con TileBrushController para evitar conflictos con el zoom.
        /// </summary>
        public static bool IsBrushResizeModifierHeld =>
            UnityEngine.Input.GetKey(KeyCode.LeftControl) ||
            UnityEngine.Input.GetKey(KeyCode.RightControl);

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            _dynamicMaxOrthoSize = maxOrthoSize;
        }

        public void CenterOnWorld(int worldWidth, int worldHeight)
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            _dynamicMaxOrthoSize = Mathf.Max(maxOrthoSize, worldHeight * 0.7f);
            transform.position = new Vector3(worldWidth * 0.5f, worldHeight * 0.5f, -10f);
            _camera.orthographicSize = Mathf.Clamp(worldHeight * 0.55f, minOrthoSize, _dynamicMaxOrthoSize);
            _isDragging = false;
        }

        private void Update()
        {
            if (!InputEnabled)
            {
                _isDragging = false;
                return;
            }

            HandleKeyboardPan();
            HandleMousePan();
            HandleZoom();
        }

        private void HandleKeyboardPan()
        {
            float horizontal = UnityEngine.Input.GetAxisRaw("Horizontal");
            float vertical = UnityEngine.Input.GetAxisRaw("Vertical");

            if (Mathf.Approximately(horizontal, 0f) && Mathf.Approximately(vertical, 0f))
            {
                return;
            }

            float speedScale = _camera.orthographicSize / 64f;
            Vector3 delta = new Vector3(horizontal, vertical, 0f).normalized *
                            (keyboardPanSpeed * Mathf.Max(0.35f, speedScale) * Time.unscaledDeltaTime);
            transform.position += delta;
        }

        private void HandleMousePan()
        {
            bool panButtonDown = UnityEngine.Input.GetMouseButtonDown(1) || UnityEngine.Input.GetMouseButtonDown(2);
            bool panButtonHeld = UnityEngine.Input.GetMouseButton(1) || UnityEngine.Input.GetMouseButton(2);

            if (panButtonDown)
            {
                _dragOriginWorld = _camera.ScreenToWorldPoint(UnityEngine.Input.mousePosition);
                _isDragging = true;
            }
            else if (panButtonHeld && _isDragging)
            {
                Vector3 currentWorld = _camera.ScreenToWorldPoint(UnityEngine.Input.mousePosition);
                Vector3 diff = _dragOriginWorld - currentWorld;
                diff.z = 0f;
                transform.position += diff;
            }
            else
            {
                _isDragging = false;
            }
        }

        private void HandleZoom()
        {
            float keyZoomDir = 0f;
            if (UnityEngine.Input.GetKey(KeyCode.E)) keyZoomDir += 1f;
            if (UnityEngine.Input.GetKey(KeyCode.Q)) keyZoomDir -= 1f;

            if (!Mathf.Approximately(keyZoomDir, 0f))
            {
                float factor = 1f - keyZoomDir * keyboardZoomSpeed * Time.unscaledDeltaTime;
                _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize * factor, minOrthoSize, _dynamicMaxOrthoSize);
            }

            if (IsBrushResizeModifierHeld)
            {
                return;
            }

            float scroll = UnityEngine.Input.mouseScrollDelta.y;
            if (Mathf.Approximately(scroll, 0f))
            {
                return;
            }

            Vector3 mouseWorldBefore = _camera.ScreenToWorldPoint(UnityEngine.Input.mousePosition);
            float wheelFactor = 1f - scroll * zoomStep;
            float newSize = Mathf.Clamp(_camera.orthographicSize * wheelFactor, minOrthoSize, _dynamicMaxOrthoSize);

            if (Mathf.Approximately(newSize, _camera.orthographicSize))
            {
                return;
            }

            _camera.orthographicSize = newSize;
            Vector3 mouseWorldAfter = _camera.ScreenToWorldPoint(UnityEngine.Input.mousePosition);
            Vector3 offset = mouseWorldBefore - mouseWorldAfter;
            offset.z = 0f;
            transform.position += offset;
        }
    }
}
