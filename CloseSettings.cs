using UnityEngine;

public class CloseSettings : MonoBehaviour
{
    public GameObject SettingsMenu;

    public void CloseSettingsPanel() 
    {
        SettingsMenu.SetActive(false);
    }
}
 