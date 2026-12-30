using UnityEngine;
using UnityEngine.EventSystems;

public class FloatingJoystick : MonoBehaviour, 
    IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Ustawienia")]
    public float maxRadius = 80f;          
    public float deadZone = 0.1f;          

    [Header("Referencje UI")]
    public RectTransform background;      
    public RectTransform knob;            

    public Vector2 Direction { get; private set; }  
    public float Magnitude   { get; private set; }  
    public bool  IsPressed   { get; private set; }

    private Canvas _canvas;
    private Camera _camera;

    void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
        _camera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay 
                  ? null 
                  : _canvas.worldCamera;

        background.gameObject.SetActive(false);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (UIModalState.IsBlocked) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)transform, 
            e.position, _camera, out Vector2 localPoint);

        background.anchoredPosition = localPoint;
        background.gameObject.SetActive(true);
        knob.anchoredPosition = Vector2.zero;
        IsPressed = true;

        OnDrag(e);
    }
    
    public void OnDrag(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            background, e.position, _camera, out Vector2 localPoint);

        Vector2 clamped = Vector2.ClampMagnitude(localPoint, maxRadius);
        knob.anchoredPosition = clamped;

        float magnitude = clamped.magnitude / maxRadius;

        if (magnitude < deadZone)
        {
            Direction  = Vector2.zero;
            Magnitude  = 0f;
        }
        else
        {
            float adjusted = (magnitude - deadZone) / (1f - deadZone);
            Direction  = clamped.normalized;
            Magnitude  = Mathf.Clamp01(adjusted);
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        background.gameObject.SetActive(false);
        knob.anchoredPosition = Vector2.zero;
        Direction  = Vector2.zero;
        Magnitude  = 0f;
        IsPressed  = false;
    }
}