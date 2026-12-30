using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UserSettingsPanel : MonoBehaviour
{
    [Header("Referencje (jeśli puste, znajdowane automatycznie)")]
    public SimpleCameraController cameraController;
    public FullscreenGestureController gestureController;
    public RightZoneController rightZoneController;

    [Header("Suwaki")]
    public Slider cameraSpeedSlider;
    public Slider joystickBoostThresholdSlider;
    public Slider lookSensitivitySlider;
    public Slider heightSensitivitySlider;

    [Header("Język")]
    public TMP_Dropdown languageDropdown;

    [Header("Przywracanie ustawień domyślnych")]
    public Button resetToDefaultsButton;
    private float _defCameraSpeed, _defJoystickSensitivity, _defLookSensitivity, _defHeightSensitivity;
    private bool _defaultsCaptured = false;

    private const string PrefsCameraSpeed         = "User_CameraSpeed";    private const string PrefsJoystickSensitivity = "User_JoystickBoostSensitivity";
    private const string PrefsLookSensitivity     = "User_LookSensitivity";
    private const string PrefsHeightSensitivity   = "User_HeightSensitivity";

    // Inicjalizuje dropdown języka i suwaki, a także ustawia przycisk resetowania ustawień domyślnych.
    void Start()
    {
        ResolveReferences();
        CaptureDefaults();
        InitSliders();
        InitLanguageDropdown();

        if (resetToDefaultsButton != null)
            resetToDefaultsButton.onClick.AddListener(ResetToDefaults);
    }

    // Zapisuje aktualne wartości ustawień jako domyslne
    private void CaptureDefaults()
    {
        _defCameraSpeed = cameraController != null ? cameraController.normalSpeed : 10f;
        _defJoystickSensitivity = cameraController != null ? 1f - cameraController.joystickBoostThreshold : 0.5f;
        _defLookSensitivity = gestureController != null ? gestureController.singleFingerRotationSensitivity : 0.2f;
        _defHeightSensitivity = gestureController != null ? gestureController.twoFingerHeightSensitivity : 0.05f;
        _defaultsCaptured = true;
    }

    // Przywraca ustawienia domyślne i usuwa zapisane wartości w PlayerPrefs.
    public void ResetToDefaults()
    {
        if (!_defaultsCaptured)
        {
            Debug.LogWarning("[UserSettingsPanel] Brak zapamiętanych wartości domyślnych.");
            return;
        }

        ApplyCameraSpeed(_defCameraSpeed);
        ApplyJoystickSensitivity(_defJoystickSensitivity);
        ApplyLookSensitivity(_defLookSensitivity);
        ApplyHeightSensitivity(_defHeightSensitivity);

        SetSliderAndNotify(cameraSpeedSlider, _defCameraSpeed);
        SetSliderAndNotify(joystickBoostThresholdSlider, _defJoystickSensitivity);
        SetSliderAndNotify(lookSensitivitySlider, _defLookSensitivity);
        SetSliderAndNotify(heightSensitivitySlider, _defHeightSensitivity);

        PlayerPrefs.DeleteKey(PrefsCameraSpeed);
        PlayerPrefs.DeleteKey(PrefsJoystickSensitivity);
        PlayerPrefs.DeleteKey(PrefsLookSensitivity);
        PlayerPrefs.DeleteKey(PrefsHeightSensitivity);
        PlayerPrefs.Save();

        Debug.Log("[UserSettingsPanel] Przywrócono ustawienia domyślne i wyczyszczono zapisane wartości.");
    }

    // jednorazowo znajduje referencje do kontrolerów, jeśli nie zostały przypisane w inspektorze.
    private void ResolveReferences()
    {
        if (cameraController == null)
            cameraController = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);
        if (gestureController == null)
            gestureController = Object.FindAnyObjectByType<FullscreenGestureController>(FindObjectsInactive.Include);
        if (rightZoneController == null)
            rightZoneController = Object.FindAnyObjectByType<RightZoneController>(FindObjectsInactive.Include);
    }

    // wczytuje warstośći z playerPrefs
    private void InitSliders()
    {
        float camSpeed = PlayerPrefs.GetFloat(PrefsCameraSpeed, cameraController != null ? cameraController.normalSpeed : 10f);

        float joySensitivity = PlayerPrefs.GetFloat(PrefsJoystickSensitivity, cameraController != null ? 1f - cameraController.joystickBoostThreshold : 0.5f);

        float lookSens = PlayerPrefs.GetFloat(PrefsLookSensitivity, gestureController != null ? gestureController.singleFingerRotationSensitivity : 0.2f);
        float heightSens = PlayerPrefs.GetFloat(PrefsHeightSensitivity, gestureController != null ? gestureController.twoFingerHeightSensitivity : 0.05f);

        ApplyCameraSpeed(camSpeed);
        ApplyJoystickSensitivity(joySensitivity);
        ApplyLookSensitivity(lookSens);
        ApplyHeightSensitivity(heightSens);

        if (cameraSpeedSlider != null) { cameraSpeedSlider.SetValueWithoutNotify(camSpeed); cameraSpeedSlider.onValueChanged.AddListener(ApplyCameraSpeed); }
        if (joystickBoostThresholdSlider != null) { joystickBoostThresholdSlider.SetValueWithoutNotify(joySensitivity); joystickBoostThresholdSlider.onValueChanged.AddListener(ApplyJoystickSensitivity); }
        if (lookSensitivitySlider != null) { lookSensitivitySlider.SetValueWithoutNotify(lookSens); lookSensitivitySlider.onValueChanged.AddListener(ApplyLookSensitivity); }
        if (heightSensitivitySlider != null) { heightSensitivitySlider.SetValueWithoutNotify(heightSens); heightSensitivitySlider.onValueChanged.AddListener(ApplyHeightSensitivity); }
    }

    private void ApplyCameraSpeed(float v)
    {
        if (cameraController == null) cameraController = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);
        if (cameraController != null) cameraController.normalSpeed = v;
        PlayerPrefs.SetFloat(PrefsCameraSpeed, v);
        PlayerPrefs.Save();
    }

    private void ApplyJoystickSensitivity(float v)
    {
        if (cameraController == null) cameraController = Object.FindAnyObjectByType<SimpleCameraController>(FindObjectsInactive.Include);
        if (cameraController != null) cameraController.joystickBoostThreshold = 1f - v;
        PlayerPrefs.SetFloat(PrefsJoystickSensitivity, v);
        PlayerPrefs.Save();
    }

    private void ApplyLookSensitivity(float v)
    {
        if (gestureController == null) gestureController = Object.FindAnyObjectByType<FullscreenGestureController>(FindObjectsInactive.Include);
        if (gestureController != null) gestureController.singleFingerRotationSensitivity = v;

        if (rightZoneController == null) rightZoneController = Object.FindAnyObjectByType<RightZoneController>(FindObjectsInactive.Include);
        if (rightZoneController != null) rightZoneController.freeLookSensitivity = v;

        PlayerPrefs.SetFloat(PrefsLookSensitivity, v);
        PlayerPrefs.Save();
    }

    private void ApplyHeightSensitivity(float v)
    {
        if (gestureController == null) gestureController = Object.FindAnyObjectByType<FullscreenGestureController>(FindObjectsInactive.Include);
        if (gestureController != null) gestureController.twoFingerHeightSensitivity = v;
        PlayerPrefs.SetFloat(PrefsHeightSensitivity, v);
        PlayerPrefs.Save();
    }

    private static void SetSliderAndNotify(Slider s, float v)
    {
        if (s == null) return;
        s.SetValueWithoutNotify(v);
        s.onValueChanged.Invoke(s.value);
    }

    // akrualizuje dropdown języka
    private void InitLanguageDropdown()
    {
        if (languageDropdown == null || LocalizationManager.Instance == null) return;

        languageDropdown.SetValueWithoutNotify(LocalizationManager.Instance.CurrentLanguage == AppLanguage.Polish ? 0 : 1);
        languageDropdown.onValueChanged.AddListener(LocalizationManager.Instance.SetLanguageByIndex);
    }
}