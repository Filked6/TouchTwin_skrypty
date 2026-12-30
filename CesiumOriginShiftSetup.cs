using UnityEngine;
using CesiumForUnity;

[RequireComponent(typeof(Camera))]
public class CesiumOriginShiftSetup : MonoBehaviour
{
    public static CesiumOriginShiftSetup Instance { get; private set; }
    public double maximumDistanceFromOrigin = 2000.0;
    private CesiumOriginShift _originShift;
    private CesiumGlobeAnchor _anchor;

    void Awake()
    {
        Instance = this;

        CesiumGeoreference georeference = Object.FindAnyObjectByType<CesiumGeoreference>();
        if (georeference == null)
        {
            Debug.LogWarning("[CesiumOriginShiftSetup] Nie znaleziono CesiumGeoreference w scenie - pominięto konfigurację CesiumOriginShift.");
            return;
        }

        if (transform.parent != georeference.transform)
        {
            transform.SetParent(georeference.transform, worldPositionStays: true);
            Debug.Log("[CesiumOriginShiftSetup] Kamera przeniesiona pod CesiumGeoreference (wymóg CesiumOriginShift).");
        }

        _anchor = GetComponent<CesiumGlobeAnchor>();
        if (_anchor == null)
        {
            _anchor = gameObject.AddComponent<CesiumGlobeAnchor>();
            Debug.Log("[CesiumOriginShiftSetup] Dodano CesiumGlobeAnchor na kamerze (wymóg CesiumOriginShift).");
        }

        _anchor.detectTransformChanges = false;

        _originShift = GetComponent<CesiumOriginShift>();
        if (_originShift == null)
        {
            _originShift = gameObject.AddComponent<CesiumOriginShift>();
            Debug.Log("[CesiumOriginShiftSetup] Dodano CesiumOriginShift na kamerze.");
        }
        _originShift.distance = maximumDistanceFromOrigin;

        _originShift.enabled = false;
    }

    public void SetActive(bool active)
    {
        if (_originShift == null) return;
        if (_originShift.enabled == active) return; 
        _originShift.enabled = active;
        Debug.Log($"[CesiumOriginShiftSetup] CesiumOriginShift {(active ? "włączony" : "wyłączony")}.");
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}