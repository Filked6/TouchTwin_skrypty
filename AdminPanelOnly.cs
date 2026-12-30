using UnityEngine;
using UnityEngine.UI;

public class AdminPanelOnly : MonoBehaviour
{
    public Button[] buttonsToBlock;

    void OnEnable()
    {
        SetButtons(false);
    }

    void OnDisable()
    {
        SetButtons(true);
    }

    private void SetButtons(bool interactable)
    {
        if (buttonsToBlock == null) return;
        foreach (var b in buttonsToBlock)
        {
            if (b != null) b.interactable = interactable;
        }
    }
}