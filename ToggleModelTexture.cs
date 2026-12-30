using UnityEngine;
using CesiumForUnity;

public class ToggleModelTexture : MonoBehaviour
{
    public Material outlineMaterial;

    // Znajduje wszystkie obiekty Cesium3DTileset (Oprócz Google Photorealistic 3D Tiles) w scenie i zmienia ich materiał na outlineMaterial.
    public void OnToggleValueChanged(bool showTexture)
    {
        Cesium3DTileset[] all = Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var tileset in all)
        {
            if (tileset == null) continue;
            if (tileset.gameObject.name == "Google Photorealistic 3D Tiles") continue;

            tileset.opaqueMaterial = showTexture ? null : outlineMaterial;
            tileset.RecreateTileset();
        }
    }
}