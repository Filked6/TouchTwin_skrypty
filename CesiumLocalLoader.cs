using UnityEngine;
using CesiumForUnity;
using System.IO;

[RequireComponent(typeof(Cesium3DTileset))]
public class CesiumLocalLoader : MonoBehaviour
{
    public string nazwaFolderuModelu = "Kubatura_budynku"; 
    public string nazwaPlikuJson = "tileset.json";

    void Start()
    {
        Cesium3DTileset tileset = GetComponent<Cesium3DTileset>();

        string sciezkaDoPliku = Path.Combine(Application.streamingAssetsPath, nazwaFolderuModelu, nazwaPlikuJson);

        tileset.url = "file:///" + sciezkaDoPliku.Replace("\\", "/");
        
        tileset.RecreateTileset();
    }
}