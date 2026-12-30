using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CesiumForUnity;


public class CameraFocus : MonoBehaviour
{
    [Header("Referencje")]
    public Camera cam;

    public SimpleCameraController freeFly;

    public BoundaryManager boundaryManager;

    public Transform buildingsRoot;

    [Header("Kadrowanie")]
    public float framePadding = 1.25f;

    public float minDistance = 15f;

    [Header("Animacja")]
    public float duration = 0.8f;

    [Header("Fallback")]
    public float fallbackRadius = 40f;

    [Header("Dopasowanie do orbity z Menu")]
    public AutoOrbitCamera orbitReference;

    public CesiumGeoreference georeference;

    private Coroutine _running;

    // Próba automatycznego znalezienia referencji na obiekt, jeśli nie został przypisany w inspektorze.
    void Awake()
    {
        if (cam == null) cam = Camera.main;
        if (freeFly == null) freeFly = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);
        if (boundaryManager == null) boundaryManager = Object.FindAnyObjectByType<BoundaryManager>(FindObjectsInactive.Include);

        if (orbitReference == null && cam != null)
            orbitReference = cam.GetComponent<AutoOrbitCamera>();
        if (orbitReference == null)
            orbitReference = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);

        if (georeference == null)
            georeference = Object.FindAnyObjectByType<CesiumGeoreference>();
    }

    // Znajduje nabliższy budynek i ustawia kamerę celując na niego.
    public void FocusNearest()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        GameObject nearest = FindNearestBuilding(cam.transform.position);
        if (nearest == null)
        {
            Debug.LogWarning("[CameraFocus] Brak budynków do wycentrowania.");
            return;
        }
        FocusOn(nearest);
    }

    // Mierzenie geometrii obiektu i uruchomienie animacji (Plus uniemożliwienie dwukrotnego kliknięcia)
    public void FocusOn(GameObject target)
    {
        if (target == null || cam == null) return;

        if (!TryGetBounds(target.transform, out Bounds b))
        {
            Debug.LogWarning($"[CameraFocus] Obiekt '{target.name}' nie ma jeszcze wczytanej geometrii.");
            return;
        }

        if (_running != null) StopCoroutine(_running);
        _running = StartCoroutine(FocusRoutine(b));
    }

    //Główny kawałek skryptu, 
    private IEnumerator FocusRoutine(Bounds targetBounds)
    {
        Vector3 center = targetBounds.center;

        float distance;
        float pitch;
        float heightOffset;

        if (orbitReference != null)
        {
            distance = Mathf.Max(orbitReference.distance, minDistance);
            pitch = orbitReference.pitch;
            heightOffset = orbitReference.heightOffset;
        }
        else
        {
            float radius = targetBounds.extents.magnitude;
            float fovRad = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            distance = Mathf.Max((radius / Mathf.Max(0.01f, Mathf.Sin(fovRad))) * framePadding, minDistance);
            pitch = 35f;
            heightOffset = 0f;
        }

        Vector3 focusPoint = center + new Vector3(0f, heightOffset, 0f);

        Vector3 flatDir = cam.transform.position - focusPoint;
        flatDir.y = 0f;
        float yaw = (flatDir.sqrMagnitude > 0.001f)
            ? Mathf.Atan2(flatDir.x, flatDir.z) * Mathf.Rad2Deg
            : cam.transform.eulerAngles.y;

        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 targetPos = focusPoint + orbitRotation * new Vector3(0f, 0f, -distance);
        targetPos = ClampToBoundary(targetPos);

        Quaternion startRot = cam.transform.rotation;
        Vector3 worldUp = georeference != null ? georeference.transform.up : Vector3.up;
        Quaternion endRot = Quaternion.LookRotation(focusPoint - targetPos, worldUp);
        Vector3 startPos = cam.transform.position;

        bool freeFlyWasEnabled = freeFly != null && freeFly.enabled;
        if (freeFlyWasEnabled) freeFly.enabled = false;

        float t = 0f;
        float dur = Mathf.Max(0.01f, duration);
        while (t < 1f)
        {
            t += Time.deltaTime / dur;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)); 
            cam.transform.position = Vector3.Lerp(startPos, targetPos, e);
            cam.transform.rotation = Quaternion.Slerp(startRot, endRot, e);
            yield return null;
        }

        cam.transform.position = targetPos;
        cam.transform.rotation = endRot;

        if (freeFlyWasEnabled) freeFly.enabled = true;

        _running = null;
    }

    // Poszukiwanie najbliższego budynku/ tilesetu
    private GameObject FindNearestBuilding(Vector3 fromPos)
    {
        List<GameObject> candidates = GetBuildingObjects();

        GameObject best = null;
        float bestDist = float.MaxValue;

        foreach (var go in candidates)
        {
            if (go == null) continue;
            if (!TryGetBounds(go.transform, out Bounds b)) continue;

            float d = (b.center - fromPos).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = go;
            }
        }
        return best;
    }

    // Zwracanie listy znalezionych kandydatów
    private List<GameObject> GetBuildingObjects()
    {
        var list = new List<GameObject>();

        Transform root = buildingsRoot;
        if (root == null)
        {
            GameObject found = GameObject.Find("BuildingsRoot");
            if (found != null) root = found.transform;
        }

        if (root != null)
        {
            foreach (Transform child in root)
            {
                list.Add(child.gameObject);
            }
            if (list.Count > 0) return list;
        }

        var tilesets = Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var t in tilesets)
        {
            if (t == null) continue;
            if (t.gameObject.name == "Google Photorealistic 3D Tiles") continue;
            list.Add(t.gameObject);
        }
        return list;
    }

    private readonly Dictionary<Transform, Bounds> _lastKnownBounds = new Dictionary<Transform, Bounds>();

    private bool TryGetBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            _lastKnownBounds[root] = bounds; 
            return true;
        }

        if (_lastKnownBounds.TryGetValue(root, out Bounds cached))
        {
            bounds = cached;
            return true;
        }

        bounds = new Bounds(root.position, Vector3.one * fallbackRadius * 2f);
        return true;
    }

    // Przycina granicę do obszaru tak aby kamera nie wyszła poza obszar
    private Vector3 ClampToBoundary(Vector3 pos)
    {
        if (boundaryManager == null || !boundaryManager.isReady) return pos;

        Vector3 c = boundaryManager.boundaryCenter;
        Vector3 ext = boundaryManager.boundarySize * 0.5f;
        Vector3 min = c - ext;
        Vector3 max = c + ext;

        pos.x = Mathf.Clamp(pos.x, min.x, max.x);
        pos.y = Mathf.Clamp(pos.y, min.y, max.y);
        pos.z = Mathf.Clamp(pos.z, min.z, max.z);
        return pos;
    }
}