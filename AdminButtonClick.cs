using UnityEngine;

public class AdminButtonClick : MonoBehaviour
{
    public GameObject SettingsMenu;
    private int clickCounter = 0;
    private float lastTimeClick = 0f;
    private float timeLimit = 4.0f; //Czas, w którym trzeba kliknac aby sie uruchomilo

    public void RegisterClick()
    {
        if (Time.time - lastTimeClick > timeLimit) //Reset licznika przy za małej liczbie kliknięć
        {
            clickCounter = 0;
        }

        clickCounter++;
        lastTimeClick = Time.time;

        Debug.Log("Click number: " + clickCounter);

        if (clickCounter >= 5)
        {
            SettingsOpen();
            clickCounter = 0;
        }
    }

    void SettingsOpen()
    {
        SettingsMenu.SetActive(true);
    }

}