using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneLoader : MonoBehaviour
{
    // Sprawdza czy scena "Game" jest załadowana, inaczej ją ładuje
    void Start()
    {
        if (!SceneManager.GetSceneByName("Game").isLoaded)
        {
            StartCoroutine(LoadGameScene());
        }
    }

    // Korutyna do ładowania sceny "Game" w trybie addytywnym
    private IEnumerator LoadGameScene()
    {
        AsyncOperation op = SceneManager.LoadSceneAsync("Game", LoadSceneMode.Additive);
        op.allowSceneActivation = true;
        yield return op;

        Canvas[] allCanvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        
        foreach (Canvas canvas in allCanvases)
        {
            if (canvas.gameObject.name == "ButtonsCanvas" || canvas.gameObject.name == "StandardCanvas") 
            {
                canvas.gameObject.SetActive(false);
            }
        }
    }
}