using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Unity.Mathematics;
using CesiumForUnity;

[System.Serializable]
public class AppTilesetEntry
{
    public string displayName;
    public List<string> tilesetPaths = new List<string>();
    public string masterPath;
}

[System.Serializable]
public class AppTilesetHistory
{
    public List<AppTilesetEntry> entries = new List<AppTilesetEntry>();
}

public class ChangeFile : MonoBehaviour
{
    [Header("UI - Menu")]
    public TMP_Dropdown modelDropdown;
    public Button applyButton;
    public Toggle googleMapToggle;

    public Toggle changeModelToggle;

    public Button browseButton;

    [Header("Synchronizacja trybu tekstur")]
    public Toggle textureToggle;

    public ToggleModelTexture textureToggleHandler;
    public FileBrowser fileBrowser;

    [Header("Panel Administratora - kamera orbitująca (AutoOrbitCamera)")]
    public AutoOrbitCamera adminOrbitCamera;

    public Slider rotationSpeedSlider;
    public Slider cameraDistanceSlider;
    public Slider cameraHeightSlider;
    public Slider cameraPitchSlider;

    [Header("Panel Administratora - granice świata i jakość renderowania")]
    public BoundaryManager adminBoundaryManager;

    public Slider boundaryPaddingSlider;
    public Slider boundaryHeightPaddingSlider;

    public Slider qualitySlider;

    public Slider modelHeightOffsetSlider;

    [Header("Przywracanie ustawień domyślnych")]
    public Button resetToDefaultsButton;

    public GameObject modelHeightOffsetRow;

    [Header("UI - Feedback")]
    public GameObject loadingOverlay;

    [Header("Wiele modeli (budynki)")]
    public Transform buildingsRoot;

    public Cesium3DTileset buildingTilesetTemplate;

    public CesiumGeoreference georeference;

    [Header("Ograniczenia rozmieszczenia")]
    public float maxModelSpreadMeters = 5000f;

    public bool recenterGeoreferenceOrigin = true;

    public float extraWaitWhenNoGeometry = 120f;
    public bool retryRecenterWhenGeometryAppears = true;

    [Header("Widoczność modelu z dużej odległości")]
    public bool keepBuildingsVisibleFromAnyDistance = true;
    public float maxScreenSpaceErrorCap = 16f;

    [Header("Streaming na czas liczenia obrysu")]
    public float polygonCameraDistance = 500f;
    public float polygonForcedScreenSpaceError = 16f;

    [Header("Korekta wysokości modelu")]
    public float modelHeightOffsetMeters = 0f;

    public bool loadMasterAsSingleTileset = true;

    public const float FarGeometryThreshold = 50000f;

    private bool _originAnchoredToTileset = false;

    private List<AppTilesetEntry> availableModels = new List<AppTilesetEntry>();
    private string historyPrefsKey = "ModelHistoryData_v3";

    private readonly List<GameObject> _spawnedClones = new List<GameObject>();

    private int _lastLoadedModelIndex = -1;
    private bool _lastLoadedUseGoogleMap = true;

    void Start()
    {
        if (modelDropdown != null)
            modelDropdown.onValueChanged.AddListener(OnDropdownChanged);

        if (modelHeightOffsetSlider != null)
            modelHeightOffsetSlider.SetValueWithoutNotify(modelHeightOffsetMeters);
        UpdateHeightOffsetSliderVisibility();

        CaptureAdminSliderDefaults();

        if (resetToDefaultsButton != null)
            resetToDefaultsButton.onClick.AddListener(ResetAdminSlidersToDefaults);

        if (changeModelToggle != null)
        {
            changeModelToggle.onValueChanged.AddListener(ApplyChangeModelToggleState);
            ApplyChangeModelToggleState(changeModelToggle.isOn);
        }

        ResolveCrossSceneReferences();

        RefreshModelList();

        InitAdminSettingsUI();
    }

    private void ApplyChangeModelToggleState(bool isOn)
    {
        if (modelDropdown != null) modelDropdown.interactable = isOn;
        if (browseButton != null) browseButton.interactable = isOn;
    }

    private void InitAdminSettingsUI()
    {
        ApplyRotationSpeed(rotationSpeedSlider != null ? rotationSpeedSlider.value : (adminOrbitCamera != null ? adminOrbitCamera.rotationSpeed : 15f));
        ApplyCameraDistance(cameraDistanceSlider != null ? cameraDistanceSlider.value : (adminOrbitCamera != null ? adminOrbitCamera.distance : 50f));
        ApplyCameraHeight(cameraHeightSlider != null ? cameraHeightSlider.value : (adminOrbitCamera != null ? adminOrbitCamera.heightOffset : 0f));
        ApplyCameraPitch(cameraPitchSlider != null ? cameraPitchSlider.value : (adminOrbitCamera != null ? adminOrbitCamera.pitch : 35f));

        if (rotationSpeedSlider != null) rotationSpeedSlider.onValueChanged.AddListener(ApplyRotationSpeed);
        if (cameraDistanceSlider != null) cameraDistanceSlider.onValueChanged.AddListener(ApplyCameraDistance);
        if (cameraHeightSlider != null) cameraHeightSlider.onValueChanged.AddListener(ApplyCameraHeight);
        if (cameraPitchSlider != null) cameraPitchSlider.onValueChanged.AddListener(ApplyCameraPitch);

    }

    private void ApplyRotationSpeed(float v)
    {
        if (adminOrbitCamera == null) adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (adminOrbitCamera != null) adminOrbitCamera.rotationSpeed = v;
    }

    private void ApplyCameraDistance(float v)
    {
        if (adminOrbitCamera == null) adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (adminOrbitCamera != null) adminOrbitCamera.distance = v;
    }

    private void ApplyCameraHeight(float v)
    {
        if (adminOrbitCamera == null) adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (adminOrbitCamera != null) adminOrbitCamera.heightOffset = v;
    }

    private void ApplyCameraPitch(float v)
    {
        if (adminOrbitCamera == null) adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (adminOrbitCamera != null) adminOrbitCamera.pitch = v;
    }

