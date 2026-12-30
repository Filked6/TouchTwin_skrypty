using UnityEngine;
using CesiumForUnity;
using System.Collections;

public class BoundaryManager : MonoBehaviour
{
    public GameObject targetModel;

    public CesiumGeoreference georeference;

    [HideInInspector] public bool isReady = false;
    [HideInInspector] public Vector3 boundaryCenter;
    [HideInInspector] public Vector3 boundarySize; 
    [HideInInspector] public float trueBottomY; 

    [Header("Ustawienia Wielkości")]
    public float paddingMeters = 30f;
    public float heightPaddingMeters = 10f;
    public bool squareFootprint = false;

    [Header("Ustawienia Pozycji (Korekta)")]
    public Vector3 manualOffset = Vector3.zero;

    private Coroutine _activeCoroutine;

    void Start()
    {
        // Sprawdzenie czy model ma poprawne przypisane  i  uruchomienie obliczania 
        if (georeference == null)
            georeference = Object.FindAnyObjectByType<CesiumGeoreference>();

        if (targetModel != null)
            _activeCoroutine = StartCoroutine(WaitAndCalculateBoundsInternal());
    }

    // Metoda umożliwiająca wywołanie z zewnątrz skryptu
    public IEnumerator WaitAndCalculateBounds()
    {
        if (_activeCoroutine != null) StopCoroutine(_activeCoroutine);
        _activeCoroutine = StartCoroutine(WaitAndCalculateBoundsInternal());
        yield return _activeCoroutine;
    }

    // Metoda pozwalająca czekać na to aż się wgrają renderery w modelu
    private IEnumerator WaitAndCalculateBoundsInternal()
    {
        isReady = false;

        float timeout = 30f;
        float elapsed = 0f;

        yield return new WaitForSeconds(1f);

        while (elapsed < timeout)
        {
            Renderer[] renderers = targetModel.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                break;
            }
            elapsed += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        yield return new WaitForSeconds(1f);

        CalculateBoundary();
    }

    // Poprawna metoda obliczająca grancie modelu
    public void CalculateBoundary()
    {
        const float FarGeometryThreshold = 50000f;
        Vector3 origin = georeference != null ? georeference.transform.position : Vector3.zero;

        Renderer[] renderers = targetModel.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
 
            Debug.LogWarning("[BoundaryManager] CalculateBoundary: 0 rendererów pod targetModel - " +
                              "granice nie zostały wyliczone (isReady pozostaje false).");
            return;
        }

        Bounds modelBounds = new Bounds();
        int nearCount = 0;
        int farCount = 0;

        foreach (var r in renderers)
        {
            if ((r.bounds.center - origin).magnitude > FarGeometryThreshold) { farCount++; continue; }
            if (nearCount == 0) modelBounds = r.bounds;
            else modelBounds.Encapsulate(r.bounds);
            nearCount++;
        }

        if (nearCount == 0)
        {
            isReady = false;
            return;
        }

        if (farCount > 0)
        {
            Debug.LogWarning($"[BoundaryManager] Zignorowano {farCount} rendererów leżących >{FarGeometryThreshold / 1000f:F0} km od origin " +
                             $"(osierocona geometria). Granice policzono z {nearCount} rendererów przy originie.");
        }

        trueBottomY = modelBounds.min.y; 

        boundaryCenter = modelBounds.center + manualOffset;

        float sizeX, sizeZ;
        if (squareFootprint)
        {
            float maxHorizontalSize = Mathf.Max(modelBounds.size.x, modelBounds.size.z);
            sizeX = maxHorizontalSize + paddingMeters * 2f;
            sizeZ = sizeX;
        }
        else
        {
            sizeX = modelBounds.size.x + paddingMeters * 2f;
            sizeZ = modelBounds.size.z + paddingMeters * 2f;
        }

        boundarySize = new Vector3(
            sizeX,
            modelBounds.size.y + heightPaddingMeters * 2f,
            sizeZ
        );

        isReady = true;
        Debug.Log($"[BoundaryManager] Wyliczono nowe granice. Środek: {boundaryCenter}, Prawdziwy dół: {trueBottomY}");
    }

    // Wgląd tylko w unity, aby można było zobaczyć granice
    private void OnDrawGizmos()
    {
        if (!isReady) return;
        
        Gizmos.color = Color.red; 
        Gizmos.DrawWireCube(boundaryCenter, boundarySize);
    }
}