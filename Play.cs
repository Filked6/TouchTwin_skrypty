using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Play : MonoBehaviour
{
    public GameObject settingsMenu;
    public GameObject menuUI; 
    private Dictionary<Canvas, bool> _canvasStateBeforeGame;

    private const string GameOnlyUiTag = "GameOnlyUI";

    // Metoda pomocnicza do włączania/wyłączania obiektów UI oznaczonych tagiem "GameOnlyUI"
    private void SetGameOnlyUiActive(bool active)
    {
        List<GameObject> tagged;
        try
        {
            tagged = FindAllWithTagIncludingInactive(GameOnlyUiTag);
        }
        catch (UnityException)
        {
            return;
        }

        foreach (GameObject go in tagged)
        {
            if (go != null) go.SetActive(active);
        }

        if (tagged.Count > 0)
            Debug.Log($"[Play] SetGameOnlyUiActive({active}): przełączono {tagged.Count} obiektów oznaczonych tagiem '{GameOnlyUiTag}'.");
    }


    private static List<GameObject> FindAllWithTagIncludingInactive(string tag)
    {
        var result = new List<GameObject>();
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (var go in all)
        {
            if (go == null) continue;
            if (!go.scene.IsValid() || !go.scene.isLoaded) continue;
            if (go.CompareTag(tag)) result.Add(go);
        }
        return result;
    }

    public void PlayGame()
    {
        if (settingsMenu != null && !settingsMenu.activeSelf)
        {
            SwitchToGame();
        }
    }
    // Metoda do przełączania się do trybu gry
    private void SwitchToGame()
    {
        Canvas[] allCanvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _canvasStateBeforeGame = new Dictionary<Canvas, bool>();
        System.Text.StringBuilder snapshotLog = new System.Text.StringBuilder("[Play] SwitchToGame - migawka Canvasów przed zmianą:\n");
        foreach (Canvas c in allCanvases)
        {
            _canvasStateBeforeGame[c] = c.gameObject.activeSelf;
            snapshotLog.AppendLine($"    '{c.gameObject.name}' -> activeSelf={c.gameObject.activeSelf}");
        }
        Debug.Log(snapshotLog.ToString());

        int matchedCount = 0;
        foreach (Canvas canvas in allCanvases)
        {
            if (canvas.gameObject.name == "GlobalOverlayCanvas" ||
                canvas.gameObject.name == "ButtonsCanvas" ||
                canvas.gameObject.name == "StandardCanvas")
            {
                canvas.gameObject.SetActive(true);
                matchedCount++;
            }
        }

        SetGameOnlyUiActive(true);

        AutoOrbitCamera orbit = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        SimpleCameraController freefly = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);

        if (orbit != null) orbit.enabled = false;
        if (freefly != null) freefly.enabled = true;

        if (GestureCanvasToggle.Instance != null)
        {
            GestureCanvasToggle.Instance.ApplyMode(ControlModeManager.currentMode);
        }

        SceneManager.SetActiveScene(SceneManager.GetSceneByName("Game"));

        if (menuUI != null)
        {
            menuUI.SetActive(false);
        }
    }

    // Metoda do powrotu do menu głównego
    public void BackToMenu()
    {
        SetGameOnlyUiActive(false);

        if (_canvasStateBeforeGame != null && _canvasStateBeforeGame.Count > 0)
        {
            int restored = 0;
            System.Text.StringBuilder restoreLog = new System.Text.StringBuilder("[Play] BackToMenu - przywrócenie stanu Canvasów:\n");
            foreach (var kvp in _canvasStateBeforeGame)
            {
                Canvas c = kvp.Key;
                if (c == null) continue; 
                c.gameObject.SetActive(kvp.Value);
                restoreLog.AppendLine($"    '{c.gameObject.name}' -> activeSelf={kvp.Value}");
                restored++;
            }
        }
        else
        {
            Canvas[] allCanvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas canvas in allCanvases)
            {
                if (canvas.gameObject.name == "ButtonsCanvas" || canvas.gameObject.name == "StandardCanvas")
                    canvas.gameObject.SetActive(false);
            }
        }

        ControlModeManager.currentMode = 0;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ApplyControlMode(0);
        }

        AutoOrbitCamera orbit = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        SimpleCameraController freefly = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);

        if (freefly != null) freefly.enabled = false;

        if (orbit != null)
        {
            orbit.enabled = true;
            if (orbit.targetModel != null)
                orbit.FocusOnModel(orbit.targetModel);
        }

        Scene menuScene = SceneManager.GetSceneByName("Menu");
        if (menuScene.IsValid())
            SceneManager.SetActiveScene(menuScene);

        if (menuUI != null)
        {
            menuUI.SetActive(true);
        }

        if (settingsMenu != null) settingsMenu.SetActive(false);

        Debug.Log("[Play] Powrót do menu zakończony.");
    }
}