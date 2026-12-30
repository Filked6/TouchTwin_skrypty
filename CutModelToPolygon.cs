using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using MIConvexHull;
using UnityEngine.Splines;
using Unity.Mathematics;
using CesiumForUnity;

public class CutModelToPolygon : MonoBehaviour
{
    [Header("Ustawienia Modelu")]
    public GameObject modelToTrack;
    public GameObject googleTileset;

    [Header("Ustawienia Alpha Shape")]
    public float alphaValue = 0f;
    [Range(0f, 1f)]
    private float minAreaPercentage = 0.1f;

    public float[] alphaCandidates = { 5f, 10f, 20f };

    [Header("Metoda siatki (otoczka wklęsła w każdym kwadracie)")]
    public bool useGridMethod = true;
    public float gridCellSizeMeters = 0f;
    public float cellOverlapMeters = 0f;
    public float fineCellSizeMeters = 0f;
    public int minPointsPerCell = 3;
    public bool fillEnclosedHoles = true;
    public float minPolygonAreaSquareMeters = 25f;

    [Header("Próbkowanie powierzchni modelu")]
    public float surfaceSampleStepMeters = 4f;

    public int sampleBudgetPerModel = 400000;

    [Header("Ustawienia Filtrowania Wierzchołków")]

    [Header("Ustawienia Filtrowania Wierzchołków")]
    [Range(0.05f, 1.0f)]
    public float groundLevelRatio = 1.0f;

    public float roundingPrecision = 100f;

    private List<List<Vector2>> finalPolygons = new List<List<Vector2>>();
    private float drawHeightGizmo = 0f;

    [Header("Ustawienia oczekiwania na geometrię")]
    public float meshWaitTimeout = 20f;
    public float meshPollInterval = 0.5f;

    private static Vector3 GetOriginWorldPosition()
    {
        CesiumGeoreference geo = UnityEngine.Object.FindAnyObjectByType<CesiumGeoreference>();
        return geo != null ? geo.transform.position : Vector3.zero;
    }

    [ContextMenu("Uruchom Generowanie Otoczki")]
    public void RunTheScript()
    {
        StartCoroutine(RunTheScriptCoroutine());
    }

