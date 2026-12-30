using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using System.Collections.Generic;
using System.Linq;
using CesiumForUnity;

public static class CesiumPolygonGenerator
{
    // Struktura przechowująca dane poligonu do wygenerowania
    public struct PolygonData
    {
        public double lon, lat, height;
        public List<Vector2> localPoints;

        public List<Vector2> worldPointsXZ;
        public float worldY;
    }

    // Główna metoda realizująca:
    // 1. Walidacja i znalezienie CesiumGeoreference i utworzenie CesiumPolygonRasterOverlay jeśli nie ma.
    // 2. Usuwa wszystkie pozostałości, które zostały z wcześniejszych wywołań CreateDynamicPolygons.
    // 3. Pętla po wszystkich poligonach, tworzy GameObject, CesiumGlobeAnchor, CesiumCartographicPolygon i Spline.
    // 4. Dodaje poligon do CesiumPolygonRasterOverlay i włącza overlay, aby wymusić aktualizację. 
    public static void CreateDynamicPolygons(Cesium3DTileset targetTileset, List<PolygonData> polygons)
    {
        if (targetTileset == null || polygons == null || polygons.Count == 0)
        {
            Debug.LogError("Niepoprawne dane wejściowe dla poligonu lub brak referencji do mapy.");
            return;
        }

        CesiumGeoreference georeference = targetTileset.GetComponentInParent<CesiumGeoreference>(true);
        if (georeference == null)
            georeference = Object.FindAnyObjectByType<CesiumGeoreference>();
        if (georeference == null)
        {
            Debug.LogError("Nie znaleziono CesiumGeoreference w scenie!");
            return;
        }

        CesiumPolygonRasterOverlay currentOverlay = targetTileset.GetComponent<CesiumPolygonRasterOverlay>();
        if (currentOverlay == null)
            currentOverlay = targetTileset.gameObject.AddComponent<CesiumPolygonRasterOverlay>();

        List<Transform> stale = new List<Transform>();
        foreach (Transform child in georeference.transform)
        {
            if (child.name == "DynamicCartographicPolygon" || child.name.StartsWith("DynamicCartographicPolygon_"))
                stale.Add(child);
        }
        foreach (Transform old in stale)
        {
            CesiumCartographicPolygon oldPolygon = old.GetComponent<CesiumCartographicPolygon>();
            if (oldPolygon != null) currentOverlay.polygons.Remove(oldPolygon);

            if (Application.isPlaying) Object.Destroy(old.gameObject);
            else Object.DestroyImmediate(old.gameObject);
        }

        int created = 0;
        for (int i = 0; i < polygons.Count; i++)
        {
            PolygonData data = polygons[i];
            bool hasWorld = data.worldPointsXZ != null && data.worldPointsXZ.Count >= 3;
            if (!hasWorld && (data.localPoints == null || data.localPoints.Count < 3)) continue;

            GameObject polyObject = new GameObject($"DynamicCartographicPolygon_{i}");
            polyObject.transform.SetParent(georeference.transform, false);

            CesiumGlobeAnchor anchor = polyObject.AddComponent<CesiumGlobeAnchor>();
            anchor.longitudeLatitudeHeight = new double3(data.lon, data.lat, data.height);

            TryForceAnchorSync(anchor);

            List<Vector2> splinePoints;
            if (hasWorld)
            {
                float centerX = 0f, centerZ = 0f;
                foreach (Vector2 wp in data.worldPointsXZ) { centerX += wp.x; centerZ += wp.y; }
                centerX /= data.worldPointsXZ.Count;
                centerZ /= data.worldPointsXZ.Count;
                Vector3 intendedCenter = new Vector3(centerX, data.worldY, centerZ);
                Vector3 centerLocal = polyObject.transform.InverseTransformPoint(intendedCenter);

                splinePoints = new List<Vector2>(data.worldPointsXZ.Count);
                foreach (Vector2 wp in data.worldPointsXZ)
                {
                    Vector3 pointLocal = polyObject.transform.InverseTransformPoint(
                        new Vector3(wp.x, data.worldY, wp.y));
                    Vector3 d = pointLocal - centerLocal;
                    splinePoints.Add(new Vector2(d.x, d.z));
                }
            }
            else
            {
                splinePoints = data.localPoints;
            }

            if (i == 0)
                LogPlacementDiagnostics(georeference, polyObject, data, splinePoints);

            CesiumCartographicPolygon cartoPolygon = polyObject.AddComponent<CesiumCartographicPolygon>();
            SplineContainer splineContainer = polyObject.GetComponent<SplineContainer>();
            Spline spline = splineContainer.Spline;
            spline.Clear();

            for (int p = 0; p < splinePoints.Count; p++)
            {
                spline.Add(new BezierKnot(new float3(splinePoints[p].x, 0f, splinePoints[p].y)));
                spline.SetTangentMode(p, TangentMode.Linear);
            }
            spline.Closed = true;

            if (!currentOverlay.polygons.Contains(cartoPolygon))
                currentOverlay.polygons.Add(cartoPolygon);

            created++;
        }

        currentOverlay.invertSelection = false;

        currentOverlay.excludeSelectedTiles = false;

        currentOverlay.enabled = false;
        currentOverlay.enabled = true;

        Debug.Log($"Stare poligony usunięte, {created} nowych wygenerowanych i podpiętych pod {targetTileset.name}.");
    }

    // Pomocnicza metoda do logowania diagnostyki rozmieszczenia poligonu
    private static void LogPlacementDiagnostics(CesiumGeoreference geo, GameObject polyObject,
                                                PolygonData data, List<Vector2> splinePoints)
    {
        float spanX = splinePoints.Max(p => p.x) - splinePoints.Min(p => p.x);
        float spanZ = splinePoints.Max(p => p.y) - splinePoints.Min(p => p.y);
        Debug.Log($"[CesiumPolygon] Rozpiętość splajnu: X={spanX:F1} m, Z={spanZ:F1} m, punktów: {splinePoints.Count}.");
    }

    // Pomocnicza metoda do wymuszenia synchronizacji CesiumGlobeAnchor 
    private static void TryForceAnchorSync(CesiumGlobeAnchor anchor)
    {
        if (anchor == null) return;

        string[] candidateNames = { "Sync", "UpdateGeoreference", "RestorePreviousTransform" };
        System.Type type = anchor.GetType();

        foreach (string name in candidateNames)
        {
            try
            {
                var method = type.GetMethod(
                    name,
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance,
                    null, System.Type.EmptyTypes, null);

                if (method != null)
                {
                    method.Invoke(anchor, null);
                    return;
                }
            }
            catch (System.Exception)
            {
            }
        }
    }
}