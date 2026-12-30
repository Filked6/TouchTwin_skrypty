using UnityEngine;
using UnityEngine.InputSystem;

public class SimpleCameraController : MonoBehaviour
{
    [Header("Ustawienia ruchu")]
    public float normalSpeed = 10f;
    public float fastSpeed = 30f;

    [Header("Ustawienia myszy")]
    public float mouseSensitivity = 0.5f;

    [Header("Ustawienia joysticka")]
    public FloatingJoystick moveJoystick;

    [Range(0f, 1f)]
    public float joystickBoostThreshold = 0.5f;

    [Header("Granice obszaru")]
    public BoundaryManager boundaryManager;
    private float rotationX = 0f;
    private float rotationY = 0f;
    private float verticalVelocity = 0f;
    private float injectedElevation = 0f;
    private float injectedZoom = 0f;
    private Vector2 gestureDirection = Vector2.zero;
    private float gestureMagnitude = 0f;
    private CharacterController characterController;

    // pobiera character controller i ustawia początkowe wartości rotacji
    void Awake() 
    {
        characterController = GetComponent<CharacterController>();
        
        if (!this.enabled && characterController != null)
        {
            characterController.enabled = false;
        }

        if (boundaryManager == null)
            boundaryManager = Object.FindAnyObjectByType<BoundaryManager>();
    }

    // włącza character controller i ustawia początkowe wartości rotacji
    void OnEnable()
    {
        if (characterController != null) characterController.enabled = true;

        Vector3 rot = transform.localRotation.eulerAngles;
        rotationY = rot.y;
        rotationX = rot.x;
        
        if (rotationX > 180f) rotationX -= 360f;
    }

    // wyłącza character controller
    void OnDisable()
    {
        if (characterController != null) characterController.enabled = false;
    }

    // Poniżej progu zwraca normalną prędkość, powyżej zwraca interpolowaną
    private float ComputeBoostedSpeed(float magnitude01)
    {
        if (magnitude01 > joystickBoostThreshold)
        {
            float t = Mathf.InverseLerp(joystickBoostThreshold, 1f, magnitude01);
            return Mathf.Lerp(normalSpeed, fastSpeed, t);
        }
        return normalSpeed;
    }

    // Główna część skryptu, obsługuje wejścia z myszy, klawiatury i joysticka, a także ograniczenia granic, aktualizowana co klatkę
    void Update()
    {
        if (UIModalState.IsBlocked) return;

        float currentSpeed = normalSpeed;
        float moveHorizontal = 0f;
        float moveVertical = 0f;
        verticalVelocity = 0f;

        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            rotationY += mouseDelta.x * mouseSensitivity;
            rotationX -= mouseDelta.y * mouseSensitivity;
            rotationX = Mathf.Clamp(rotationX, -90f, 90f);
            transform.localRotation = Quaternion.Euler(rotationX, rotationY, 0f);
        }

        if (Keyboard.current != null)
        {
            currentSpeed = Keyboard.current.shiftKey.isPressed ? fastSpeed : normalSpeed;

            if (Keyboard.current.wKey.isPressed) moveVertical += 1f;
            if (Keyboard.current.sKey.isPressed) moveVertical -= 1f;
            if (Keyboard.current.aKey.isPressed) moveHorizontal -= 1f;
            if (Keyboard.current.dKey.isPressed) moveHorizontal += 1f;

            if (Keyboard.current.eKey.isPressed) verticalVelocity = currentSpeed;
            else if (Keyboard.current.qKey.isPressed) verticalVelocity = -currentSpeed;
        }

        if (moveJoystick != null && moveJoystick.IsPressed)
        {
            moveHorizontal = moveJoystick.Direction.x;
            moveVertical = moveJoystick.Direction.y;

            currentSpeed = ComputeBoostedSpeed(moveJoystick.Magnitude);
        }

        if (gestureMagnitude > 0.0001f)
        {
            moveHorizontal += gestureDirection.x;
            moveVertical += gestureDirection.y;
            currentSpeed = ComputeBoostedSpeed(gestureMagnitude);
        }

        Vector3 forward = transform.forward;
        Vector3 right = transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 horizontalMove = (forward * moveVertical + right * moveHorizontal).normalized * currentSpeed;
        Vector3 movement = horizontalMove + new Vector3(0f, verticalVelocity, 0f);
        
        Vector3 zoomMovement = transform.forward * injectedZoom;
        Vector3 finalMove = (movement * Time.deltaTime) + new Vector3(0f, injectedElevation, 0f) + zoomMovement;
        
        if (characterController != null && characterController.enabled)
        {
            characterController.Move(finalMove);
        }

        injectedElevation = 0f;
        injectedZoom = 0f;

        if (boundaryManager != null && boundaryManager.isReady)
        {
            Vector3 pos = transform.position;
            Vector3 center = boundaryManager.boundaryCenter;
            Vector3 extents = boundaryManager.boundarySize * 0.5f;

            Vector3 minBounds = center - extents;
            Vector3 maxBounds = center + extents;

            float clampedX = Mathf.Clamp(pos.x, minBounds.x, maxBounds.x);
            float clampedY = Mathf.Clamp(pos.y, minBounds.y, maxBounds.y);
            float clampedZ = Mathf.Clamp(pos.z, minBounds.z, maxBounds.z);

            if (!Mathf.Approximately(clampedX, pos.x) || 
                !Mathf.Approximately(clampedY, pos.y) || 
                !Mathf.Approximately(clampedZ, pos.z))
            {
                pos.x = clampedX;
                pos.y = clampedY;
                pos.z = clampedZ;

                if (characterController != null) characterController.enabled = false;
                transform.position = pos;
                if (characterController != null) characterController.enabled = true;
            }
        }
    }

    // Metody do wstrzykiwania wektorów ruchu, delta rotacji, delta wysokości i delta zoomu
    public void InjectMovementVector(Vector2 direction, float magnitude)
    {
        gestureDirection = direction;
        gestureMagnitude = magnitude;
    }

    public void InjectLookDelta(Vector2 delta)
    {
        rotationY += delta.x;
        rotationX -= delta.y;
        rotationX  = Mathf.Clamp(rotationX, -90f, 90f);
        transform.localRotation = Quaternion.Euler(rotationX, rotationY, 0f);
    }

    public void InjectElevationDelta(float deltaY)
    {
        injectedElevation += deltaY;
    }

    public void InjectZoomDelta(float deltaZ)
    {
        injectedZoom += deltaZ;
    }
}