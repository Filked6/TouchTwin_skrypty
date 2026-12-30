using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using System.Collections.Generic;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class FullscreenGestureController : MonoBehaviour
{
    [Header("Referencje")]
    public SimpleCameraController cameraController;

    [Header("Czułość - 1 Palec (Rozglądanie)")]
    public float singleFingerRotationSensitivity = 0.2f;

    [Header("Czułość - 2 Palce (Zoom i Wysokość)")]
    public float twoFingerZoomSensitivity = 0.05f;
    public float twoFingerHeightSensitivity = 0.05f;

    [Header("Ustawienia - 3-5 Palców (Przesuwanie 2D)")]
    public float maxClusterDistance = 250f; 
    public float rotationSensitivity = 1.0f;
    public float smoothingFactor = 0.3f;

    public float maxDragRadius = 200f;
    [Range(0f, 0.9f)]
    public float dragDeadZone = 0.1f;

    private bool _isOneFingerActive = false;
    private Vector2 _prevT0_single;
    private bool _isTwoFingerActive = false;
    private Vector2 _prevT0_double, _prevT1_double;
    private bool _isClusterActive = false;
    private Dictionary<int, Vector2> _previousClusterPositions = new Dictionary<int, Vector2>();
    private Vector2 _clusterStartCentroid; 
    private Vector2 _smoothedOffsetFromStart = Vector2.zero;
    private float _smoothedRotationDelta = 0f;

    void OnEnable() => EnhancedTouchSupport.Enable();

    void Update()
    {
        if (UIModalState.IsBlocked)
        {
            ResetOneFinger();
            ResetTwoFinger();
            ResetCluster();
            return;
        }

        var activeTouches = Touch.activeTouches;
        int touchCount = activeTouches.Count;

        if (touchCount == 1)
        {
            ResetTwoFinger();
            ResetCluster();

            Touch t = activeTouches[0];
            if (!_isOneFingerActive)
            {
                _isOneFingerActive = true;
                _prevT0_single = t.screenPosition;
            }
            else
            {
                Vector2 delta = t.screenPosition - _prevT0_single;
                if (cameraController != null)
                {
                    cameraController.InjectLookDelta(new Vector2(delta.x * singleFingerRotationSensitivity, delta.y * singleFingerRotationSensitivity));
                }
                _prevT0_single = t.screenPosition;
            }
            return;
        }

        if (touchCount == 2)
        {
            ResetOneFinger();
            ResetCluster();

            Touch t0 = activeTouches[0];
            Touch t1 = activeTouches[1];

            if (!_isTwoFingerActive)
            {
                _isTwoFingerActive = true;
                _prevT0_double = t0.screenPosition;
                _prevT1_double = t1.screenPosition;
            }
            else
            {
                Vector2 prevCenter = (_prevT0_double + _prevT1_double) / 2f;
                Vector2 currCenter = (t0.screenPosition + t1.screenPosition) / 2f;
                
                float prevDist = Vector2.Distance(_prevT0_double, _prevT1_double);
                float currDist = Vector2.Distance(t0.screenPosition, t1.screenPosition);

                if (cameraController != null)
                {
                    float heightDelta = currCenter.y - prevCenter.y;
                    cameraController.InjectElevationDelta(heightDelta * twoFingerHeightSensitivity);

                    float zoomDelta = currDist - prevDist;
                    cameraController.InjectZoomDelta(zoomDelta * twoFingerZoomSensitivity);
                }

                _prevT0_double = t0.screenPosition;
                _prevT1_double = t1.screenPosition;
            }
            return;
        }

        if (touchCount >= 3 && touchCount <= 5 && AreTouchesClustered(activeTouches, maxClusterDistance))
        {
            ResetOneFinger();
            ResetTwoFinger();

            Vector2 currentCentroid = ComputeCentroid(activeTouches);

            if (!_isClusterActive)
            {
                _isClusterActive = true;
                _smoothedOffsetFromStart = Vector2.zero;
                _smoothedRotationDelta = 0f;
                _clusterStartCentroid = currentCentroid;
                StoreClusterPositions(activeTouches);
            }
            else
            {
                if (TryComputeRigidTransform(activeTouches, out _, out float rotationDeg))
                {
                    _smoothedRotationDelta = Mathf.Lerp(rotationDeg, _smoothedRotationDelta, smoothingFactor);
                    if (cameraController != null) cameraController.InjectLookDelta(new Vector2(-_smoothedRotationDelta * rotationSensitivity, 0f));
                }

                Vector2 rawOffset = currentCentroid - _clusterStartCentroid;
                _smoothedOffsetFromStart = Vector2.Lerp(rawOffset, _smoothedOffsetFromStart, smoothingFactor);

                Vector2 clamped = Vector2.ClampMagnitude(_smoothedOffsetFromStart, maxDragRadius);
                float rawMagnitude = clamped.magnitude / maxDragRadius;

                Vector2 direction;
                float magnitude;
                if (rawMagnitude < dragDeadZone)
                {
                    direction = Vector2.zero;
                    magnitude = 0f;
                }
                else
                {
                    direction = clamped.normalized;
                    magnitude = Mathf.Clamp01((rawMagnitude - dragDeadZone) / (1f - dragDeadZone));
                }

                if (cameraController != null) cameraController.InjectMovementVector(direction, magnitude);

                StoreClusterPositions(activeTouches);
            }
            return;
        }

        ResetOneFinger();
        ResetTwoFinger();
        ResetCluster();
    }


    private void ResetOneFinger() => _isOneFingerActive = false;
    private void ResetTwoFinger() => _isTwoFingerActive = false;
    private void ResetCluster()
    {
        if (_isClusterActive)
        {
            _isClusterActive = false;
            _previousClusterPositions.Clear();
            if (cameraController != null) cameraController.InjectMovementVector(Vector2.zero, 0f);
        }
    }

    private Vector2 ComputeCentroid(IReadOnlyList<Touch> touches)
    {
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < touches.Count; i++) sum += touches[i].screenPosition;
        return sum / touches.Count;
    }

    private void StoreClusterPositions(IReadOnlyList<Touch> touches)
    {
        _previousClusterPositions.Clear();
        foreach (var touch in touches) _previousClusterPositions[touch.touchId] = touch.screenPosition;
    }

    private bool TryComputeRigidTransform(IReadOnlyList<Touch> currentTouches, out Vector2 translation, out float rotationDegrees)
    {
        translation = Vector2.zero; rotationDegrees = 0f;
        List<Vector2> prevPoints = new List<Vector2>(), currPoints = new List<Vector2>();

        foreach (var touch in currentTouches)
        {
            if (_previousClusterPositions.TryGetValue(touch.touchId, out Vector2 prevPos))
            {
                prevPoints.Add(prevPos); currPoints.Add(touch.screenPosition);
            }
        }
        if (prevPoints.Count < 2) return false;

        Vector2 prevCentroid = Average(prevPoints), currCentroid = Average(currPoints);
        float sinSum = 0f, cosSum = 0f;
        for (int i = 0; i < prevPoints.Count; i++)
        {
            Vector2 a = prevPoints[i] - prevCentroid, b = currPoints[i] - currCentroid;
            sinSum += a.x * b.y - a.y * b.x; 
            cosSum += a.x * b.x + a.y * b.y; 
        }
        rotationDegrees = Mathf.Atan2(sinSum, cosSum) * Mathf.Rad2Deg;
        translation = currCentroid - prevCentroid;
        return true;
    }

    private Vector2 Average(List<Vector2> points)
    {
        Vector2 sum = Vector2.zero;
        foreach (var p in points) sum += p;
        return sum / points.Count;
    }

    private bool AreTouchesClustered(IReadOnlyList<Touch> touches, float maxDistance)
    {
        for (int i = 0; i < touches.Count; i++)
            for (int j = i + 1; j < touches.Count; j++)
                if (Vector2.Distance(touches[i].screenPosition, touches[j].screenPosition) > maxDistance)
                    return false;
        return true;
    }
}