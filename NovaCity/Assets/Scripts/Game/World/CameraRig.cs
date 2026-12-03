using UnityEngine;
using UnityEngine.EventSystems;

namespace Vetanova.Game.World
{
    /// <summary>
    /// Fixed isometric camera (about 30° down, 45° around), as in the art direction:
    /// drag to pan, pinch or mouse wheel to zoom, no free rotation.
    /// The focus point can be shown higher or lower on screen so UI panels don't cover it.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Cam { get; private set; }

        public float MinZoom = 4.5f;
        public float MaxZoom = 17f;
        public float PanLimit = 12f;
        public bool InputEnabled = true;

        private Vector3 _focus;
        private Vector3 _focusTarget;
        private float _zoom = 13f;
        private float _zoomTarget = 13f;
        /// <summary>-0.5..0.5: where the focus point sits vertically on screen (0 = centre, 0.25 = upper part).</summary>
        private float _screenOffset;
        private float _screenOffsetTarget;
        private Vector3 _lastMouse;
        private bool _dragging;

        public static CameraRig Create()
        {
            var go = new GameObject("Camera Rig");
            var rig = go.AddComponent<CameraRig>();
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(go.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.80f, 0.91f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            rig.Cam = cam;
            return rig;
        }

        public void Focus(Vector3 point, float zoom, float screenOffset, bool instant = false)
        {
            _focusTarget = point;
            _zoomTarget = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            _screenOffsetTarget = screenOffset;
            if (instant)
            {
                _focus = _focusTarget;
                _zoom = _zoomTarget;
                _screenOffset = _screenOffsetTarget;
                Apply();
            }
        }

        private void LateUpdate()
        {
            if (InputEnabled) HandleInput();
            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            _focus = Vector3.Lerp(_focus, _focusTarget, k);
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, k);
            _screenOffset = Mathf.Lerp(_screenOffset, _screenOffsetTarget, k);
            Apply();
        }

        private void Apply()
        {
            var rot = Quaternion.Euler(30f, 45f, 0f);
            Cam.orthographicSize = _zoom;
            Cam.transform.rotation = rot;
            // Shift the camera so the focus appears _screenOffset of the screen height above centre.
            var up = rot * Vector3.up;
            var pos = _focus - rot * Vector3.forward * 60f - up * (_screenOffset * 2f * _zoom);
            Cam.transform.position = pos;
        }

        private bool PointerOverUi()
        {
            if (EventSystem.current == null) return false;
            if (Input.touchCount > 0) return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return EventSystem.current.IsPointerOverGameObject();
        }

        private void HandleInput()
        {
            // Zoom: wheel or pinch
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !PointerOverUi()) _zoomTarget = Mathf.Clamp(_zoomTarget - wheel * 0.8f, MinZoom, MaxZoom);

            if (Input.touchCount == 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                float prev = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude;
                float now = (a.position - b.position).magnitude;
                _zoomTarget = Mathf.Clamp(_zoomTarget * (prev / Mathf.Max(1f, now)), MinZoom, MaxZoom);
                _dragging = false;
                return;
            }

            // Pan: drag with one finger or the mouse
            if (Input.GetMouseButtonDown(0) && !PointerOverUi())
            {
                _dragging = true;
                _lastMouse = Input.mousePosition;
            }
            if (Input.GetMouseButtonUp(0)) _dragging = false;
            if (_dragging && Input.GetMouseButton(0))
            {
                var delta = Input.mousePosition - _lastMouse;
                _lastMouse = Input.mousePosition;
                float unitsPerPixel = 2f * _zoom / Screen.height;
                var right = Cam.transform.right; right.y = 0; right.Normalize();
                var fwd = Vector3.Cross(right, Vector3.up); // ground direction the camera looks along
                // Vertical screen movement covers more ground because the view is tilted.
                var move = (-delta.x * right - delta.y * fwd / Mathf.Sin(30f * Mathf.Deg2Rad)) * unitsPerPixel;
                _focusTarget += move;
                _focusTarget.x = Mathf.Clamp(_focusTarget.x, -PanLimit, PanLimit);
                _focusTarget.z = Mathf.Clamp(_focusTarget.z, -PanLimit, PanLimit);
                _focus = _focusTarget; // follow the finger without lag
            }
        }
    }
}
