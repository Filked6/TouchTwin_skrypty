using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TMPro;
using CesiumForUnity;
using UnityEngine.UI;

public class HeightMeasurementTool : MonoBehaviour
{
    [Header("Referencje")]
    public Camera mainCamera;
    public BoundaryManager boundaryManager;
    public TextMeshProUGUI instructionText; 
    public Button measureButton;

    [Header("Wzajemne wykluczanie z drugim narzędziem pomiarowym")]
    public Button buttonToBlock;

    [Header("Ustawienia kliknięć")]
    public float doubleClickThreshold = 0.4f;
    public LayerMask meshLayerMask = ~0;

    [Header("Ustawienia Znacznika 3D")]
    public float markerSize = 1.0f;
    public float textHoverHeight = 1.5f;
    public float textPullForward = 2.0f;
    public Color activeColor = Color.green;

    private bool isToolActive = false;
    private float lastClickTime = 0f;
    private ColorBlock defaultColors;

    private LocalizedDynamicText _instrLoc;
    
    private GameObject currentMarker;
    private TextMeshPro floatingText;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (measureButton != null) defaultColors = measureButton.colors;
        if (instructionText != null) _instrLoc = instructionText.GetComponent<LocalizedDynamicText>();
    }

    void OnEnable()
    {
        UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();
    }

    public void ToggleMeasurementMode()
    {
        if (isToolActive)
            Deactivate();
        else
            Activate();
    }

    private void Activate()
    {
        isToolActive = true;
        SetButtonColor(true);
        SetInstruction("instr_height_mode_start", Color.yellow);

        if (buttonToBlock != null)
            buttonToBlock.interactable = false;
    }

    private void Deactivate()
    {
        isToolActive = false;
        SetButtonColor(false);
        ClearInstruction();
        if (currentMarker != null) currentMarker.SetActive(false);

        if (buttonToBlock != null)
            buttonToBlock.interactable = true;
    }

    private void SetButtonColor(bool active)
    {
        if (measureButton != null)
        {
            ColorBlock cb = measureButton.colors;
            cb.normalColor = active ? activeColor : defaultColors.normalColor;
            measureButton.colors = cb;
        }
    }

    void Update()
    {
        if (!isToolActive) return;

        bool isClickBegan = false;
        Vector2 pointerPosition = Vector2.zero;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            isClickBegan = true;
            pointerPosition = Mouse.current.position.ReadValue();
        }
        else if (Touch.activeTouches.Count == 1)
        {
            var touch = Touch.activeTouches[0];
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                isClickBegan = true;
                pointerPosition = touch.screenPosition;
            }
        }

        if (isClickBegan)
        {
            float timeSinceLastClick = Time.time - lastClickTime;
            if (timeSinceLastClick <= doubleClickThreshold)
            {
                PerformMeasurement(pointerPosition);
                lastClickTime = 0f; 
            }
            else
            {
                lastClickTime = Time.time;
            }
        }
    }

    private void PerformMeasurement(Vector2 screenPos)
    {
        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 5000f, meshLayerMask))
        {
            Cesium3DTileset tileset = hit.transform.GetComponentInParent<Cesium3DTileset>();
            
            if (tileset != null && tileset.gameObject.name != "Google Photorealistic 3D Tiles")
            {
                float relativeHeight = hit.point.y;
                if (boundaryManager != null && boundaryManager.isReady)
                {
                    relativeHeight = hit.point.y - boundaryManager.trueBottomY;
                }

                SpawnOrMoveMarker(hit.point, relativeHeight);

                SetInstruction("instr_height_done", Color.white);
            }
            else
            {
                SetInstruction("instr_click_building", Color.red);
            }
        }
    }

    private void SetInstruction(string key, Color color)
    {
        if (instructionText != null) instructionText.color = color;
        if (_instrLoc != null) _instrLoc.SetKey(key);
        else if (instructionText != null) instructionText.text = $"#{key}#";
    }

    private void ClearInstruction()
    {
        if (_instrLoc != null) _instrLoc.ClearText();
        else if (instructionText != null) instructionText.text = "";
    }

    private void SpawnOrMoveMarker(Vector3 position, float heightVal)
    {
        if (currentMarker == null)
        {
            currentMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            currentMarker.transform.localScale = Vector3.one * markerSize;
            Destroy(currentMarker.GetComponent<Collider>()); 
            currentMarker.GetComponent<Renderer>().material.color = Color.green;

            GameObject textObj = new GameObject("FloatingText");
            textObj.transform.SetParent(currentMarker.transform);
            textObj.transform.localPosition = Vector3.zero;
            textObj.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

            floatingText = textObj.AddComponent<TextMeshPro>();
            floatingText.alignment = TextAlignmentOptions.Center;
            floatingText.fontSize = 20;
            floatingText.color = Color.white;
            floatingText.fontStyle = FontStyles.Bold;
            floatingText.outlineWidth = 0.2f;
            floatingText.outlineColor = Color.black;

            BillboardText billboard = textObj.AddComponent<BillboardText>();
            billboard.hoverHeight = textHoverHeight;
            billboard.pullTowardsCamera = textPullForward;
        }

        currentMarker.SetActive(true);
        currentMarker.transform.position = position;
        floatingText.text = $"{heightVal:F2} m";
    }
}

public class BillboardText : MonoBehaviour
{
    private Camera mainCam;
    private Transform parentMarker;
    public float hoverHeight = 1.5f;
    public float pullTowardsCamera = 1.0f;
    
    void Start() 
    { 
        mainCam = Camera.main; 
        parentMarker = transform.parent;
    }
    
    void LateUpdate()
    {
        if (mainCam != null && parentMarker != null)
        {
            transform.LookAt(transform.position + mainCam.transform.rotation * Vector3.forward,
                             mainCam.transform.rotation * Vector3.up);

            Vector3 directionToCamera = (mainCam.transform.position - parentMarker.position).normalized;
            transform.position = parentMarker.position 
                                 + (Vector3.up * hoverHeight) 
                                 + (directionToCamera * pullTowardsCamera);
        }
    }
}