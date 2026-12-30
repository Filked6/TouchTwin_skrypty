using UnityEngine;

public class ControlModeManager : MonoBehaviour
{
    public static int currentMode = 0; 

    // Przechowuje wartość wybranego trybu sterowania oraz zmienia widoczność canvasu
    public void OnDropdownValueChanged(int index)
    {
        currentMode = index;

        if (GestureCanvasToggle.Instance != null)
        {
            GestureCanvasToggle.Instance.ApplyMode(index);
        }
    }
}