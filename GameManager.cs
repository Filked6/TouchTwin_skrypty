using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem.EnhancedTouch;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("UI Kontrola")]
    public List<GameObject> joystickUI;
    public List<GameObject> gestureUI;

    void Awake() => Instance = this;

    void OnEnable() => EnhancedTouchSupport.Enable();

    public void ApplyControlMode(int mode)
    {
        bool useGestures = (mode == 1);
        foreach (var obj in joystickUI) obj.SetActive(!useGestures);
        foreach (var obj in gestureUI) obj.SetActive(useGestures);
    }

    public void BackToMenu()
    {
        Play playScript = Object.FindAnyObjectByType<Play>(FindObjectsInactive.Include);
        if (playScript != null)
        {
            playScript.BackToMenu();
        }
        else
        {
            Debug.LogWarning("[GameManager] BackToMenu: nie znaleziono komponentu Play w załadowanych scenach " +
                              "(scena Menu w ogóle nie jest załadowana?).");
        }
    }
}