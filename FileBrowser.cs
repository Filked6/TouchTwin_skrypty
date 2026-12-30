using UnityEngine;
using System.IO;
using WinForms = System.Windows.Forms;

public class FileBrowser : MonoBehaviour
{
    public ChangeFile changeFileScript;

    public void OpneFileExplorer()
    {
        WinForms.OpenFileDialog openFileDialog = new WinForms.OpenFileDialog();        
        openFileDialog.Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*";
        openFileDialog.Title = "Wybierz plik tileset.json";

        if (openFileDialog.ShowDialog() == WinForms.DialogResult.OK)
        {
            if (changeFileScript != null)
            {
                changeFileScript.AddNewModelFromBrowser(openFileDialog.FileName);
            }
        }
    }
}