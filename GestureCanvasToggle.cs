using UnityEngine;

public class GestureCanvasToggle : MonoBehaviour
{
    public static GestureCanvasToggle Instance;
    public GameObject gestureCanvas;
    public FullscreenGestureController fullscreenGestureController;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ApplyMode(ControlModeManager.currentMode);
    }

    public void ApplyMode(int mode)
    {
        bool useGestures = (mode == 1);

        if (gestureCanvas != null)
        {
            gestureCanvas.SetActive(useGestures);
        }

        if (fullscreenGestureController != null)
        {
            fullscreenGestureController.enabled = useGestures;
        }

        Debug.Log($"[GestureCanvasToggle] Tryb sterowania: {(useGestures ? "Gesty" : "Joystick")}. " +
                   $"GestureCanvas={useGestures}, FullscreenGestureController={useGestures}");
    }
}