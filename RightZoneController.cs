using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using System.Collections.Generic;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using CesiumForUnity; 

public class RightZoneController : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public enum Mode { FreeLook, Orbit }

    [Header("Referencje")]
    public Camera mainCamera;
    public SimpleCameraController cameraController;

    [Header("Czułość – tryb swobodny")]
    public float freeLookSensitivity = 0.2f;

    [Header("Czułość – orbita")]
    public float orbitSensitivity = 0.3f;
    public float orbitMinPitch    = 0f;
    public float orbitMaxPitch    =  80f;

    [Header("Czułość – Dwa palce (Zoom i Wysokość)")]
    public float pinchZoomSensitivity = 0.2f;
    public float scrollZoomSensitivity = 5.0f;
    public float minOrbitDistance = 10f;
    public float maxOrbitDistance = 300f;

    [Header("UI Feedback")]
    public Button orbitButton; 
    public Color activeColor = Color.green;
    private ColorBlock defaultColors;

    [Header("Wzajemne wykluczanie z przyciskiem 'Wycentruj' (CameraFocus)")]
    public Button buttonToBlock;
    public float twoFingerElevationSensitivity = 0.05f; 

    [Header("Raycast (Wybór modelu)")]
    public float maxRayDistance = 2000f;
    public LayerMask meshLayerMask = ~0;
    private const float TapThreshold = 10f;
    public Mode CurrentMode { get; private set; } = Mode.FreeLook;
    private Vector3   _orbitCenterPosition;
    private Vector3   _selectedModelCenter;
    private bool      _hasSelectedModel = false;
    private float     _orbitYaw;
    private float     _orbitPitch;
    private float     _orbitDistance;
    private bool      _isDragging;
    private bool      _wasPinching; 
    private Vector2   _pointerDownPos;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        
        if (orbitButton != null) defaultColors = orbitButton.colors;
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private List<Touch> GetRightZoneTouches()
    {
        List<Touch> rightTouches = new List<Touch>();
        foreach (var touch in Touch.activeTouches)
        {
            if (touch.startScreenPosition.x > Screen.width / 2f)
            {
                rightTouches.Add(touch);
            }
        }
        return rightTouches;
    }

    void Update()
    {
        if (UIModalState.IsBlocked)
        {
            _wasPinching = false;
            return;
        }

        List<Touch> rightTouches = GetRightZoneTouches();
        int touchCount = rightTouches.Count;

        if (touchCount == 2)
        {
            _wasPinching = true;

            Touch touchZero = rightTouches[0];
            Touch touchOne = rightTouches[1];

            Vector2 touchZeroPrevPos = touchZero.screenPosition - touchZero.delta;
            Vector2 touchOnePrevPos = touchOne.screenPosition - touchOne.delta;

            float prevMagnitude = (touchZeroPrevPos - touchOnePrevPos).magnitude;
            float currentMagnitude = (touchZero.screenPosition - touchOne.screenPosition).magnitude;
            float pinchDiff = currentMagnitude - prevMagnitude;

            ApplyZoom(pinchDiff * pinchZoomSensitivity);

            float avgDeltaY = (touchZero.delta.y + touchOne.delta.y) / 2f;

            if (Mathf.Abs(avgDeltaY) > 0.5f)
            {
                if (CurrentMode == Mode.FreeLook && cameraController != null)
                {
                    cameraController.InjectElevationDelta(avgDeltaY * twoFingerElevationSensitivity);
                }
            }
        }
        else if (touchCount == 0)
        {
            _wasPinching = false;
        }

        if (Mouse.current != null)
        {
            float scrollDelta = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollDelta) > 0.1f)
            {
                ApplyZoom(scrollDelta * scrollZoomSensitivity * 0.01f);
            }
        }
    }

    private void ApplyZoom(float delta)
    {
        if (delta == 0f) return;

        if (CurrentMode == Mode.Orbit)
        {
            _orbitDistance -= delta;
            _orbitDistance = Mathf.Clamp(_orbitDistance, minOrbitDistance, maxOrbitDistance);
            UpdateOrbitPosition();
        }
        else if (CurrentMode == Mode.FreeLook && cameraController != null)
        {
            cameraController.InjectZoomDelta(delta);
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (UIModalState.IsBlocked) return;
        _pointerDownPos = e.position;
        _isDragging = false;
    }

    public void OnDrag(PointerEventData e)
    {
        if (UIModalState.IsBlocked) return;
        if (GetRightZoneTouches().Count >= 2 || _wasPinching) return;

        _isDragging = true;

        if (CurrentMode == Mode.FreeLook)
            HandleFreeLook(e.delta);
        else
            HandleOrbit(e.delta);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (UIModalState.IsBlocked) return;
        if (_wasPinching) return;

        if (!_isDragging || Vector2.Distance(e.position, _pointerDownPos) < TapThreshold)
        {
            HandleTap(e.position);
        }
    }

    void HandleTap(Vector2 screenPos)
    {
        Ray ray = mainCamera.ScreenPointToRay(screenPos);

        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, meshLayerMask))
        {
            Cesium3DTileset tileset = hit.transform.GetComponentInParent<Cesium3DTileset>();
            
            if (tileset != null && tileset.gameObject.name != "Google Photorealistic 3D Tiles")
            {
                Renderer[] renderers = tileset.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    Bounds combinedBounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                    {
                        combinedBounds.Encapsulate(renderers[i].bounds);
                    }
                    
                    _selectedModelCenter = combinedBounds.center;
                    _hasSelectedModel = true;

                    if (CurrentMode == Mode.Orbit)
                    {
                        _orbitCenterPosition = _selectedModelCenter;
                        Vector3 dir = mainCamera.transform.position - _orbitCenterPosition;
                        _orbitYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                        _orbitPitch = Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                        _orbitDistance = dir.magnitude;
                        UpdateOrbitPosition();
                    }
                }
            }
        }
    }

    void HandleFreeLook(Vector2 delta)
    {
        if (cameraController == null) return;
        cameraController.InjectLookDelta(delta * freeLookSensitivity);
    }

    void HandleOrbit(Vector2 delta)
    {
        if (CurrentMode != Mode.Orbit) return;

        _orbitYaw   += delta.x * orbitSensitivity;
        _orbitPitch -= delta.y * orbitSensitivity;
        _orbitPitch  = Mathf.Clamp(_orbitPitch, orbitMinPitch, orbitMaxPitch);

        UpdateOrbitPosition();
    }

    void UpdateOrbitPosition()
    {
        if (CurrentMode != Mode.Orbit) return;

        Quaternion rot = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
        Vector3 offset = rot * new Vector3(0f, 0f, -_orbitDistance);

        mainCamera.transform.position = _orbitCenterPosition + offset;
        mainCamera.transform.LookAt(_orbitCenterPosition);
    }

    public void ToggleOrbitMode()
    {
        if (CurrentMode == Mode.FreeLook)
        {
            EnterOrbit();
            SetButtonColor(true);
        }
        else
        {
            ExitOrbit();
            SetButtonColor(false);
        }
    }

    private void EnterOrbit()
    {
        CurrentMode = Mode.Orbit;

        if (_hasSelectedModel)
        {
            _orbitCenterPosition = _selectedModelCenter;
        }
        else
        {
            BoundaryManager bm = Object.FindAnyObjectByType<BoundaryManager>();
            
            if (bm != null && bm.isReady)
            {
                _orbitCenterPosition = bm.boundaryCenter;
            }
            else
            {
                _orbitCenterPosition = mainCamera.transform.position + mainCamera.transform.forward * 50f;
            }
        }

        if (cameraController != null) cameraController.enabled = false;

        if (buttonToBlock != null) buttonToBlock.interactable = false;

        Vector3 dir = mainCamera.transform.position - _orbitCenterPosition;
        _orbitYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        _orbitPitch = Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        _orbitDistance = dir.magnitude;

        UpdateOrbitPosition();
    }

    private void ExitOrbit()
    {
        CurrentMode = Mode.FreeLook;
        if (cameraController != null) cameraController.enabled = true;

        if (buttonToBlock != null) buttonToBlock.interactable = true;
    }

    private void SetButtonColor(bool isActive)
    {
        if (orbitButton != null)
        {
            ColorBlock cb = orbitButton.colors;
            cb.normalColor = isActive ? activeColor : defaultColors.normalColor;
            orbitButton.colors = cb;
        }
    }
}