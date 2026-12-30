using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TMPro;
using CesiumForUnity;
using UnityEngine.UI;

public class DistanceMeasurementTool : MonoBehaviour
{
    [Header("Referencje")]
    public Camera mainCamera;
    public TextMeshProUGUI instructionText;
    public Button measureButton;

    [Header("Wzajemne wykluczanie z drugim narzędziem pomiarowym")]
    public Button buttonToBlock;

    [Header("Ustawienia kliknięć")]
    public float doubleClickThreshold = 0.4f;
    public LayerMask meshLayerMask = ~0;

    [Header("Ustawienia Znaczników 3D")]
    public float markerSize = 1.0f;
    public Color pointAColor = Color.cyan;
    public Color pointBColor = Color.magenta;
    public Color activeButtonColor = Color.green;

    [Header("Ustawienia Linii i Tekstu")]
    public float lineWidth = 0.3f;
    public Color lineColor = Color.yellow;
    public float textHoverHeight = 1.5f;
    public float textPullForward = 2.0f;

    private bool isToolActive = false;
    private float lastClickTime = 0f;
    private ColorBlock defaultColors;
    private LocalizedDynamicText _instrLoc;
    private GameObject markerA;
    private GameObject markerB;
    private GameObject lineObject;
    private LineRenderer lineRenderer;
    private GameObject textObject;
    private TextMeshPro distanceText;

    private Vector3? pointA = null;
    private Vector3? pointB = null;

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

    public void ToggleDistanceMode()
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
        ResetMeasurement();
        SetInstruction("instr_distance_mode_start", Color.yellow);

        if (buttonToBlock != null)
            buttonToBlock.interactable = false;
    }

    private void Deactivate()
    {
        isToolActive = false;
        SetButtonColor(false);
        ClearInstruction();
        HideAllVisuals();

        if (buttonToBlock != null)
            buttonToBlock.interactable = true;
    }

    private void SetButtonColor(bool active)
    {
        if (measureButton != null)
        {
            ColorBlock cb = measureButton.colors;
            cb.normalColor = active ? activeButtonColor : defaultColors.normalColor;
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
                HandleDoubleClick(pointerPosition);
                lastClickTime = 0f;
            }
            else
            {
                lastClickTime = Time.time;
            }
        }

        if (pointA.HasValue && pointB.HasValue)
        {
            UpdateLineAndText();
        }
    }

    private void HandleDoubleClick(Vector2 screenPos)
    {
        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, 5000f, meshLayerMask))
        {
            return;
        }

        Cesium3DTileset tileset = hit.transform.GetComponentInParent<Cesium3DTileset>();
        if (tileset == null || tileset.gameObject.name == "Google Photorealistic 3D Tiles")
        {
            SetInstruction("instr_click_building", Color.red);
            return;
        }

        if (!pointA.HasValue)
        {
            pointA = hit.point;
            SpawnMarker(ref markerA, hit.point, pointAColor);

            SetInstruction("instr_distance_point1_set", Color.white);
        }
        else if (!pointB.HasValue)
        {
            pointB = hit.point;
            SpawnMarker(ref markerB, hit.point, pointBColor);

            CreateOrEnableLineAndText();
            UpdateLineAndText();

            SetInstruction("instr_distance_done", Color.white);
        }
        else
        {
            ResetMeasurement();

            pointA = hit.point;
            SpawnMarker(ref markerA, hit.point, pointAColor);

            SetInstruction("instr_distance_new_point1", Color.white);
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

    private void SpawnMarker(ref GameObject marker, Vector3 position, Color color)
    {
        if (marker == null)
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.transform.localScale = Vector3.one * markerSize;
            Destroy(marker.GetComponent<Collider>());
            marker.GetComponent<Renderer>().material.color = color;
            marker.name = "DistanceMarker";
        }

        marker.SetActive(true);
        marker.transform.position = position;
    }

    private void CreateOrEnableLineAndText()
    {
        if (lineObject == null)
        {
            lineObject = new GameObject("DistanceLine");
            lineRenderer = lineObject.AddComponent<LineRenderer>();
            lineRenderer.positionCount = 2;
            lineRenderer.startWidth = lineWidth;
            lineRenderer.endWidth = lineWidth;
            lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;
            lineRenderer.numCapVertices = 4;
        }

        if (textObject == null)
        {
            textObject = new GameObject("DistanceText");

            distanceText = textObject.AddComponent<TextMeshPro>();
            distanceText.alignment = TextAlignmentOptions.Center;
            distanceText.fontSize = 20;
            distanceText.color = Color.white;
            distanceText.fontStyle = FontStyles.Bold;
            distanceText.outlineWidth = 0.2f;
            distanceText.outlineColor = Color.black;

            DistanceTextBillboard billboard = textObject.AddComponent<DistanceTextBillboard>();
            billboard.hoverHeight = textHoverHeight;
            billboard.pullTowardsCamera = textPullForward;
            billboard.mainCam = mainCamera;
        }

        lineObject.SetActive(true);
        textObject.SetActive(true);
    }

    private void UpdateLineAndText()
    {
        if (!pointA.HasValue || !pointB.HasValue) return;

        Vector3 a = pointA.Value;
        Vector3 b = pointB.Value;

        if (lineRenderer != null)
        {
            lineRenderer.SetPosition(0, a);
            lineRenderer.SetPosition(1, b);
        }

        float distance = Vector3.Distance(a, b);

        if (distanceText != null)
        {
            distanceText.text = $"{distance:F2} m";
        }

        if (textObject != null)
        {
            DistanceTextBillboard billboard = textObject.GetComponent<DistanceTextBillboard>();
            if (billboard != null)
            {
                billboard.anchorPosition = (a + b) * 0.5f;
            }
        }
    }

    private void ResetMeasurement()
    {
        pointA = null;
        pointB = null;

        if (markerA != null) markerA.SetActive(false);
        if (markerB != null) markerB.SetActive(false);
        if (lineObject != null) lineObject.SetActive(false);
        if (textObject != null) textObject.SetActive(false);
    }

    private void HideAllVisuals()
    {
        pointA = null;
        pointB = null;

        if (markerA != null) markerA.SetActive(false);
        if (markerB != null) markerB.SetActive(false);
        if (lineObject != null) lineObject.SetActive(false);
        if (textObject != null) textObject.SetActive(false);
    }
}

public class DistanceTextBillboard : MonoBehaviour
{
    public Camera mainCam;
    public float hoverHeight = 1.5f;
    public float pullTowardsCamera = 1.0f;

    [HideInInspector] public Vector3 anchorPosition;

    void Start()
    {
        if (mainCam == null) mainCam = Camera.main;
    }

    void LateUpdate()
    {
        if (mainCam == null) return;

        transform.LookAt(transform.position + mainCam.transform.rotation * Vector3.forward,
                         mainCam.transform.rotation * Vector3.up);

        Vector3 directionToCamera = (mainCam.transform.position - anchorPosition).normalized;
        transform.position = anchorPosition
                             + (Vector3.up * hoverHeight)
                             + (directionToCamera * pullTowardsCamera);
    }
}