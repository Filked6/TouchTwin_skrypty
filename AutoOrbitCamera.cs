using UnityEngine;
using CesiumForUnity;
using System.Collections;

public class AutoOrbitCamera : MonoBehaviour
{
    [Header("Ustawienia Celu")]
    public GameObject targetModel;
    private Vector3 targetCenter;

    public CesiumGeoreference georeference;

    [Header("Parametry Kamery")]
    public float distance = 50f;
    public float pitch = 35f;
    public float heightOffset = 0f;
    public float rotationSpeed = 15f;

    private float currentYaw = 0f;

    void Start()
    {
        if (georeference == null)
            georeference = Object.FindAnyObjectByType<CesiumGeoreference>();

        if (targetModel != null)
            StartCoroutine(FocusOnModelCoroutine(targetModel));
    }

    public void FocusOnModel(GameObject newTarget)
    {
        StartCoroutine(FocusOnModelCoroutine(newTarget));
    }

    public IEnumerator FocusOnModelCoroutine(GameObject newTarget)
    {
        if (newTarget == null) yield break;

        targetModel = newTarget;

        Cesium3DTileset cesiumTileset = targetModel.GetComponentInChildren<Cesium3DTileset>();

        if (cesiumTileset != null)
        {
            yield return StartCoroutine(DelayedCenterUpdate());
        }
        else
        {
            CalculateTrueCenter();
        }
    }

    private IEnumerator DelayedCenterUpdate()
    {
        float timeout = 30f;
        float elapsed = 0f;

        yield return new WaitForSeconds(1f);

        while (elapsed < timeout)
        {
            MeshFilter[] meshes = targetModel.GetComponentsInChildren<MeshFilter>();
            if (meshes.Length > 0)
            {
                Debug.Log($"[Camera] Znaleziono {meshes.Length} mesh'y po {elapsed}s.");
                break;
            }
            elapsed += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        yield return new WaitForSeconds(2f);

        Renderer[] renderers = targetModel.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            targetCenter = combined.center;
            Debug.Log($"[Camera] Centrum: {targetCenter}, rozmiar bounds: {combined.size}");
        }
        else
        {
            targetCenter = targetModel.transform.position;
        }

        currentYaw = 0f;
    }

    public void SetTargetCenterImmediate(Vector3 center)
    {
        targetCenter = center;
        currentYaw = 0f;
    }

    private void CalculateTrueCenter()
    {
        Renderer[] renderers = targetModel.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            targetCenter = targetModel.transform.position;
            return;
        }

        Bounds combinedBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            combinedBounds.Encapsulate(renderers[i].bounds);

        targetCenter = combinedBounds.center;
    }

    void LateUpdate()
    {
        if (targetModel == null) return;

        currentYaw += rotationSpeed * Time.deltaTime;
        if (currentYaw >= 360f) currentYaw -= 360f;
        else if (currentYaw <= -360f) currentYaw += 360f;

        UpdateCameraPosition();
    }

    private void UpdateCameraPosition()
    {
        if (distance <= 0.1f) distance = 0.1f;

        Vector3 focusPoint = targetCenter + new Vector3(0, heightOffset, 0);
        Quaternion rotation = Quaternion.Euler(pitch, currentYaw, 0f);
        Vector3 position = focusPoint + rotation * new Vector3(0f, 0f, -distance);

        if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z))
        {
            Debug.LogError("[Camera] Wyliczona pozycja = NaN!");
            return;
        }

        transform.position = position;

        if (Vector3.Distance(transform.position, focusPoint) > 0.001f)
        {
            Vector3 worldUp = georeference != null ? georeference.transform.up : Vector3.up;
            transform.LookAt(focusPoint, worldUp);
        }
    }
}