    public System.Collections.IEnumerator RunTheScriptCoroutine()
    {
        Debug.Log("[CutPolygon-DEBUG] Generowanie poligonu...");

        if (modelToTrack == null)
        {
            Debug.LogError("[CutPolygon-DEBUG] Brak przypisanego modelu do wycięcia");
            yield break;
        }

        float elapsed = 0f;
        while (!AllChildrenHaveMesh(modelToTrack) && elapsed < meshWaitTimeout)
        {
            yield return new WaitForSeconds(meshPollInterval);
            elapsed += meshPollInterval;
        }

        List<GameObject> modelRoots = GetModelRoots(modelToTrack);

        CesiumGeoreference geoForLocal = null;
        if (googleTileset != null)
            geoForLocal = googleTileset.GetComponentInParent<CesiumGeoreference>(true);
        if (geoForLocal == null)
            geoForLocal = UnityEngine.Object.FindAnyObjectByType<CesiumGeoreference>();

        if (geoForLocal == null)
        {
            Debug.LogError("[CutPolygon-DEBUG] Nie znaleziono CesiumGeoreference - nie da się przeliczyć punktów do układu lokalnego.");
            yield break;
        }

        Transform geoTransform = geoForLocal.transform;
        Debug.Log($"[CutPolygon-DEBUG] Układ odniesienia: georeferencja na {geoTransform.position}, " +
                  $"obrót {geoTransform.rotation.eulerAngles} - analiza prowadzona w jej układzie lokalnym.");

        const float FarGeometryThreshold = 50000f;

        List<List<Vector3>> perModelPoints3D = new List<List<Vector3>>();
        int totalRaw = 0, totalFarDropped = 0;

        foreach (GameObject root in modelRoots)
        {
            List<Vector3> ptsWorld = (surfaceSampleStepMeters > 0f)
                ? ExtractDensifiedSurfacePoints(root, surfaceSampleStepMeters, sampleBudgetPerModel)
                : ExtractVerticesFromTile(root);

            totalRaw += ptsWorld.Count;

            List<Vector3> pts = new List<Vector3>(ptsWorld.Count);
            foreach (Vector3 w in ptsWorld)
                pts.Add(geoTransform.InverseTransformPoint(w));

            int before = pts.Count;
            List<Vector3> near = pts.Where(p => p.magnitude <= FarGeometryThreshold).ToList();
            if (near.Count >= 3)
            {
                totalFarDropped += before - near.Count;
                pts = near;
            }

            if (pts.Count >= 3)
                perModelPoints3D.Add(pts);
        }

        Debug.Log($"[CutPolygon-DEBUG] Modeli do analizy: {perModelPoints3D.Count} (z {modelRoots.Count} obiektów). " +
                  $"Pobrano łącznie {totalRaw} punktów powierzchni (po {elapsed:F1}s oczekiwania" +
                  (surfaceSampleStepMeters > 0f ? $", dogęszczanie co ~{surfaceSampleStepMeters:F1} m)." : ")."));

        if (totalFarDropped > 0)
            Debug.LogWarning($"[CutPolygon-DEBUG] Odfiltrowano {totalFarDropped} punktów osieroconej geometrii " +
                             $">{FarGeometryThreshold / 1000f:F0} km od origin.");

        if (perModelPoints3D.Count == 0)
        {
            Debug.LogError($"[CutPolygon-DEBUG] Zbyt mało punktów (<3) mimo {meshWaitTimeout}s oczekiwania.");
            yield break;
        }

        drawHeightGizmo = perModelPoints3D.Max(list => list.Max(p => p.y)) + 1.0f;

        List<List<Vector2>> perModel2D = new List<List<Vector2>>();
        foreach (var pts3d in perModelPoints3D)
        {
            List<Vector2> flat = Transform3DTo2D(pts3d, groundLevelRatio, roundingPrecision);
            if (flat.Count < 3) flat = Transform3DTo2D(pts3d, 1.0f, roundingPrecision);
            if (flat.Count >= 3) perModel2D.Add(flat);
        }

        if (perModel2D.Count == 0)
        {
            Debug.LogError("[CutPolygon-DEBUG] Po rzucie na 2D nie został żaden model z >=3 punktami.");
            yield break;
        }

        Debug.Log($"[CutPolygon-DEBUG] Po filtrowaniu gruntu: {perModel2D.Sum(l => l.Count)} unikalnych punktów 2D " +
                  $"w {perModel2D.Count} modelu/ach.");

        float offsetX = perModel2D.Sum(l => l.Sum(p => p.x)) / perModel2D.Sum(l => l.Count);
        float offsetZ = perModel2D.Sum(l => l.Sum(p => p.y)) / perModel2D.Sum(l => l.Count);

        List<List<Vector2>> perModelLocal = perModel2D
            .Select(l => l.Select(p => new Vector2(p.x - offsetX, p.y - offsetZ)).ToList())
            .ToList();
        List<Vector2> localPoints = perModelLocal.SelectMany(l => l).ToList();

        float spanX = localPoints.Max(p => p.x) - localPoints.Min(p => p.x);
        float spanZ = localPoints.Max(p => p.y) - localPoints.Min(p => p.y);
        Debug.Log($"[CutPolygon-DEBUG] Zakres lokalny (wszystkie modele): X={spanX:F1}, Z={spanZ:F1}");

        List<List<Vector2>> bestPolygons = null;
        float bestTotalArea = -1f;
        float bestAlpha = -1f;

        if (bestPolygons == null && useGridMethod)
        {
            List<List<Vector2>> gridPolygons = GenerateGridOutlineMultiModel(perModelLocal);

            if (gridPolygons.Count > 0)
            {
                int beforeArea = gridPolygons.Count;
                gridPolygons = gridPolygons
                    .Where(poly => CalculatePolygonArea(poly) >= minPolygonAreaSquareMeters)
                    .OrderByDescending(poly => CalculatePolygonArea(poly))
                    .ToList();

                if (gridPolygons.Count > 0)
                {
                    bestPolygons = gridPolygons;
                    bestTotalArea = gridPolygons.Sum(poly => CalculatePolygonArea(poly));
                    Debug.Log($"[CutPolygon-DEBUG] Metoda siatki: {beforeArea} poligon(ów) po scaleniu, " +
                              $"{bestPolygons.Count} po odrzuceniu mniejszych niż {minPolygonAreaSquareMeters:F0} m2, " +
                              $"łączne pole {bestTotalArea:F0} m2.");
                }
                else
                {
                    Debug.LogWarning($"[CutPolygon-DEBUG] Wszystkie {beforeArea} poligon(ów) odrzucone przez próg " +
                                     $"{minPolygonAreaSquareMeters:F0} m2 - mniejsza wartość dla minPolygonAreaSquareMeters. Następnie Alpha Shape.");
                }
            }
            else
            {
                Debug.LogWarning("[CutPolygon-DEBUG] Metoda siatki nie dała żadnego poligonu - następnie Alpha Shape.");
            }
        }

        if (bestPolygons == null)
        {
            float[] candidates = (alphaValue > 0f) ? new float[] { alphaValue } : alphaCandidates;
            bestAlpha = candidates[0];

            foreach (float candidateAlpha in candidates)
            {
                GenerateAlphaShape(localPoints, candidateAlpha);

                if (finalPolygons.Count == 0)
                {
                    Debug.Log($"[CutPolygon-DEBUG] Alpha={candidateAlpha:F1}: 0 poligonów.");
                    continue;
                }

                List<List<Vector2>> cleaned = finalPolygons.OrderByDescending(poly => CalculatePolygonArea(poly)).ToList();
                float maxAreaHere = CalculatePolygonArea(cleaned[0]);
                float thresholdHere = maxAreaHere * minAreaPercentage;
                cleaned = cleaned.Where(poly => CalculatePolygonArea(poly) >= thresholdHere).ToList();

                float totalArea = cleaned.Sum(poly => CalculatePolygonArea(poly));
                Debug.Log($"[CutPolygon-DEBUG] Alpha={candidateAlpha:F1}: {cleaned.Count} poligon(ów) po czyszczeniu, łączne pole {totalArea:F0}.");

                if (totalArea > bestTotalArea)
                {
                    bestTotalArea = totalArea;
                    bestPolygons = cleaned;
                    bestAlpha = candidateAlpha;
                }
            }
        }

        if (bestPolygons == null)
        {
            Debug.LogWarning("[CutPolygon-DEBUG] Żadna metoda nie dała poligonów. Teraz Convex Hull całości.");
            bestPolygons = new List<List<Vector2>> { GenerateConvexHull(localPoints) };
            bestTotalArea = CalculatePolygonArea(bestPolygons[0]);
        }

        finalPolygons = bestPolygons;
        if (bestAlpha > 0f)
            Debug.Log($"[CutPolygon-DEBUG] Wybrano Alpha={bestAlpha:F1} (największe łączne pole: {bestTotalArea:F0}, {finalPolygons.Count} poligon(ów)).");
        else
            Debug.Log($"[CutPolygon-DEBUG] Wynik końcowy: {finalPolygons.Count} poligon(ów), łączne pole {bestTotalArea:F0}.");

        CesiumGeoreference geo = null;
        if (googleTileset != null)
            geo = googleTileset.GetComponentInParent<CesiumGeoreference>(true);
        if (geo == null)
            geo = UnityEngine.Object.FindAnyObjectByType<CesiumGeoreference>();
        if (geo == null)
        {
            Debug.LogError("[CutPolygon-DEBUG] Nie znaleziono CesiumGeoreference!");
            yield break;
        }

        List<CesiumPolygonGenerator.PolygonData> exportPolygons = new List<CesiumPolygonGenerator.PolygonData>();

        foreach (var localPoly in finalPolygons)
        {
            List<Vector2> geoLocalPolygon = localPoly.Select(p => new Vector2(p.x + offsetX, p.y + offsetZ)).ToList();

            float sumX = geoLocalPolygon.Average(p => p.x);
            float sumZ = geoLocalPolygon.Average(p => p.y);
            Vector3 pieceCenterLocal = new Vector3(sumX, drawHeightGizmo - 1f, sumZ);

            List<Vector2> localPolygonPoints = geoLocalPolygon.Select(p => new Vector2(p.x - sumX, p.y - sumZ)).ToList();

            double3 ecef        = geo.TransformUnityPositionToEarthCenteredEarthFixed(new double3(pieceCenterLocal.x, pieceCenterLocal.y, pieceCenterLocal.z));
            double3 pieceCoords = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(ecef);

            exportPolygons.Add(new CesiumPolygonGenerator.PolygonData
            {
                lon = pieceCoords.x,
                lat = pieceCoords.y,
                height = pieceCoords.z,
                localPoints = localPolygonPoints
            });
        }

        Debug.Log("[CutPolygon-DEBUG] Przerzucenie danych do CreateDynamicPolygons...");
        CesiumPolygonGenerator.CreateDynamicPolygons(
            googleTileset.GetComponent<Cesium3DTileset>(),
            exportPolygons
        );
    }

