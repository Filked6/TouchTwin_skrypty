using UnityEngine;

// Zamknięcie aplikacji/ zatrzymanie istniejącej sesji w edytorze po kliknięciu play
public class AppManager : MonoBehaviour
{
    public void QuitApplication()
    {
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}