using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;

public class SimpleSunController : MonoBehaviour
{
    [Header("Ustawienia Słońca")]
    public Light sunLight; 
    public float maxSunIntensity = 1.3f;

    [Header("Ustawienia Księżyca")]
    public Light moonLight;
    public float maxMoonIntensity = 0.6f;

    [Header("Sfera niebieska")]
    public bool followCamera = true;

    [Header("Post Processing")]
    public Volume globalVolume;
    public float nightExposure = -4f;
    private ColorAdjustments colorAdjustments;

    [Header("Sterowanie czasem")]
    public Slider timeSlider;
    public TextMeshProUGUI timeLabel;

    [Header("Automatyczny Odczyt Danych")]
    [SerializeField] private string currentSeasonName;
    [SerializeField] private float currentSeasonOffset;
    [SerializeField] private string calculatedSunrise;
    [SerializeField] private string calculatedSunset;

    private float sunriseTime;
    private float sunsetTime;

    private Camera _celestialCamera;

    // Konfiguruje początkowe ustawienia i inicjalizuje dane sezonowe
    void Start()
    {
        if (globalVolume != null && globalVolume.profile != null)
        {
            globalVolume.profile.TryGet(out colorAdjustments);
        }

        CalculateSeasonalData();

        if (timeSlider != null)
        {
            timeSlider.minValue = 0f;
            timeSlider.maxValue = 24f;
            timeSlider.value = 12f; 
            timeSlider.onValueChanged.AddListener(UpdateSunAndAmbient);

            UpdateSunAndAmbient(timeSlider.value);
        }
        else
        {
            Debug.LogError("[SunController] timeSlider nie jest przypisany", this);
        }

        if (sunLight == null) Debug.LogError("[SunController] Pole Sun Light jest puste", this);
        if (moonLight == null) Debug.LogError("[SunController] Pole Moon Light jest puste", this);
    }

    // Ustala porę roku, czas wschodu i zachodu słońca na podstawie dnia w roku
    private void CalculateSeasonalData()
    {
        DateTime today = DateTime.Now;
        int dayOfYear = today.DayOfYear;

        currentSeasonOffset = -Mathf.Cos((dayOfYear + 10) / 365.25f * 2f * Mathf.PI);

        if (currentSeasonOffset > 0.5f) currentSeasonName = "Lato";
        else if (currentSeasonOffset < -0.5f) currentSeasonName = "Zima";
        else if (dayOfYear > 80 && dayOfYear < 172) currentSeasonName = "Wiosna";
        else currentSeasonName = "Jesień";

        sunriseTime = 6.0f - (currentSeasonOffset * 1.8f);
        sunsetTime = 18.0f + (currentSeasonOffset * 2.8f);

        calculatedSunrise = FormatTime(sunriseTime);
        calculatedSunset = FormatTime(sunsetTime);
    }

    // Serce logiki sterowania słońcem i księżycem, aktualizuje ich pozycję na niebie na podstawie czasu dnia
    public void UpdateSunAndAmbient(float timeOfDay)
    {
        if (timeLabel != null) timeLabel.text = FormatTime(timeOfDay);

        float dayDuration = sunsetTime - sunriseTime;
        float nightDuration = 24f - dayDuration;

        float sunMultiplier = 0f;
        float moonMultiplier = 0f;

        float sunAngleX = 0f;
        float moonAngleX = 0f;

        if (timeOfDay >= sunriseTime && timeOfDay <= sunsetTime)
        {
            float dayProgress = (timeOfDay - sunriseTime) / dayDuration;

            sunAngleX = dayProgress * 180f;             
            moonAngleX = 180f + (dayProgress * 180f);      

            sunMultiplier = Mathf.Clamp01(Mathf.Sin(dayProgress * Mathf.PI));
        }
        else
        {
            float nightTime = timeOfDay;
            if (nightTime < sunriseTime) nightTime += 24f;

            float nightProgress = (nightTime - sunsetTime) / nightDuration;

            moonAngleX = nightProgress * 180f;        
            sunAngleX = 180f + (nightProgress * 180f);      

            moonMultiplier = Mathf.Clamp01(Mathf.Sin(nightProgress * Mathf.PI));
        }

        if (sunLight != null)
        {
            sunLight.transform.localRotation = Quaternion.Euler(sunAngleX, -30f, 0f);
            sunLight.intensity = maxSunIntensity * sunMultiplier;
        }

        if (moonLight != null)
        {
            moonLight.transform.localRotation = Quaternion.Euler(moonAngleX, -30f, 0f);
            moonLight.intensity = maxMoonIntensity * moonMultiplier;
        }

        if (colorAdjustments != null)
        {
            float currentExposure = Mathf.Lerp(nightExposure, 0f, sunMultiplier);
            colorAdjustments.postExposure.value = currentExposure;
        }
    }

    // Przesuwa światło słońca i księżyca wraz z kamerą przy zmianie modelu
    void LateUpdate()
    {
        if (!followCamera) return;

        Camera cam = GetCelestialCamera();
        if (cam == null) return;

        Vector3 camPos = cam.transform.position;
        if (sunLight != null) sunLight.transform.position = camPos;
        if (moonLight != null) moonLight.transform.position = camPos;
    }

    // Pobiera kamerę ze sceny, jeśli nie ma przypisanej
    private Camera GetCelestialCamera()
    {
        if (_celestialCamera != null && _celestialCamera.isActiveAndEnabled)
            return _celestialCamera;

        _celestialCamera = Camera.main;
        if (_celestialCamera == null)
        {
            _celestialCamera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        }
        return _celestialCamera;
    }

    // Zmienia format zmiennoprzecinkowy na format godzinowy
    private string FormatTime(float rawTime)
    {
        int hours = Mathf.FloorToInt(rawTime);
        int minutes = Mathf.FloorToInt((rawTime - hours) * 60);
        return string.Format("{0:00}:{1:00}", hours, minutes);
    }
}