    public static bool AllChildrenHaveMesh(GameObject root)
    {
        const float FarGeometryThreshold = 50000f;

        if (root.transform.childCount == 0)
            return HasNearGeometry(root, FarGeometryThreshold);

        foreach (Transform child in root.transform)
        {
            if (!HasNearGeometry(child.gameObject, FarGeometryThreshold))
                return false;
        }
        return true;
    }

    private static bool HasNearGeometry(GameObject go, float maxDistance)
    {
        Vector3 origin = GetOriginWorldPosition();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if ((r.bounds.center - origin).magnitude <= maxDistance) return true;
        return false;
    }

    public static List<Vector3> ExtractDensifiedSurfacePoints(GameObject tileObject, float maxEdgeMeters, int pointBudget)
    {
        MeshFilter[] meshFilters = tileObject.GetComponentsInChildren<MeshFilter>();
        List<Vector3> allPoints = new List<Vector3>();
        Stack<(Vector3 a, Vector3 b, Vector3 c)> stack = new Stack<(Vector3, Vector3, Vector3)>();

        double totalArea = 0.0;
        foreach (var mf in meshFilters)
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) continue;

            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Transform t = mf.transform;

            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                Vector3 a = t.TransformPoint(verts[tris[k]]);
                Vector3 b = t.TransformPoint(verts[tris[k + 1]]);
                Vector3 c = t.TransformPoint(verts[tris[k + 2]]);
                totalArea += Vector3.Cross(b - a, c - a).magnitude * 0.5;
                stack.Push((a, b, c));
            }
        }

        float effectiveStep = maxEdgeMeters;
        if (pointBudget > 1000 && totalArea > 0.0)
        {
            float budgetStep = Mathf.Sqrt((float)(totalArea * 3.0 / (0.43 * pointBudget)));
            if (budgetStep > effectiveStep)
            {
                Debug.LogWarning($"[CutPolygon-DEBUG] Model '{tileObject.name}': powierzchnia ~{totalArea:F0} m2 przy kroku " +
                                 $"{maxEdgeMeters:F1} m przekroczyłaby budżet {pointBudget} punktów - zwiększanie do {budgetStep:F1} m.");
                effectiveStep = budgetStep;
            }
        }

        float maxEdgeSqr = effectiveStep * effectiveStep;

        Debug.Log($"[CutPolygon-DEBUG] Model '{tileObject.name}': {meshFilters.Length} MeshFilter, " +
                  $"powierzchnia ~{totalArea:F0} m2, krok próbkowania {effectiveStep:F1} m.");

        while (stack.Count > 0)
        {
            var (a, b, c) = stack.Pop();

            float ab = (a - b).sqrMagnitude;
            float bc = (b - c).sqrMagnitude;
            float ca = (c - a).sqrMagnitude;

            if (ab <= maxEdgeSqr && bc <= maxEdgeSqr && ca <= maxEdgeSqr)
            {
                allPoints.Add(a); allPoints.Add(b); allPoints.Add(c);
                continue;
            }

            if (ab >= bc && ab >= ca)
            {
                Vector3 m = (a + b) * 0.5f;
                stack.Push((a, m, c));
                stack.Push((m, b, c));
            }
            else if (bc >= ab && bc >= ca)
            {
                Vector3 m = (b + c) * 0.5f;
                stack.Push((b, m, a));
                stack.Push((m, c, a));
            }
            else
            {
                Vector3 m = (c + a) * 0.5f;
                stack.Push((c, m, b));
                stack.Push((m, a, b));
            }
        }

        return allPoints;
    }

    public static List<Vector3> ExtractVerticesFromTile(GameObject tileObject)
    {
        MeshFilter[] meshFilters = tileObject.GetComponentsInChildren<MeshFilter>();
        List<Vector3> allPoints  = new List<Vector3>();

        Debug.Log($"[CutPolygon-DEBUG] Znaleziono MeshFilter: {meshFilters.Length}");

        foreach (var mf in meshFilters)
        {
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) continue;
            foreach (var v in mesh.vertices)
                allPoints.Add(mf.transform.TransformPoint(v));
        }
        return allPoints;
    }

    public static List<Vector2> Transform3DTo2D(List<Vector3> points3d, float groundRatio = 1.0f, float precision = 100f)
    {
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var p in points3d)
        {
            if (p.y < minY) minY = p.y;
            if (p.y > maxY) maxY = p.y;
        }

        float cutoffY = minY + (maxY - minY) * groundRatio;
        Debug.Log($"[CutPolygon-DEBUG] Filtrowanie Y: min={minY:F2}, max={maxY:F2}, cutoff={cutoffY:F2} (ratio={groundRatio})");

        HashSet<(float, float)> uniquePoints = new HashSet<(float, float)>();
        List<Vector2> result = new List<Vector2>();

        foreach (var p in points3d)
        {
            if (p.y > cutoffY) continue;
            float rx = Mathf.Round(p.x * precision) / precision;
            float rz = Mathf.Round(p.z * precision) / precision;
            if (uniquePoints.Add((rx, rz)))
                result.Add(new Vector2(p.x, p.z));
        }
        return result;
    }

    private void GenerateAlphaShape(List<Vector2> points, float alpha)
    {
        finalPolygons.Clear();
        List<int[]> delaunayTriangles = GetDelaunayTriangles(points);
        Dictionary<(int, int), int> edgeCounts = new Dictionary<(int, int), int>();

        foreach (var tri in delaunayTriangles)
        {
            if (CalculateCircumradius(points[tri[0]], points[tri[1]], points[tri[2]]) <= alpha)
            {
                AddEdge(edgeCounts, tri[0], tri[1]);
                AddEdge(edgeCounts, tri[1], tri[2]);
                AddEdge(edgeCounts, tri[2], tri[0]);
            }
        }
        finalPolygons = GroupEdgesIntoPolygons(
            edgeCounts.Where(kvp => kvp.Value == 1).Select(kvp => kvp.Key).ToList(),
            points
        );
    }

    private List<List<Vector2>> GroupEdgesIntoPolygons(List<(int, int)> edges, List<Vector2> points)
    {
        List<List<Vector2>> polygons = new List<List<Vector2>>();
        Dictionary<int, List<int>> adjacency = new Dictionary<int, List<int>>();

        foreach (var e in edges)
        {
            if (!adjacency.ContainsKey(e.Item1)) adjacency[e.Item1] = new List<int>();
            if (!adjacency.ContainsKey(e.Item2)) adjacency[e.Item2] = new List<int>();
            adjacency[e.Item1].Add(e.Item2);
            adjacency[e.Item2].Add(e.Item1);
        }

        HashSet<int> visited = new HashSet<int>();
        foreach (var startNode in adjacency.Keys)
        {
            if (visited.Contains(startNode)) continue;

            List<Vector2> currentPolygon = new List<Vector2>();
            int current  = startNode;
            int previous = -1;

            while (true)
            {
                visited.Add(current);
                currentPolygon.Add(points[current]);

                int next = -1;
                if (adjacency.ContainsKey(current))
                    foreach (int neighbor in adjacency[current])
                        if (neighbor != previous && !visited.Contains(neighbor)) { next = neighbor; break; }

                if (next == -1) break;
                previous = current;
                current  = next;
            }
            if (currentPolygon.Count >= 3) polygons.Add(currentPolygon);
        }
        return polygons;
    }


    private List<Vector2> GenerateConvexHull(List<Vector2> points)
    {
        if (points == null || points.Count < 3) return points;
        var hull = ConvexHull.Create(points.Select((p, i) => new Point2D(p.x, p.y, i)).ToList());
        List<Vector2> hullPoints = hull.Points.Select(v => new Vector2((float)v.Position[0], (float)v.Position[1])).ToList();
        Vector2 centroid = new Vector2(hullPoints.Average(p => p.x), hullPoints.Average(p => p.y));
        return hullPoints.OrderBy(p => Mathf.Atan2(p.y - centroid.y, p.x - centroid.x)).ToList();
    }

    private List<List<Vector2>> GenerateGridOutlineMultiModel(List<List<Vector2>> models)
    {
        const long MaxFineCells = 6_000_000; 

        float gMinX = models.Min(l => l.Min(p => p.x));
        float gMaxX = models.Max(l => l.Max(p => p.x));
        float gMinY = models.Min(l => l.Min(p => p.y));
        float gMaxY = models.Max(l => l.Max(p => p.y));
        float gSpanX = Mathf.Max(gMaxX - gMinX, 0.01f);
        float gSpanY = Mathf.Max(gMaxY - gMinY, 0.01f);

        float fine;
        if (fineCellSizeMeters > 0f)
        {
            fine = fineCellSizeMeters;
        }
        else
        {
            float smallestSpan = models.Min(l =>
                Mathf.Max(l.Max(p => p.x) - l.Min(p => p.x), l.Max(p => p.y) - l.Min(p => p.y)));
            float smallestCell = (gridCellSizeMeters > 0f) ? gridCellSizeMeters : Mathf.Clamp(smallestSpan / 16f, 10f, 60f);
            fine = Mathf.Clamp(smallestCell / 10f, 0.5f, 3f);
        }

        while ((long)Mathf.CeilToInt(gSpanX / fine) * Mathf.CeilToInt(gSpanY / fine) > MaxFineCells)
            fine *= 1.5f;

        int fx = Mathf.Max(1, Mathf.CeilToInt(gSpanX / fine));
        int fy = Mathf.Max(1, Mathf.CeilToInt(gSpanY / fine));
        bool[,] global = new bool[fx, fy];

        for (int m = 0; m < models.Count; m++)
        {
            BuildModelMaskInto(models[m], m, global, gMinX, gMinY, fine, fx, fy);
        }

        List<List<Vector2>> outline = TraceGridBoundaries(global, fx, fy, gMinX, gMinY, fine);
        Debug.Log($"[CutPolygon-DEBUG] Scalanie wszystkich modeli na wspólnej siatce {fx}x{fy} (bok {fine:F1} m): " +
                  $"{outline.Count} poligon(ów).");
        return outline;
    }

    private void BuildModelMaskInto(List<Vector2> pts, int modelIndex, bool[,] global,
                                    float gMinX, float gMinY, float fine, int fx, int fy)
    {
        float minX = pts.Min(p => p.x), maxX = pts.Max(p => p.x);
        float minY = pts.Min(p => p.y), maxY = pts.Max(p => p.y);
        float spanX = Mathf.Max(maxX - minX, 0.01f);
        float spanY = Mathf.Max(maxY - minY, 0.01f);
        float maxSpan = Mathf.Max(spanX, spanY);

        float cellSize = (gridCellSizeMeters > 0f)
            ? gridCellSizeMeters
            : Mathf.Clamp(maxSpan / 16f, 10f, 60f);

        float overlap = (cellOverlapMeters > 0f)
            ? cellOverlapMeters
            : Mathf.Max(2f, cellSize * 0.15f);

        int nx = Mathf.Max(1, Mathf.CeilToInt(spanX / cellSize));
        int ny = Mathf.Max(1, Mathf.CeilToInt(spanY / cellSize));

        List<Vector2>[,] cellPoints = new List<Vector2>[nx, ny];
        foreach (var p in pts)
        {
            float dx = p.x - minX;
            float dy = p.y - minY;
            int iMin = Mathf.Clamp(Mathf.FloorToInt((dx - overlap) / cellSize), 0, nx - 1);
            int iMax = Mathf.Clamp(Mathf.FloorToInt((dx + overlap) / cellSize), 0, nx - 1);
            int jMin = Mathf.Clamp(Mathf.FloorToInt((dy - overlap) / cellSize), 0, ny - 1);
            int jMax = Mathf.Clamp(Mathf.FloorToInt((dy + overlap) / cellSize), 0, ny - 1);
            for (int i = iMin; i <= iMax; i++)
                for (int j = jMin; j <= jMax; j++)
                {
                    if (cellPoints[i, j] == null) cellPoints[i, j] = new List<Vector2>();
                    cellPoints[i, j].Add(p);
                }
        }

        int required = Mathf.Max(3, minPointsPerCell);
        List<List<Vector2>> cellHulls = new List<List<Vector2>>();
        int cellsUsed = 0;

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                if (cellPoints[i, j] == null || cellPoints[i, j].Count < required) continue;
                List<List<Vector2>> hulls = BuildCellHulls(cellPoints[i, j]);
                if (hulls.Count > 0)
                {
                    cellHulls.AddRange(hulls);
                    cellsUsed++;
                }
            }
        }

        Debug.Log($"[CutPolygon-DEBUG] Model {modelIndex}: siatka {nx}x{ny} (kwadrat analizy {cellSize:F1} m, " +
                  $"zakładka {overlap:F1} m), {cellsUsed} kwadratów z punktami, {cellHulls.Count} lokalnych otoczek.");

        if (cellHulls.Count == 0) return;

        int baseI = Mathf.Clamp(Mathf.FloorToInt((minX - gMinX) / fine) - 1, 0, fx - 1);
        int baseJ = Mathf.Clamp(Mathf.FloorToInt((minY - gMinY) / fine) - 1, 0, fy - 1);
        int endI  = Mathf.Clamp(Mathf.CeilToInt((maxX - gMinX) / fine) + 1, 0, fx - 1);
        int endJ  = Mathf.Clamp(Mathf.CeilToInt((maxY - gMinY) / fine) + 1, 0, fy - 1);

        int mw = endI - baseI + 1;
        int mh = endJ - baseJ + 1;
        if (mw < 1 || mh < 1) return;

        bool[,] mask = new bool[mw, mh];

        foreach (var hull in cellHulls)
        {
            float hMinX = hull.Min(p => p.x), hMaxX = hull.Max(p => p.x);
            float hMinY = hull.Min(p => p.y), hMaxY = hull.Max(p => p.y);
            int fiMin = Mathf.Clamp(Mathf.FloorToInt((hMinX - gMinX) / fine) - baseI, 0, mw - 1);
            int fiMax = Mathf.Clamp(Mathf.CeilToInt((hMaxX - gMinX) / fine) - baseI, 0, mw - 1);
            int fjMin = Mathf.Clamp(Mathf.FloorToInt((hMinY - gMinY) / fine) - baseJ, 0, mh - 1);
            int fjMax = Mathf.Clamp(Mathf.CeilToInt((hMaxY - gMinY) / fine) - baseJ, 0, mh - 1);

            for (int fi = fiMin; fi <= fiMax; fi++)
            {
                for (int fj = fjMin; fj <= fjMax; fj++)
                {
                    if (mask[fi, fj]) continue;
                    Vector2 center = new Vector2(gMinX + (baseI + fi + 0.5f) * fine,
                                                 gMinY + (baseJ + fj + 0.5f) * fine);
                    if (PointInPolygon(center, hull))
                        mask[fi, fj] = true;
                }
            }
        }

        if (fillEnclosedHoles)
            FillEnclosedGridHoles(mask, mw, mh);

        for (int i = 0; i < mw; i++)
            for (int j = 0; j < mh; j++)
                if (mask[i, j]) global[baseI + i, baseJ + j] = true;
    }

    private static List<GameObject> GetModelRoots(GameObject root)
    {
        List<GameObject> result = new List<GameObject>();

        if (root.transform.childCount == 0)
        {
            result.Add(root);
            return result;
        }

        foreach (Transform child in root.transform)
        {
            if (child.GetComponentsInChildren<MeshFilter>().Length > 0)
                result.Add(child.gameObject);
        }

        if (result.Count == 0)
            result.Add(root);

        return result;
    }

    private List<List<Vector2>> BuildCellHulls(List<Vector2> cellPts)
    {
        const float MinPieceArea = 1f; 

        float[] candidates = (alphaValue > 0f) ? new float[] { alphaValue } : alphaCandidates;

        List<List<Vector2>> best = null;
        float bestArea = -1f;

        try
        {
            foreach (float candidateAlpha in candidates)
            {
                GenerateAlphaShape(cellPts, candidateAlpha);
                List<List<Vector2>> pieces = finalPolygons
                    .Where(poly => poly.Count >= 3 && CalculatePolygonArea(poly) >= MinPieceArea)
                    .Select(poly => new List<Vector2>(poly))
                    .ToList();
                if (pieces.Count == 0) continue;

                float total = pieces.Sum(poly => CalculatePolygonArea(poly));
                if (total > bestArea)
                {
                    bestArea = total;
                    best = pieces;
                }
            }
        }
        catch (System.Exception)
        {
            best = null; 
        }

        if (best != null && best.Count > 0)
            return best;

        try
        {
            List<Vector2> hull = GenerateConvexHull(cellPts);
            if (hull != null && hull.Count >= 3 && CalculatePolygonArea(hull) >= MinPieceArea)
                return new List<List<Vector2>> { hull };
        }
        catch (System.Exception) { }

        return new List<List<Vector2>>();
    }

    private static bool PointInPolygon(Vector2 p, List<Vector2> polygon)
    {
        bool inside = false;
        int n = polygon.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];
            if ((a.y > p.y) != (b.y > p.y) &&
                p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
            {
                inside = !inside;
            }
        }
        return inside;
    }

    private static void FillEnclosedGridHoles(bool[,] occupied, int nx, int ny)
    {
        bool[,] reachable = new bool[nx, ny];
        Stack<(int i, int j)> stack = new Stack<(int, int)>();

        void TryPush(int i, int j)
        {
            if (i < 0 || j < 0 || i >= nx || j >= ny) return;
            if (occupied[i, j] || reachable[i, j]) return;
            reachable[i, j] = true;
            stack.Push((i, j));
        }

        for (int i = 0; i < nx; i++) { TryPush(i, 0); TryPush(i, ny - 1); }
        for (int j = 0; j < ny; j++) { TryPush(0, j); TryPush(nx - 1, j); }

        while (stack.Count > 0)
        {
            var (ci, cj) = stack.Pop();
            TryPush(ci - 1, cj); TryPush(ci + 1, cj);
            TryPush(ci, cj - 1); TryPush(ci, cj + 1);
        }

        int filled = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                if (!occupied[i, j] && !reachable[i, j]) { occupied[i, j] = true; filled++; }

        if (filled > 0)
            Debug.Log($"[CutPolygon-DEBUG] Wypełniono {filled} kwadrat(ów) wewnętrznych dziur.");
    }

    private static List<List<Vector2>> TraceGridBoundaries(bool[,] occupied, int nx, int ny,
                                                           float originX, float originY, float cellSize)
    {
        bool IsOccupied(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && occupied[i, j];

        var edgeFrom = new List<(int x, int y)>();
        var edgeTo   = new List<(int x, int y)>();

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                if (!occupied[i, j]) continue;
                if (!IsOccupied(i, j - 1)) { edgeFrom.Add((i, j));         edgeTo.Add((i + 1, j)); }         // dolny bok
                if (!IsOccupied(i + 1, j)) { edgeFrom.Add((i + 1, j));     edgeTo.Add((i + 1, j + 1)); }     // prawy bok
                if (!IsOccupied(i, j + 1)) { edgeFrom.Add((i + 1, j + 1)); edgeTo.Add((i, j + 1)); }         // górny bok
                if (!IsOccupied(i - 1, j)) { edgeFrom.Add((i, j + 1));     edgeTo.Add((i, j)); }             // lewy bok
            }
        }

        var edgesByStart = new Dictionary<(int, int), List<int>>();
        for (int e = 0; e < edgeFrom.Count; e++)
        {
            if (!edgesByStart.TryGetValue(edgeFrom[e], out var list))
            {
                list = new List<int>();
                edgesByStart[edgeFrom[e]] = list;
            }
            list.Add(e);
        }

        bool[] used = new bool[edgeFrom.Count];
        var polygons = new List<List<Vector2>>();

        for (int startEdge = 0; startEdge < edgeFrom.Count; startEdge++)
        {
            if (used[startEdge]) continue;

            var loopCorners = new List<(int x, int y)>();
            (int x, int y) startVertex = edgeFrom[startEdge];
            int current = startEdge;

            while (true)
            {
                used[current] = true;
                loopCorners.Add(edgeFrom[current]);

                (int x, int y) endVertex = edgeTo[current];
                if (endVertex.x == startVertex.x && endVertex.y == startVertex.y)
                    break; 

                int dirX = edgeTo[current].x - edgeFrom[current].x;
                int dirY = edgeTo[current].y - edgeFrom[current].y;

                int next = -1;
                int bestScore = int.MinValue;
                if (edgesByStart.TryGetValue(endVertex, out var candidates))
                {
                    foreach (int c in candidates)
                    {
                        if (used[c]) continue;
                        int cdX = edgeTo[c].x - edgeFrom[c].x;
                        int cdY = edgeTo[c].y - edgeFrom[c].y;
                        int cross = dirX * cdY - dirY * cdX; 
                        int dot   = dirX * cdX + dirY * cdY; 
                        int score = (cross > 0) ? 2 : (dot > 0 ? 1 : 0);
                        if (score > bestScore) { bestScore = score; next = c; }
                    }
                }

                if (next == -1) break;
                current = next;
            }

            if (loopCorners.Count < 4) continue; 

            List<Vector2> polygon = loopCorners
                .Select(c => new Vector2(originX + c.x * cellSize, originY + c.y * cellSize))
                .ToList();
            polygon = SimplifyCollinear(polygon);
            if (polygon.Count >= 3)
                polygons.Add(polygon);
        }

        return polygons;
    }

    private static List<Vector2> SimplifyCollinear(List<Vector2> polygon)
    {
        int n = polygon.Count;
        var result = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = polygon[(i - 1 + n) % n];
            Vector2 curr = polygon[i];
            Vector2 next = polygon[(i + 1) % n];
            float cross = (curr.x - prev.x) * (next.y - curr.y) - (curr.y - prev.y) * (next.x - curr.x);
            if (Mathf.Abs(cross) > 1e-4f)
                result.Add(curr);
        }
        return result;
    }

    private float CalculateCircumradius(Vector2 A, Vector2 B, Vector2 C)
    {
        float a    = Vector2.Distance(B, C), b = Vector2.Distance(A, C), c = Vector2.Distance(A, B);
        float area = Mathf.Abs(A.x * (B.y - C.y) + B.x * (C.y - A.y) + C.x * (A.y - B.y)) / 2f;
        return (area < 0.0001f) ? float.MaxValue : (a * b * c) / (4f * area);
    }

    private float CalculatePolygonArea(List<Vector2> polygon)
    {
        float area = 0;
        for (int i = 0; i < polygon.Count; i++)
            area += (polygon[i].x * polygon[(i + 1) % polygon.Count].y)
                  - (polygon[(i + 1) % polygon.Count].x * polygon[i].y);
        return Mathf.Abs(area) / 2.0f;
    }

    private void AddEdge(Dictionary<(int, int), int> counts, int v1, int v2)
    {
        var edge = (Mathf.Min(v1, v2), Mathf.Max(v1, v2));
        if (counts.ContainsKey(edge)) counts[edge]++; else counts[edge] = 1;
    }

    public class Point2D : IVertex
    {
        public double[] Position { get; set; }
        public int Index { get; set; }
        public Point2D(double x, double y, int index) { Position = new double[] { x, y }; Index = index; }
    }

    private List<int[]> GetDelaunayTriangles(List<Vector2> points)
    {
        var delaunay = DelaunayTriangulation<Point2D, DefaultTriangulationCell<Point2D>>.Create(
            points.Select((p, i) => new Point2D(p.x, p.y, i)).ToList(), 1e-10);
        return delaunay.Cells.Select(c => new int[] {
            c.Vertices[0].Index, c.Vertices[1].Index, c.Vertices[2].Index
        }).ToList();
    }
}