    private void ApplyGoogleMapToggle(bool isOn)
    {
        GameObject googleTilesetObj = null;
        foreach (var t in Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.name == "Google Photorealistic 3D Tiles") { googleTilesetObj = t.gameObject; break; }
        }
        if (googleTilesetObj != null)
            googleTilesetObj.SetActive(isOn);
        else
            Debug.LogWarning("[ChangeFile] Nie znaleziono obiektu 'Google Photorealistic 3D Tiles' -- nie mozna przelaczyc podkladu.");
    }

    private void ApplyDeferredSettingsOnSave()
    {
        ApplyGoogleMapToggle(googleMapToggle != null && googleMapToggle.isOn);

        if (adminBoundaryManager == null) adminBoundaryManager = Object.FindAnyObjectByType<BoundaryManager>(FindObjectsInactive.Include);
        if (adminBoundaryManager != null)
        {
            if (boundaryPaddingSlider != null) adminBoundaryManager.paddingMeters = boundaryPaddingSlider.value;
            if (boundaryHeightPaddingSlider != null) adminBoundaryManager.heightPaddingMeters = boundaryHeightPaddingSlider.value;

            if (adminBoundaryManager.targetModel != null)
                adminBoundaryManager.CalculateBoundary();
        }

        if (qualitySlider != null)
        {
            buildingMaxScreenSpaceError = qualitySlider.value;

            if (keepBuildingsVisibleFromAnyDistance && buildingMaxScreenSpaceError > maxScreenSpaceErrorCap)
            {
                Debug.Log($"[ChangeFile] Suwak jakości ustawił SSE {buildingMaxScreenSpaceError:F0}, ale opcja " +
                          $"'widoczność z każdej odległości' przycina go do {maxScreenSpaceErrorCap:F0} " +
                          "(wyżej model znika z oddali).");
            }

            if (buildingsRoot != null)
            {
                foreach (var t in buildingsRoot.GetComponentsInChildren<Cesium3DTileset>(true))
                {
                    t.maximumScreenSpaceError = EffectiveBuildingSSE;
                    if (keepBuildingsVisibleFromAnyDistance) t.enableFogCulling = false;
                }
            }
        }
        if (modelHeightOffsetSlider != null)
        {
            float newOffset = modelHeightOffsetSlider.value;
            if (!Mathf.Approximately(newOffset, modelHeightOffsetMeters))
            {
                float delta = newOffset - modelHeightOffsetMeters;
                modelHeightOffsetMeters = newOffset;

                if (loadedModelIsMultiTileset && buildingsRoot != null)
                {
                    Vector3 lp = buildingsRoot.transform.localPosition;
                    buildingsRoot.transform.localPosition = new Vector3(lp.x, lp.y + delta, lp.z);
                    Debug.Log($"[ChangeFile] Korekta wysokości modelu ustawiona na {modelHeightOffsetMeters:F1} m " +
                              $"(zmiana o {delta:+0.0;-0.0} m, localPosition.y: {lp.y:F1} -> {buildingsRoot.transform.localPosition.y:F1}).");

                    if (adminBoundaryManager != null && adminBoundaryManager.targetModel != null)
                        adminBoundaryManager.CalculateBoundary();
                }
            }
        }
    }

    private bool loadedModelIsMultiTileset = false;

    private void UpdateHeightOffsetSliderVisibility()
    {
        bool visible = loadedModelIsMultiTileset;

        if (modelHeightOffsetRow != null && modelHeightOffsetRow.activeSelf != visible)
            modelHeightOffsetRow.SetActive(visible);

        if (modelHeightOffsetSlider != null)
        {
            GameObject sliderObj = modelHeightOffsetSlider.gameObject;
            if (sliderObj != modelHeightOffsetRow && sliderObj.activeSelf != visible)
                sliderObj.SetActive(visible);
        }
    }

    void OnEnable()
    {
        UpdateHeightOffsetSliderVisibility();
    }

    private void SyncCameraSlidersToActualState()
    {
        if (adminOrbitCamera == null)
            adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (adminOrbitCamera == null) return;

        if (cameraDistanceSlider != null)
        {
            float d = adminOrbitCamera.distance;
            if (d > cameraDistanceSlider.maxValue)
            {
                Debug.Log($"[ChangeFile] Kadr wymaga dystansu {d:F0} m - poszerz zakres suwaka " +
                          $"(było max {cameraDistanceSlider.maxValue:F0} m).");
                cameraDistanceSlider.maxValue = Mathf.Ceil(d * 1.1f);
            }
            cameraDistanceSlider.SetValueWithoutNotify(Mathf.Clamp(d, cameraDistanceSlider.minValue, cameraDistanceSlider.maxValue));
        }

        if (cameraPitchSlider != null)
            cameraPitchSlider.SetValueWithoutNotify(
                Mathf.Clamp(adminOrbitCamera.pitch, cameraPitchSlider.minValue, cameraPitchSlider.maxValue));

        if (cameraHeightSlider != null)
            cameraHeightSlider.SetValueWithoutNotify(
                Mathf.Clamp(adminOrbitCamera.heightOffset, cameraHeightSlider.minValue, cameraHeightSlider.maxValue));

        Debug.Log($"[ChangeFile] Suwaki kamery zsynchronizowane ze stanem po załadowaniu " +
                  $"(dystans {adminOrbitCamera.distance:F0} m, pitch {adminOrbitCamera.pitch:F0}°).");
    }

    private struct SliderDefault
    {
        public Slider slider;
        public float value, min, max;
    }

    private List<SliderDefault> _adminSliderDefaults;

    private void CaptureAdminSliderDefaults()
    {
        Slider[] all =
        {
            rotationSpeedSlider, cameraDistanceSlider, cameraHeightSlider, cameraPitchSlider,
            boundaryPaddingSlider, boundaryHeightPaddingSlider, qualitySlider, modelHeightOffsetSlider
        };

        _adminSliderDefaults = new List<SliderDefault>();
        foreach (Slider s in all)
        {
            if (s == null) continue;
            _adminSliderDefaults.Add(new SliderDefault
            {
                slider = s,
                value = s.value,
                min = s.minValue,
                max = s.maxValue
            });
        }

        Debug.Log($"[ChangeFile] Zapamiętano wartości domyślne {_adminSliderDefaults.Count} suwaków panelu administratora.");
    }

    public void ResetAdminSlidersToDefaults()
    {
        if (_adminSliderDefaults == null || _adminSliderDefaults.Count == 0)
        {
            Debug.LogWarning("[ChangeFile] Brak zapamiętanych wartości domyślnych.");
            return;
        }

        foreach (var d in _adminSliderDefaults)
        {
            if (d.slider == null) continue;

            d.slider.minValue = d.min;
            d.slider.maxValue = d.max;

            d.slider.SetValueWithoutNotify(d.value);
            d.slider.onValueChanged.Invoke(d.slider.value);
        }

        Debug.Log("[ChangeFile] Przywrócono domyślne wartości suwaków.");
    }

    private static bool LooksLikeMultiModel(AppTilesetEntry entry)
    {
        if (entry == null || entry.tilesetPaths == null || entry.tilesetPaths.Count < 2)
        {
            Debug.Log($"[ChangeFile-MULTI] Wpis ma {(entry?.tilesetPaths?.Count ?? 0)} ścieżek - pojedynczy.");
            return false;
        }
        if (string.IsNullOrEmpty(entry.masterPath))
        {
            Debug.Log("[ChangeFile-MULTI] Brak masterPath - pojedynczy.");
            return false;
        }

        string masterDir = DirectoryOfUrl(entry.masterPath);
        if (string.IsNullOrEmpty(masterDir))
        {
            Debug.Log($"[ChangeFile-MULTI] Nie da się wyznaczyć katalogu mastera z '{entry.masterPath}' - pojedynczy.");
            return false;
        }

        HashSet<string> directChildDirs = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        HashSet<string> nestedDirs = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        foreach (string p in entry.tilesetPaths)
        {
            string dir = DirectoryOfUrl(p);
            if (string.IsNullOrEmpty(dir)) continue;
            if (string.Equals(dir, masterDir, System.StringComparison.OrdinalIgnoreCase)) continue;

            string parentOfDir = ParentDirectory(dir);
            if (string.Equals(parentOfDir, masterDir, System.StringComparison.OrdinalIgnoreCase))
                directChildDirs.Add(dir);
            else
                nestedDirs.Add(dir);
        }

        bool result = directChildDirs.Count > 1;

        Debug.Log($"[ChangeFile-MULTI] Master: {entry.masterPath}");
        Debug.Log($"[ChangeFile-MULTI] Katalog mastera: {masterDir}");
        int shown = 0;
        foreach (string p in entry.tilesetPaths)
        {
            if (shown++ >= 6) { Debug.Log($"[ChangeFile-MULTI] ...i {entry.tilesetPaths.Count - 6} dalszych."); break; }
            Debug.Log($"[ChangeFile-MULTI]   pod-tileset: {p}  (katalog: {DirectoryOfUrl(p)})");
        }
        Debug.Log($"[ChangeFile-MULTI] Folderów bezpośrednio przy masterze: {directChildDirs.Count}, " +
                  $"zagnieżdżonych głębiej (np. pod Data/): {nestedDirs.Count} " +
                  $"=> {(result ? "WIELOMODELOWY" : "pojedynczy")}");

        return result;
    }

    private static string ParentDirectory(string dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        int slash = dir.LastIndexOf('/');
        return (slash > 0) ? dir.Substring(0, slash) : null;
    }

    private static string DirectoryOfUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        string path = url.Replace("file:///", "").Replace("\\", "/");
        int slash = path.LastIndexOf('/');
        return (slash > 0) ? path.Substring(0, slash) : null;
    }

    private void ResolveCrossSceneReferences()
    {
        if (georeference == null)
            georeference = FindAuthoritativeGeoreference();

        if (buildingsRoot == null)
        {
            GameObject existingRoot = GameObject.Find("BuildingsRoot");
            if (existingRoot != null) buildingsRoot = existingRoot.transform;
        }

        if (buildingTilesetTemplate == null)
            buildingTilesetTemplate = FindDefaultBuildingTileset();

        if (adminOrbitCamera == null)
            adminOrbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);

        if (adminBoundaryManager == null)
            adminBoundaryManager = Object.FindAnyObjectByType<BoundaryManager>(FindObjectsInactive.Include);
    }
    private CesiumGeoreference FindAuthoritativeGeoreference()
    {
        foreach (var t in Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.name == "Google Photorealistic 3D Tiles")
            {
                CesiumGeoreference fromGoogle = t.GetComponentInParent<CesiumGeoreference>(true);
                if (fromGoogle != null)
                {
                    Debug.Log($"[ChangeFile] Georeference znaleziona przez podkład Google: '{fromGoogle.gameObject.name}' (InstanceID {fromGoogle.GetInstanceID()}).");
                    return fromGoogle;
                }
            }
        }

        CesiumGeoreference fallback = Object.FindAnyObjectByType<CesiumGeoreference>(FindObjectsInactive.Include);
        if (fallback != null)
            Debug.LogWarning($"[ChangeFile] Nie znaleziono podkładu Google, Georeference: '{fallback.gameObject.name}' (InstanceID {fallback.GetInstanceID()}).");
        return fallback;
    }

    private Cesium3DTileset FindDefaultBuildingTileset()
    {
        if (buildingsRoot != null)
        {
            Cesium3DTileset fromRoot = buildingsRoot.GetComponentInChildren<Cesium3DTileset>(true);
            if (fromRoot != null) return fromRoot;
        }

        AutoOrbitCamera orbit = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        if (orbit != null && orbit.targetModel != null)
        {
            Cesium3DTileset fromOrbit = orbit.targetModel.GetComponent<Cesium3DTileset>();
            if (fromOrbit != null) return fromOrbit;
        }

        foreach (var t in Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.name != "Google Photorealistic 3D Tiles")
                return t;
        }

        return null;
    }

    public void RefreshModelList()
    {
        availableModels.Clear();
        ScanAutoDirectory();
        LoadHistory();
        UpdateDropdownUI();
    }

    private void ScanAutoDirectory()
    {
        string autoDir = Path.Combine(Application.streamingAssetsPath, "Modele3D");
        if (!Directory.Exists(autoDir))
        {
            Directory.CreateDirectory(autoDir);
            return;
        }

        string[] jsonFiles = Directory.GetFiles(autoDir, "tileset.json", SearchOption.AllDirectories);

        foreach (string file in jsonFiles)
        {
            string folderName = new DirectoryInfo(Path.GetDirectoryName(file)).Name;
            string masterUrl = "file:///" + file.Replace("\\", "/");

            List<string> subPaths = TilesetJsonParser.ExpandToSubTilesets(masterUrl);

            AppTilesetEntry entry = new AppTilesetEntry();
            entry.displayName = "[Auto] " + folderName + BuildingsSuffix(subPaths.Count);
            entry.tilesetPaths = subPaths;
            entry.masterPath = masterUrl;

            if (!availableModels.Exists(m => FirstPath(m) == FirstPath(entry)))
                availableModels.Add(entry);
        }
    }

    private void LoadHistory()
    {
        if (!PlayerPrefs.HasKey(historyPrefsKey)) return;

        string json = PlayerPrefs.GetString(historyPrefsKey);
        AppTilesetHistory history = JsonUtility.FromJson<AppTilesetHistory>(json);

        if (history == null || history.entries == null) return;

        foreach (var entry in history.entries)
        {
            if (entry.tilesetPaths == null || entry.tilesetPaths.Count == 0) continue;
            if (!availableModels.Exists(m => FirstPath(m) == FirstPath(entry)))
                availableModels.Add(entry);
        }
    }

    private void SaveToHistory(AppTilesetEntry newEntry)
    {
        AppTilesetHistory history = new AppTilesetHistory();

        if (PlayerPrefs.HasKey(historyPrefsKey))
            history = JsonUtility.FromJson<AppTilesetHistory>(PlayerPrefs.GetString(historyPrefsKey));

        if (history.entries == null) history.entries = new List<AppTilesetEntry>();

        if (!history.entries.Exists(m => FirstPath(m) == FirstPath(newEntry)))
        {
            history.entries.Add(newEntry);
            string json = JsonUtility.ToJson(history);
            PlayerPrefs.SetString(historyPrefsKey, json);
            PlayerPrefs.Save();
        }
    }

    private void UpdateDropdownUI()
    {
        if (modelDropdown == null) return;

        modelDropdown.ClearOptions();
        List<string> options = new List<string>();

        foreach (var model in availableModels)
            options.Add(StripBuildingsSuffix(model.displayName));

        options.Add("Wybierz inny plik z dysku (Browse)...");
        modelDropdown.AddOptions(options);

    }

    public void OnDropdownChanged(int index)
    {
        if (index == availableModels.Count)
        {
            if (fileBrowser != null) fileBrowser.OpneFileExplorer();
            else Debug.LogError("Brak przypisanego skryptu FileBrowser!");
        }
    }

    public void AddNewModelFromBrowser(string rawPath)
    {
        if (string.IsNullOrEmpty(rawPath)) return;

        string masterUrl = "file:///" + rawPath.Replace("\\", "/");

        List<string> subPaths = TilesetJsonParser.ExpandToSubTilesets(masterUrl);

        string folderName = new DirectoryInfo(Path.GetDirectoryName(rawPath)).Name;

        AppTilesetEntry newEntry = new AppTilesetEntry();
        newEntry.displayName = folderName + BuildingsSuffix(subPaths.Count);
        newEntry.tilesetPaths = subPaths;
        newEntry.masterPath = masterUrl;

        SaveToHistory(newEntry);
        RefreshModelList();

        int newIndex = availableModels.FindIndex(m => FirstPath(m) == (subPaths.Count > 0 ? subPaths[0] : null));
        if (newIndex >= 0) modelDropdown.value = newIndex;
    }

    public void ChangeAndProcessNewModel()
    {
        ApplyDeferredSettingsOnSave();

        if (changeModelToggle != null && !changeModelToggle.isOn)
        {
            Debug.Log("[ChangeFile] Przełącznik 'Zmień model' wyłączony - zapisano tylko ustawienia, model bez zmian.");
            return;
        }

        int selectedIndex = modelDropdown.value;
        if (selectedIndex >= availableModels.Count) return;

        bool useGoogleMap = googleMapToggle != null && googleMapToggle.isOn;

        if (selectedIndex == _lastLoadedModelIndex && useGoogleMap == _lastLoadedUseGoogleMap)
        {
            Debug.Log("[ChangeFile] Wybrany model i podkład Google są takie same jak już wczytane - " +
                      "zapisano tylko ustawienia, bez przeładowania.");
            return;
        }

        ResolveCrossSceneReferences();

        GameObject oldMarker = GameObject.Find("MeasurementMarker");
        if (oldMarker != null) Destroy(oldMarker);

        HeightMeasurementTool miarka = Object.FindAnyObjectByType<HeightMeasurementTool>(FindObjectsInactive.Include);
        if (miarka != null && miarka.instructionText != null) miarka.instructionText.text = "";

        List<string> pathsToLoad = availableModels[selectedIndex].tilesetPaths;
        if (pathsToLoad == null || pathsToLoad.Count == 0) return;

        string masterUrl = availableModels[selectedIndex].masterPath;

        if (loadMasterAsSingleTileset && !string.IsNullOrEmpty(masterUrl) && pathsToLoad.Count > 1)
        {
            Debug.Log($"[ChangeFile] Master zawiera {pathsToLoad.Count} pod-tilesetów.");
            pathsToLoad = new List<string> { masterUrl };
        }
        else if (pathsToLoad.Count > 1 && string.IsNullOrEmpty(masterUrl))
        {
            Debug.LogWarning($"[ChangeFile] Wpis ma {pathsToLoad.Count} pod-tilesetów, ale brak masterPath!");
        }

        _lastLoadedModelIndex = selectedIndex;
        _lastLoadedUseGoogleMap = useGoogleMap;

        loadedModelIsMultiTileset = LooksLikeMultiModel(availableModels[selectedIndex]);
        Debug.Log($"[ChangeFile] Wgrywany model rozpoznany jako {(loadedModelIsMultiTileset ? "WIELOMODELOWY" : "pojedynczy")} " +
                  $"({availableModels[selectedIndex].tilesetPaths.Count} odwołań w masterze).");

        if (applyButton != null) applyButton.interactable = false;
        if (loadingOverlay != null) loadingOverlay.SetActive(true);

        StartCoroutine(SequenceLoadAndSetup(pathsToLoad, masterUrl, useGoogleMap));
    }

    private IEnumerator SequenceLoadAndSetup(List<string> urls, string masterUrl, bool useGoogleMap)
    {
        Debug.Log($"[ChangeFile] Start ładowania {urls.Count} budynku/ów...");

        if (CesiumOriginShiftSetup.Instance != null)
            CesiumOriginShiftSetup.Instance.SetActive(false);

        AutoOrbitCamera orbitCamera = Object.FindAnyObjectByType<AutoOrbitCamera>(FindObjectsInactive.Include);
        CutModelToPolygon cutPolygonScript = Object.FindAnyObjectByType<CutModelToPolygon>(FindObjectsInactive.Include);
        BoundaryManager boundaryManager = Object.FindAnyObjectByType<BoundaryManager>(FindObjectsInactive.Include);

        Cesium3DTileset template = buildingTilesetTemplate;
        if (template == null && orbitCamera != null && orbitCamera.targetModel != null)
            template = orbitCamera.targetModel.GetComponent<Cesium3DTileset>();

        if (template == null)
        {
            Debug.LogError("[ChangeFile] Brak szablonu Cesium3DTileset.");
            FinishLoading();
            yield break;
        }

        Transform root = EnsureBuildingsRoot(template);

        EnsureRootUnderAuthoritativeGeoreference(root);

        CesiumGeoreference[] allGeos = Object.FindObjectsByType<CesiumGeoreference>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (allGeos.Length > 1)
        {
            string names = "";
            foreach (var g in allGeos)
                names += $"'{g.gameObject.name}' (InstanceID {g.GetInstanceID()}, origin Lon {g.longitude:F4}, Lat {g.latitude:F4}); ";
            Debug.LogWarning($"[ChangeFile] W scenach istnieje {allGeos.Length} CesiumGeoreference: {names}" +
                             "Wszystkie obiekty gry (budynki, Google, kamera-anchor) powinny korzystać z jednej z nich.");
        }

        GameObject googleTilesetObj = cutPolygonScript != null ? cutPolygonScript.googleTileset : null;
        if (googleTilesetObj == null)
        {
            foreach (var t in Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.gameObject.name == "Google Photorealistic 3D Tiles") { googleTilesetObj = t.gameObject; break; }
            }
        }
        if (googleTilesetObj != null) googleTilesetObj.SetActive(useGoogleMap);

        float originalPitch = orbitCamera != null ? orbitCamera.pitch : 35f;
        float originalDistance = orbitCamera != null ? orbitCamera.distance : 50f;

        Debug.Log("[ChangeFile] Czyszczenie starych budynków...");
        _originAnchoredToTileset = false;
        ClearSpawnedClones();

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            if (child == template.transform) continue;
            Debug.LogWarning($"[ChangeFile] Usunięcie osieroconego obiektu pod BuildingsRoot: '{child.name}'.");
            Destroy(child.gameObject);
        }

        CesiumLocalLoader templateLoader = template.GetComponent<CesiumLocalLoader>();
        if (templateLoader != null)
        {
            Debug.LogWarning("[ChangeFile] Usunięcie CesiumLocalLoader z szablonu budynku (mógłby przywrócić domyślny, stary model).");
            templateLoader.enabled = false;
            Destroy(templateLoader);
        }

        CesiumCartographicPolygon[] oldPolygons = Object.FindObjectsByType<CesiumCartographicPolygon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var poly in oldPolygons) Destroy(poly.gameObject);
        GameObject namedPolygon = GameObject.Find("DynamicCartographicPolygon");
        if (namedPolygon != null) Destroy(namedPolygon);

        template.url = "";
        ClearChildTiles(template.transform);
        template.RecreateTileset();
        yield return new WaitForSeconds(1.0f);
        Debug.Log($"[ChangeFile] Wgrywanie budynku 1/{urls.Count}...");
        Cesium3DTileset firstBuilding = SpawnFirstBuilding(urls[0], template);
        List<Cesium3DTileset> buildings = new List<Cesium3DTileset> { firstBuilding };

        if (recenterGeoreferenceOrigin && georeference != null)
        {
            double ex = 0, ey = 0, ez = 0;
            bool gotEcef = false;
            string ecefSource = null;

            var candidates = new List<(string url, string label)>();
            if (!string.IsNullOrEmpty(masterUrl)) candidates.Add((masterUrl, "master tileset.json"));
            if (urls[0] != masterUrl) candidates.Add((urls[0], "pierwszy pod-tileset"));

            foreach (var cand in candidates)
            {
                if (!TilesetJsonParser.TryGetApproximateEcefCenter(cand.url, out ex, out ey, out ez))
                    continue;

                double mag = System.Math.Sqrt(ex * ex + ey * ey + ez * ez);
                if (mag < 6_300_000.0 || mag > 6_450_000.0)
                {
                    Debug.LogWarning($"[ChangeFile] odrzucenie środeka ECEF z '{cand.label}' " +
                                     $"(|r|={mag:F0} m - poza zakresem powierzchni Ziemi.");
                    continue;
                }

                gotEcef = true;
                ecefSource = cand.label;
                break;
            }

            if (gotEcef)
            {
                try
                {
                    double3 llh = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(new double3(ex, ey, ez));
                    georeference.SetOriginLongitudeLatitudeHeight(llh.x, llh.y, llh.z);
                    _originAnchoredToTileset = true;
                    Debug.Log($"[ChangeFile] Wczesne wyśrodkowanie origin ({ecefSource}): Lon {llh.x:F6}, Lat {llh.y:F6}, H {llh.z:F1}");

                    firstBuilding.RecreateTileset();

                    if (orbitCamera != null)
                        orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
                }
                catch (System.Exception ex2)
                {
                    Debug.LogWarning($"[ChangeFile] Nie udało się wcześnie wyśrodkować origin: {ex2.Message}");
                }
            }
        }

        yield return StartCoroutine(WaitForAllMeshes(buildings, 90f));

        Debug.Log("[ChangeFile] Budynek 1 gotowy");
        yield return StartCoroutine(FinalizeAfterLoad(root, useGoogleMap, orbitCamera, cutPolygonScript, boundaryManager, googleTilesetObj, originalPitch, originalDistance));

        if (urls.Count > 1)
        {
            List<string> remainingUrls = urls.GetRange(1, urls.Count - 1);
            Debug.Log($"[ChangeFile] Doładowywanie pozostałych {remainingUrls.Count} budynków.");

            List<Cesium3DTileset> additionalBuildings = SpawnAdditionalBuildings(remainingUrls, template, root, 1);
            buildings.AddRange(additionalBuildings);

            if (orbitCamera != null)
            {
                orbitCamera.pitch = 89f;
                orbitCamera.distance = Mathf.Max(orbitCamera.distance, 400f);
            }

            yield return StartCoroutine(WaitForAllMeshes(additionalBuildings, 90f, orbitCamera));

            Debug.Log("[ChangeFile] Wszystkie budynki wgrane.");
            yield return StartCoroutine(FinalizeAfterLoad(root, useGoogleMap, orbitCamera, cutPolygonScript, boundaryManager, googleTilesetObj, originalPitch, originalDistance));
        }

        SyncTextureModeWithToggle();

        SyncCameraSlidersToActualState();

        UpdateHeightOffsetSliderVisibility();

        Debug.Log("[ChangeFile] Gotowe.");
        FinishLoading();
    }
    private void EnsureRootUnderAuthoritativeGeoreference(Transform root)
    {
        if (georeference == null || root == null) return;

        CesiumGeoreference rootGeo = root.GetComponentInParent<CesiumGeoreference>(true);
        if (rootGeo == georeference) return; 

        string rootGeoDesc = rootGeo != null
            ? $"'{rootGeo.gameObject.name}' (InstanceID {rootGeo.GetInstanceID()})"
            : "żadną georeferencją (obiekt poza hierarchią CesiumGeoreference!)";

        root.SetParent(georeference.transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        foreach (var t in root.GetComponentsInChildren<Cesium3DTileset>(true))
            t.RecreateTileset();
    }

    private void SyncTextureModeWithToggle()
    {
        if (textureToggleHandler == null)
            textureToggleHandler = Object.FindAnyObjectByType<ToggleModelTexture>(FindObjectsInactive.Include);

        if (textureToggleHandler != null)
        {
            bool showTextures = textureToggle == null || textureToggle.isOn;
            textureToggleHandler.OnToggleValueChanged(showTextures);
            Debug.Log($"[ChangeFile] Zsynchronizowano tryb tekstur: {(showTextures ? "tekstury" : "biały z obrysem")}.");
        }
        else
        {
            foreach (var t in Object.FindObjectsByType<Cesium3DTileset>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null || t.gameObject.name == "Google Photorealistic 3D Tiles") continue;
                if (t.opaqueMaterial != null)
                {
                    t.opaqueMaterial = null;
                    t.RecreateTileset();
                }
            }
            Debug.Log("[ChangeFile] Brak ToggleModelTexture w scenie.");
        }
    }

    private Transform EnsureBuildingsRoot(Cesium3DTileset template)
    {
        if (buildingsRoot == null)
        {
            GameObject existing = GameObject.Find("BuildingsRoot");
            if (existing != null)
            {
                buildingsRoot = existing.transform;
            }
            else
            {
                GameObject go = new GameObject("BuildingsRoot");
                Transform parent = (georeference != null) ? georeference.transform : template.transform.parent;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                buildingsRoot = go.transform;
            }
        }

        if (template.transform.parent != buildingsRoot)
        {
            template.transform.SetParent(buildingsRoot, false);
            template.transform.localPosition = Vector3.zero;
            template.transform.localRotation = Quaternion.identity;
            template.transform.localScale = Vector3.one;
        }

        return buildingsRoot;
    }

    [Header("Pamięć podręczna kafelków")]
    public long buildingCacheBytes = 4L * 1024 * 1024 * 1024; 

    [Header("Widoczność niezależnie od odległości")]
    public float buildingMaxScreenSpaceError = 32f;

    private void ConfigureBuildingTileset(Cesium3DTileset t)
    {
        t.generateSmoothNormals = true;
        t.maximumCachedBytes = buildingCacheBytes;
        t.maximumScreenSpaceError = EffectiveBuildingSSE;

        t.forbidHoles = true;

        if (keepBuildingsVisibleFromAnyDistance)
            t.enableFogCulling = false;
    }

    private float EffectiveBuildingSSE =>
        keepBuildingsVisibleFromAnyDistance
            ? Mathf.Min(buildingMaxScreenSpaceError, maxScreenSpaceErrorCap)
            : buildingMaxScreenSpaceError;

    private Cesium3DTileset SpawnFirstBuilding(string url, Cesium3DTileset template)
    {
        template.gameObject.name = "Building_0";

        CesiumGlobeAnchor staleAnchor = template.GetComponent<CesiumGlobeAnchor>();
        if (staleAnchor != null)
        {
            DestroyImmediate(staleAnchor);
        }

        template.url = url;
        ConfigureBuildingTileset(template);
        template.RecreateTileset();
        return template;
    }
    private List<Cesium3DTileset> SpawnAdditionalBuildings(List<string> urls, Cesium3DTileset template, Transform root, int startIndex)
    {
        var result = new List<Cesium3DTileset>();
        if (urls == null) return result;

        for (int i = 0; i < urls.Count; i++)
        {
            int buildingIndex = startIndex + i;
            GameObject clone = Instantiate(template.gameObject, root);
            clone.name = "Building_" + buildingIndex;

            clone.transform.localPosition = template.transform.localPosition;
            clone.transform.localRotation = template.transform.localRotation;
            clone.transform.localScale = template.transform.localScale;

            CesiumLocalLoader clonedLoader = clone.GetComponent<CesiumLocalLoader>();
            if (clonedLoader != null)
            {
                clonedLoader.enabled = false;
                Destroy(clonedLoader);
            }

            CesiumGlobeAnchor clonedAnchor = clone.GetComponent<CesiumGlobeAnchor>();
            if (clonedAnchor != null)
                DestroyImmediate(clonedAnchor);

            ClearChildTiles(clone.transform);

            Cesium3DTileset cloneTileset = clone.GetComponent<Cesium3DTileset>();
            cloneTileset.url = urls[i];
            ConfigureBuildingTileset(cloneTileset);
            cloneTileset.RecreateTileset();

            _spawnedClones.Add(clone);
            result.Add(cloneTileset);
        }

        return result;
    }

    private IEnumerator FinalizeAfterLoad(
        Transform root, bool useGoogleMap,
        AutoOrbitCamera orbitCamera, CutModelToPolygon cutPolygonScript, BoundaryManager boundaryManager,
        GameObject googleTilesetObj, float originalPitch, float originalDistance)
    {
        if (recenterGeoreferenceOrigin && georeference != null)
        {
            LogGeoreferenceState("przed AlignRenderedGeometryToDeclaredOrigin");

            yield return StartCoroutine(AlignRenderedGeometryToDeclaredOrigin(root, orbitCamera));

            bool recentered = RecenterOrigin(root, out float shiftMeters);
            yield return new WaitForSeconds(0.5f);

            LogGeoreferenceState(recentered ? "po udanym RecenterOrigin" : "po pominiętym RecenterOrigin");

            if (!recentered && retryRecenterWhenGeometryAppears &&
                root != null && root.GetComponentsInChildren<Renderer>().Length == 0)
            {
                Debug.LogWarning("[ChangeFile] RecenterOrigin pominięty z braku geometrii. Ponowne urucomienie w tle.");
                StartCoroutine(RetryRecenterWhenGeometryAppears(root, orbitCamera));
            }
            if (recentered)
            {
                Debug.Log($"[ChangeFile] Origin przesunięty o {shiftMeters:F0} m - tilesety przeładowane.");

                if (orbitCamera != null)
                {
                    orbitCamera.pitch = 89f;
                    orbitCamera.distance = (shiftMeters > 1000f) ? 250f : 600f;
                    orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
                }

                yield return StartCoroutine(WaitForRootRenderers(root, 120f, orbitCamera));

                if (root != null && root.GetComponentsInChildren<Renderer>().Length > 0)
                {
                    yield return new WaitForSeconds(5f);
                    Debug.Log($"[ChangeFile] Kafelki wróciły ({root.GetComponentsInChildren<Renderer>().Length} rendererów).");
                }
                else
                {
                    Debug.LogWarning("[ChangeFile] Kafelki nie wróciły w 120 s po centrowaniu originu - " +
                                     "poligon i granice mogą powstać na niepełnej geometrii.");
                }
            }
        }

        CheckSpread(root);

        if (loadedModelIsMultiTileset && !Mathf.Approximately(modelHeightOffsetMeters, 0f))
        {
            Vector3 lp = root.localPosition;
            root.localPosition = new Vector3(lp.x, lp.y + modelHeightOffsetMeters, lp.z);
            Debug.Log($"[ChangeFile] Nałożono korektę wysokości modelu: {modelHeightOffsetMeters:+0.0;-0.0} m " +
                      $"(localPosition.y: {lp.y:F1} -> {root.localPosition.y:F1}).");
        }
        else if (!loadedModelIsMultiTileset && !Mathf.Approximately(modelHeightOffsetMeters, 0f))
        {
            Debug.Log($"[ChangeFile] Model pojedynczy - pomijanie korekty wysokości ({modelHeightOffsetMeters:F1} m).");
        }

        if (orbitCamera != null) orbitCamera.targetModel = root.gameObject;
        if (boundaryManager != null) boundaryManager.targetModel = root.gameObject;
        if (cutPolygonScript != null) cutPolygonScript.modelToTrack = root.gameObject;

        if (orbitCamera != null)
        {
            orbitCamera.pitch = 89f;
            orbitCamera.distance = 250f;
            if (TryGetRelevantBounds(root, out Bounds wideBounds))
            {
                float spread = Mathf.Max(wideBounds.size.x, wideBounds.size.z);

                float wideDistance = Mathf.Max(250f, spread * 1.3f);
                orbitCamera.distance = (useGoogleMap && cutPolygonScript != null)
                    ? Mathf.Min(wideDistance, polygonCameraDistance)
                    : wideDistance;

                orbitCamera.SetTargetCenterImmediate(wideBounds.center);
            }
            yield return StartCoroutine(orbitCamera.FocusOnModelCoroutine(root.gameObject));
            yield return new WaitForSeconds(1.5f);
        }
        if (useGoogleMap && cutPolygonScript != null)
        {
            Cesium3DTileset[] buildingTilesets = root.GetComponentsInChildren<Cesium3DTileset>(true);
            float[] savedSSE = new float[buildingTilesets.Length];
            bool[] savedFrustum = new bool[buildingTilesets.Length];
            bool[] savedFog = new bool[buildingTilesets.Length];

            for (int i = 0; i < buildingTilesets.Length; i++)
            {
                savedSSE[i] = buildingTilesets[i].maximumScreenSpaceError;
                savedFrustum[i] = buildingTilesets[i].enableFrustumCulling;
                savedFog[i] = buildingTilesets[i].enableFogCulling;

                buildingTilesets[i].maximumScreenSpaceError = polygonForcedScreenSpaceError;
                buildingTilesets[i].enableFrustumCulling = false;
                buildingTilesets[i].enableFogCulling = false;
            }

            float savedDistance = (orbitCamera != null) ? orbitCamera.distance : 0f;
            if (orbitCamera != null)
            {
                orbitCamera.pitch = 89f;
                orbitCamera.distance = polygonCameraDistance;
                orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
            }

            Debug.Log($"[ChangeFile] Wymuszenie szczegółu (SSE {polygonForcedScreenSpaceError:F0}) na {buildingTilesets.Length} tileset(ach) " +
                      $"i podjechanie kamerą na {polygonCameraDistance:F0} m do originu {OriginWorldPosition} przed liczeniem obrysu.");

            float meshWait = 0f;
            bool cameraPulledCloser = false;
            while (meshWait < 90f && root.GetComponentsInChildren<MeshFilter>().Length == 0)
            {
                meshWait += 0.5f;

                if (!cameraPulledCloser && meshWait >= 45f && orbitCamera != null)
                {
                    cameraPulledCloser = true;
                    orbitCamera.distance = Mathf.Max(120f, polygonCameraDistance * 0.4f);
                    orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
                    Debug.LogWarning($"[ChangeFile] Wciąż brak geometrii po {meshWait:F0} s - zmniejszenie dystansu na $(dystans {orbitCamera.distance:F0} m.");
                }

                yield return new WaitForSeconds(0.5f);
            }

            int meshCount = root.GetComponentsInChildren<MeshFilter>().Length;
            if (meshCount > 0)
            {
                yield return new WaitForSeconds(6f);
                meshCount = root.GetComponentsInChildren<MeshFilter>().Length;
                Debug.Log($"[ChangeFile] Geometria gotowa do liczenia obrysu: {meshCount} meshy (po {meshWait:F1} s).");
            }
            else
            {
                Debug.LogWarning("[ChangeFile] Nie udało się wymusić geometrii przed liczeniem obrysu.");
            }

            Debug.Log("[ChangeFile] Generowanie poligonu obcinającego dla terenu Google");
            cutPolygonScript.modelToTrack = root.gameObject;
            yield return StartCoroutine(cutPolygonScript.RunTheScriptCoroutine());

            for (int i = 0; i < buildingTilesets.Length; i++)
            {
                if (buildingTilesets[i] == null) continue;
                buildingTilesets[i].maximumScreenSpaceError = savedSSE[i];
                buildingTilesets[i].enableFrustumCulling = savedFrustum[i];
                buildingTilesets[i].enableFogCulling = savedFog[i];
            }
            if (orbitCamera != null)
            {
                if (TryGetRelevantBounds(root, out Bounds finalBounds))
                {
                    float spreadNow = Mathf.Max(finalBounds.size.x, finalBounds.size.z);
                    orbitCamera.distance = Mathf.Max(250f, spreadNow * 1.3f);
                    orbitCamera.SetTargetCenterImmediate(finalBounds.center);
                }
                else if (savedDistance > 0f)
                {
                    orbitCamera.distance = savedDistance;
                }
            }

            if (googleTilesetObj != null)
            {
                CesiumPolygonRasterOverlay polygonOverlay = googleTilesetObj.GetComponent<CesiumPolygonRasterOverlay>();
                if (polygonOverlay != null)
                {
                    polygonOverlay.enabled = false;
                    yield return null;
                    polygonOverlay.enabled = true;
                }
            }
            yield return new WaitForSeconds(0.5f);

            Debug.Log("[ChangeFile] Sprawdzanie, czy budynek nadal ma geometrię po reloadzie podkładu Google...");
            yield return StartCoroutine(WaitForRootRenderers(root, 30f, orbitCamera));
        }

        Debug.Log("[ChangeFile] Przeliczanie granic BoundaryManagera...");
        if (boundaryManager != null)
        {
            boundaryManager.targetModel = root.gameObject;
            yield return StartCoroutine(boundaryManager.WaitAndCalculateBounds());
        }

        if (orbitCamera != null)
        {
            orbitCamera.pitch = originalPitch;
            orbitCamera.distance = originalDistance;

            if (TryGetRelevantBounds(root, out Bounds finalBounds))
            {
                float finalSpread = Mathf.Max(finalBounds.size.x, finalBounds.size.z);
                orbitCamera.distance = Mathf.Max(originalDistance, finalSpread * 0.9f);
                orbitCamera.SetTargetCenterImmediate(finalBounds.center);

                yield return StartCoroutine(WaitForRootRenderers(root, 8f, null));
            }
            else
            {
                yield return StartCoroutine(orbitCamera.FocusOnModelCoroutine(root.gameObject));
            }
        }
    }

    private void ClearSpawnedClones()
    {
        foreach (var go in _spawnedClones)
            if (go != null) Destroy(go);
        _spawnedClones.Clear();
    }

    private void ClearChildTiles(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
            Destroy(t.GetChild(i).gameObject);
    }

    private Vector3 OriginWorldPosition => georeference != null ? georeference.transform.position : Vector3.zero;

    private bool HasNearRenderer(GameObject go)
    {
        Vector3 origin = OriginWorldPosition;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if ((r.bounds.center - origin).magnitude <= FarGeometryThreshold) return true;
        return false;
    }

    private IEnumerator WaitForAllMeshes(List<Cesium3DTileset> buildings, float timeout, AutoOrbitCamera assistCamera = null)
    {
        yield return null;

        if (assistCamera != null)
        {
            assistCamera.pitch = 89f;
            assistCamera.distance = 600f;
            assistCamera.SetTargetCenterImmediate(OriginWorldPosition);
            Debug.Log($"[ChangeFile] Kamera ustawiona na nowy origin {OriginWorldPosition} - bez tego Cesium nie zacznie streamować kafelków.");
        }

        float elapsed = 0f;
        float nextAssistAt = 12f;
        float stableFarTime = 0f;
        bool cullingRelaxed = false;

        while (elapsed < timeout)
        {
            bool allReadyNear = true;
            bool allReadyAnywhere = true;
            bool anyRendererAtAll = false;
            foreach (var b in buildings)
            {
                if (b == null) continue;
                int rendererCount = b.GetComponentsInChildren<Renderer>().Length;
                if (rendererCount > 0) anyRendererAtAll = true;
                if (!HasNearRenderer(b.gameObject)) allReadyNear = false;
                if (rendererCount == 0) allReadyAnywhere = false;
            }
            if (allReadyNear) yield break;

            if (allReadyAnywhere)
            {
                stableFarTime += 0.5f;
                if (stableFarTime >= 2f)
                {
                    Debug.Log("[ChangeFile] Wszystkie budynki mają geometrię, ale renderuje się ona daleko od origin.");
                    yield break;
                }
            }
            else
            {
                stableFarTime = 0f;
            }

            if (!cullingRelaxed && elapsed >= 30f && !anyRendererAtAll)
            {
                cullingRelaxed = true;
                foreach (var b in buildings)
                {
                    if (b == null) continue;
                    b.enableFrustumCulling = false;
                    b.enableFogCulling = false;
                }
                Debug.LogWarning("[ChangeFile] 30 s bez jakiejkolwiek geometrii - Dodatkowe wyłączenie frustum/fog culling na budynkach, żeby wymusić streaming.");
            }

            elapsed += 0.5f;
            if (assistCamera != null && elapsed >= nextAssistAt)
            {
                assistCamera.pitch = 89f;
                assistCamera.distance = Mathf.Min(assistCamera.distance * 2f, 4000f);
                assistCamera.SetTargetCenterImmediate(OriginWorldPosition);
                nextAssistAt += 12f;
                Debug.Log($"[ChangeFile] Część budynków wciąż bez geometrii po {elapsed:F0} s - poszerzenie kadru (dystans {assistCamera.distance:F0} m, cel {OriginWorldPosition}).");
            }

            yield return new WaitForSeconds(0.5f);
        }

        bool nothingAtAll = true;
        foreach (var b in buildings)
        {
            if (b == null) continue;
            if (b.GetComponentsInChildren<Renderer>().Length > 0) { nothingAtAll = false; break; }
        }

        if (nothingAtAll && extraWaitWhenNoGeometry > 0f)
        {
            Debug.LogWarning($"[ChangeFile] Po {timeout:F0} s nie ma ani jednego renderera - streaming w ogóle nie ruszył. " +
                             $"Dodatkowe oczekiwanie do {extraWaitWhenNoGeometry:F0} s (bez tego RecenterOrigin nie miałby czego wyśrodkować).");

            float extra = 0f;
            while (extra < extraWaitWhenNoGeometry)
            {
                bool anyNow = false;
                foreach (var b in buildings)
                {
                    if (b == null) continue;
                    if (b.GetComponentsInChildren<Renderer>().Length > 0) { anyNow = true; break; }
                }

                if (anyNow)
                {
                    Debug.Log($"[ChangeFile] Geometria pojawiła się po dodatkowych {extra:F0} s ");
                    yield return new WaitForSeconds(3f);
                    yield break;
                }

                extra += 0.5f;
                if (assistCamera != null && Mathf.Approximately(extra % 10f, 0f))
                {
                    assistCamera.distance = Mathf.Min(assistCamera.distance * 1.5f, 8000f);
                    Debug.Log($"[ChangeFile] Dodatkowe oczekiwanie {extra:F0} s - dodatkowe poszerzenie kadru (dystans {assistCamera.distance:F0} m).");
                }
                yield return new WaitForSeconds(0.5f);
            }

            Debug.LogError($"[ChangeFile] Po łącznie {timeout + extraWaitWhenNoGeometry:F0} s wciąż zero geometrii. " +
                           "Origin pozostanie tam, gdzie ustawił go tileset.json");
        }
        else
        {
            Debug.LogWarning("[ChangeFile] Nie wszystkie budynki zdążyły się wczytać w limicie czasu.");
        }
    }

    private IEnumerator WaitForRootRenderers(Transform root, float timeout, AutoOrbitCamera assistCamera)
    {
        yield return null;

        if (assistCamera != null)
        {
            assistCamera.pitch = 89f;
            assistCamera.SetTargetCenterImmediate(OriginWorldPosition);
        }

        float elapsed = 0f;
        float nextAssistAt = 12f;

        while (elapsed < timeout)
        {
            if (root != null && HasNearRenderer(root.gameObject))
            {
                Debug.Log($"[ChangeFile] Geometria wróciła po {elapsed:F1} s od przesunięcia origin.");
                yield break;
            }

            elapsed += 0.5f;

            if (assistCamera != null && elapsed >= nextAssistAt)
            {
                assistCamera.pitch = 89f;
                assistCamera.distance = Mathf.Min(assistCamera.distance * 2f, 4000f);
                nextAssistAt += 12f;
            }

            yield return new WaitForSeconds(0.5f);
        }
        Renderer[] anyRenderers = root != null ? root.GetComponentsInChildren<Renderer>() : System.Array.Empty<Renderer>();
        Vector3 curOrigin = OriginWorldPosition;
        if (anyRenderers.Length > 0)
        {
            Vector3 rc = anyRenderers[0].bounds.center;
            Debug.LogWarning($"[ChangeFile] Geometria nie wróciła 'blisko origin' w limicie czasu, ale istnieje {anyRenderers.Length} rendererów " +
                              $"(pierwszy: środek {rc}, odległość od aktualnego originu {(rc - curOrigin).magnitude:F0} m). " +
                              $"Aktualna pozycja georeferencji: {curOrigin}. Jeśli to inna pozycja niż w poprzednich logach 'Wyliczono nowe granice' - " +
                              "origin przesunął się ponownie w międzyczasie i to jest prawdziwa przyczyna, nie znikająca geometria.");
        }
        else
        {
            Debug.LogWarning($"[ChangeFile] Geometria nie wróciła w limicie czasu i nie ma żadnych rendererów pod rootem " +
                              $"(0 znalezionych). Aktualna pozycja georeferencji: {curOrigin}.");
        }
    }

    private bool TryGetCombinedBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) { bounds = new Bounds(); return false; }

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return true;
    }
    private bool TryGetNearOriginBounds(Transform root, out Bounds bounds, out int nearCount, out int farCount)
    {
        bounds = new Bounds();
        nearCount = 0;
        farCount = 0;

        Vector3 origin = OriginWorldPosition;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            if ((r.bounds.center - origin).magnitude > FarGeometryThreshold) { farCount++; continue; }
            if (nearCount == 0) bounds = r.bounds;
            else bounds.Encapsulate(r.bounds);
            nearCount++;
        }
        return nearCount > 0;
    }

    private bool TryGetRelevantBounds(Transform root, out Bounds bounds)
    {
        if (TryGetNearOriginBounds(root, out bounds, out _, out _)) return true;
        return TryGetCombinedBounds(root, out bounds);
    }
    private void LogFarGeometry(Transform root, int maxSamples = 6)
    {
        Vector3 origin = OriginWorldPosition;
        int shown = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            Vector3 c = r.bounds.center;
            float dist = (c - origin).magnitude;
            if (dist <= FarGeometryThreshold) continue;
            if (++shown >= maxSamples) break;
        }
    }

    private static string GetHierarchyPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }

    private IEnumerator AlignRenderedGeometryToDeclaredOrigin(Transform root, AutoOrbitCamera orbitCamera)
    {
        if (!_originAnchoredToTileset || georeference == null || root == null) yield break;

        Vector3 origin = OriginWorldPosition;

        List<Transform> misplaced = new List<Transform>();
        Bounds farBounds = new Bounds();
        bool hasFar = false;

        foreach (Transform child in root)
        {
            Renderer[] rs = child.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;

            bool anyNear = false;
            foreach (var r in rs)
                if ((r.bounds.center - origin).magnitude <= FarGeometryThreshold) { anyNear = true; break; }
            if (anyNear) continue;

            Bounds cb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) cb.Encapsulate(rs[i].bounds);

            misplaced.Add(child);
            if (!hasFar) { farBounds = cb; hasFar = true; }
            else farBounds.Encapsulate(cb);
        }
        if (!hasFar) yield break;

        float dist = (farBounds.center - origin).magnitude;
        if (dist <= FarGeometryThreshold) yield break;

        var originalSSE = new Dictionary<Cesium3DTileset, float>();
        var originalFrustum = new Dictionary<Cesium3DTileset, bool>();
        var originalFog = new Dictionary<Cesium3DTileset, bool>();
        foreach (var t in root.GetComponentsInChildren<Cesium3DTileset>(true))
        {
            originalSSE[t] = t.maximumScreenSpaceError;
            originalFrustum[t] = t.enableFrustumCulling;
            originalFog[t] = t.enableFogCulling;
            t.maximumScreenSpaceError = 0.00001f;
            t.enableFrustumCulling = false;
            t.enableFogCulling = false;
        }

        try
        {
            Vector3 c = farBounds.center;
            Vector3 cLocal = georeference.transform.InverseTransformPoint(c);
            double3 cW = georeference.TransformUnityPositionToEarthCenteredEarthFixed(new double3(cLocal.x, cLocal.y, cLocal.z));
            double3 oP = georeference.TransformUnityPositionToEarthCenteredEarthFixed(double3.zero);

            double3 llhW = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(cW);
            double3 llhP = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(oP);

            double3x3 mW = EnuToUnityColumns(llhW.x, llhW.y);
            double3x3 mP = EnuToUnityColumns(llhP.x, llhP.y);

            double3x3 qD = math.mul(math.transpose(mW), mP);
            double3 tD = math.mul(math.transpose(mW), oP - cW);

            quaternion qm = new quaternion(new float3x3((float3)qD.c0, (float3)qD.c1, (float3)qD.c2));
            Quaternion q = qm;
            Vector3 t = new Vector3((float)tD.x, (float)tD.y, (float)tD.z);

            foreach (Transform child in misplaced)
            {
                child.localRotation = q * child.localRotation;
                child.localPosition = q * child.localPosition + t;
            }

            Debug.Log($"[ChangeFile] Korekta danych nałożona na {misplaced.Count} budynek/ów: obrót {Quaternion.Angle(Quaternion.identity, q):F1}°, " +
                      $"przesunięcie {t.magnitude:F0} m. Środek geometrii trafia w origin (Unity ~0,0,0).");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[ChangeFile] Nie udało się nałożyć korekty danych: {ex.Message}");
            RestoreTilesetSettings(originalSSE, originalFrustum, originalFog);
            yield break;
        }

        if (orbitCamera != null)
        {
            orbitCamera.pitch = 89f;
            orbitCamera.distance = Mathf.Max(orbitCamera.distance, 400f);
            orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
        }

        yield return null;
        yield return StartCoroutine(WaitForRootRenderers(root, 150f, null));

        if (TryGetNearOriginBounds(root, out Bounds fixedBounds, out int fixedNear, out _))
            Debug.Log($"[ChangeFile] Po korekcie: {fixedNear} rendererów przy originie, środek {fixedBounds.center}, rozmiar {fixedBounds.size}.");
        else
            Debug.LogWarning("[ChangeFile] Po korekcie nadal brak geometrii przy originie - należy sprawdić dane modelu.");

        RestoreTilesetSettings(originalSSE, originalFrustum, originalFog);
    }

    private static void RestoreTilesetSettings(
        Dictionary<Cesium3DTileset, float> sse,
        Dictionary<Cesium3DTileset, bool> frustum,
        Dictionary<Cesium3DTileset, bool> fog)
    {
        foreach (var kvp in sse)
        {
            if (kvp.Key == null) continue;
            kvp.Key.maximumScreenSpaceError = kvp.Value;
            if (frustum.TryGetValue(kvp.Key, out bool f)) kvp.Key.enableFrustumCulling = f;
            if (fog.TryGetValue(kvp.Key, out bool g)) kvp.Key.enableFogCulling = g;
        }
    }
    private static double3x3 EnuToUnityColumns(double lonDeg, double latDeg)
    {
        double lam = math.radians(lonDeg);
        double phi = math.radians(latDeg);
        double sinL = math.sin(lam), cosL = math.cos(lam);
        double sinP = math.sin(phi), cosP = math.cos(phi);

        double3 east  = new double3(-sinL, cosL, 0.0);
        double3 up    = new double3(cosP * cosL, cosP * sinL, sinP);
        double3 north = new double3(-sinP * cosL, -sinP * sinL, cosP);
        return new double3x3(east, up, north);
    }

    private void LogGeoreferenceState(string label)
    {
        if (georeference == null) return;

        Transform gt = georeference.transform;
        Debug.Log($"[ChangeFile] {label}: pozycja {gt.position}, obrót {gt.rotation.eulerAngles}, " +
                  $"skala {gt.lossyScale}, origin lon/lat/h = ({georeference.longitude:F6}, " +
                  $"{georeference.latitude:F6}, {georeference.height:F1}).");
    }

    private IEnumerator RetryRecenterWhenGeometryAppears(Transform root, AutoOrbitCamera orbitCamera)
    {
        const float RetryTimeout = 180f;
        float waited = 0f;

        while (waited < RetryTimeout)
        {
            if (root == null) yield break;

            if (root.GetComponentsInChildren<Renderer>().Length > 0)
            {
                yield return new WaitForSeconds(3f);

                LogGeoreferenceState("przed ponowionym RecenterOrigin");
                bool ok = RecenterOrigin(root, out float shift);
                LogGeoreferenceState(ok ? "po ponowionym RecenterOrigin" : "ponowiony RecenterOrigin też się nie udał");

                if (ok)
                {
                    Debug.Log($"[ChangeFile] Ponowione centrowanie originu udane (przesunięcie {shift:F0} m).");

                    if (orbitCamera != null)
                        orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);

                    float back = 0f;
                    while (back < 90f && (root == null || root.GetComponentsInChildren<Renderer>().Length == 0))
                    {
                        back += 0.5f;
                        yield return new WaitForSeconds(0.5f);
                    }

                    if (root == null || root.GetComponentsInChildren<Renderer>().Length == 0)
                    {
                        Debug.LogWarning("[ChangeFile] Po ponowionym centrowaniu kafelki nie wróciły w 90 s.");
                        yield break;
                    }

                    yield return new WaitForSeconds(5f);
                    Debug.Log($"[ChangeFile] Kafelki wróciły po {back:F0} s - przeliczanie granic i odświeżenie poligonu obcinającego.");

                    BoundaryManager bm = Object.FindAnyObjectByType<BoundaryManager>(FindObjectsInactive.Include);
                    if (bm != null) bm.CalculateBoundary();

                    CutModelToPolygon cut = Object.FindAnyObjectByType<CutModelToPolygon>(FindObjectsInactive.Include);
                    if (cut != null)
                    {
                        cut.modelToTrack = root.gameObject;
                        cut.RunTheScript();
                    }

                    if (orbitCamera != null)
                        orbitCamera.SetTargetCenterImmediate(OriginWorldPosition);
                }
                yield break;
            }

            waited += 1f;
            yield return new WaitForSeconds(1f);
        }

        Debug.LogWarning($"[ChangeFile] Ponowienie RecenterOrigin: geometria nie pojawiła się przez {RetryTimeout:F0} s.");
    }

    private bool RecenterOrigin(Transform root, out float shiftMeters)
    {
        shiftMeters = 0f;
        Vector3 origin = OriginWorldPosition;

        bool hasNear = TryGetNearOriginBounds(root, out Bounds nearBounds, out int nearCount, out int farCount);
        Bounds bounds;

        if (hasNear)
        {
            bounds = nearBounds;
            if (farCount > 0)
            {
                Debug.LogWarning($"[ChangeFile] RecenterOrigin: {farCount} rendererów leży >{FarGeometryThreshold / 1000f:F0} km od origin. Lista poniżej:");
                LogFarGeometry(root);
            }
        }
        else if (_originAnchoredToTileset)
        {
            if (TryGetCombinedBounds(root, out Bounds farOnly))
            {
                Debug.LogError($"[ChangeFile] RecenterOrigin: origin jest zakotwiczony na transformie z tileset.json, " +
                               $"ale cała wyrenderowana geometria ({root.GetComponentsInChildren<Renderer>().Length} rendererów) leży ~{(farOnly.center - origin).magnitude:F0} m od niego! " +
                               "BuildingsRoot renderuje się jako geometria z innej lokalizacji " +
                               "(stary model / loader domyślny / rozjazd między transformem w tileset.json a zawartością b3dm). Lista obiektów:");
                LogFarGeometry(root);
            }
            else
            {
                Debug.LogWarning("[ChangeFile] RecenterOrigin: brak jakiejkolwiek wyrenderowanej geometrii pod rootem.");
            }
            return false;
        }
        else if (TryGetCombinedBounds(root, out Bounds allBounds))
        {
            Debug.LogWarning($"[ChangeFile] RecenterOrigin: przy originie nie ma geometrii, ale istnieje ~{(allBounds.center - origin).magnitude:F0} m dalej " +
                             "- origin nie był zakotwiczony w tileset.json.");
            bounds = allBounds;
        }
        else
        {
            Debug.LogWarning("[ChangeFile] RecenterOrigin: brak wyrenderowanej geometrii pod rootem.");
            return false;
        }

        try
        {
            Vector3 c = bounds.center;
            shiftMeters = (c - origin).magnitude;
            Vector3 cLocal = georeference.transform.InverseTransformPoint(c);
            double3 ecef = georeference.TransformUnityPositionToEarthCenteredEarthFixed(new double3(cLocal.x, cLocal.y, cLocal.z));
            double3 llh = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(ecef);
            georeference.SetOriginLongitudeLatitudeHeight(llh.x, llh.y, llh.z);
            Debug.Log($"[ChangeFile] Origin wyśrodkowany na budynkach: Lon {llh.x:F6}, Lat {llh.y:F6}, H {llh.z:F1} (przesunięcie {shiftMeters:F0} m)");

            int recreated = 0;
            foreach (var t in root.GetComponentsInChildren<Cesium3DTileset>(true))
            {
                if (t == null) continue;
                t.RecreateTileset();
                recreated++;
            }
            if (recreated > 0)
                Debug.Log($"[ChangeFile] Wymuszono pełny reload {recreated} tileset(ów) po przesunięciu origin.");

            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[ChangeFile] Nie udało się wyśrodkować origin: {ex.Message}");
            return false;
        }
    } 

    private void CheckSpread(Transform root)
    {
        if (!TryGetRelevantBounds(root, out Bounds bounds)) return;

        float spread = Mathf.Max(bounds.size.x, bounds.size.z);
        if (spread > maxModelSpreadMeters)
        {
            Debug.LogWarning($"[ChangeFile] Budynki są rozrzucone na ~{spread:F0} m " +
                             $"(zakładany limit {maxModelSpreadMeters:F0} m). Prostokąt ograniczający będzie bardzo duży.");
        }
        else
        {
            Debug.Log($"[ChangeFile] Rozrzut budynków: ~{spread:F0} m (w normie).");
        }
    }

    private static string FirstPath(AppTilesetEntry e)
    {
        return (e != null && e.tilesetPaths != null && e.tilesetPaths.Count > 0) ? e.tilesetPaths[0] : null;
    }

    private static string StripBuildingsSuffix(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        return System.Text.RegularExpressions.Regex.Replace(name, @"\s*\(\d+\s+budynków\)\s*$", "");
    }

    private static string BuildingsSuffix(int count)
    {
        return "";
    }

    private void FinishLoading()
    {
        if (applyButton != null) applyButton.interactable = true;
        if (loadingOverlay != null) loadingOverlay.SetActive(false);

        if (CesiumOriginShiftSetup.Instance != null)
            CesiumOriginShiftSetup.Instance.SetActive(true);
    }
}