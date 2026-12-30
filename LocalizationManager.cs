using UnityEngine;
using System;
using System.Collections.Generic;

[System.Serializable]
public class LocalizedEntry
{
    public string key;
    public string pl;
    public string en;
}

[System.Serializable]
public class LocalizationData
{
    public List<LocalizedEntry> entries = new List<LocalizedEntry>();
}

public enum AppLanguage { Polish, English }

public class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance { get; private set; }

    public string resourcesPath = "Localization/translations";

    public AppLanguage defaultLanguage = AppLanguage.Polish;

    public event Action OnLanguageChanged;

    public AppLanguage CurrentLanguage { get; private set; }

    private readonly Dictionary<string, LocalizedEntry> _entries = new Dictionary<string, LocalizedEntry>();
    private const string PrefsLanguageKey = "User_Language";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadTranslations();

        int saved = PlayerPrefs.GetInt(PrefsLanguageKey, (int)defaultLanguage);
        CurrentLanguage = (AppLanguage)saved;
    }

    private void LoadTranslations()
    {
        _entries.Clear();

        TextAsset json = Resources.Load<TextAsset>(resourcesPath);
        if (json == null)
        {
            Debug.LogError($"[LocalizationManager] Nie znaleziono pliku tłumaczeń w " +
                            $"Resources/{resourcesPath}.json");
            return;
        }

        LocalizationData data = JsonUtility.FromJson<LocalizationData>(json.text);
        if (data == null || data.entries == null)
        {
            Debug.LogError("[LocalizationManager] Nie udało się sparsować pliku tłumaczeń.");
            return;
        }

        foreach (var entry in data.entries)
        {
            if (string.IsNullOrEmpty(entry.key))
            {
                Debug.LogWarning("[LocalizationManager] Wpis bez klucza w pliku tłumaczeń.");
                continue;
            }
            if (_entries.ContainsKey(entry.key))
            {
                Debug.LogWarning($"[LocalizationManager] Zduplikowany klucz '{entry.key}' w pliku tłumaczeń - użyto pierwszego wystąpienia.");
                continue;
            }
            _entries[entry.key] = entry;
        }

        Debug.Log($"[LocalizationManager] Wczytano {_entries.Count} tłumaczeń.");
    }

    public string GetText(string key)
    {
        if (string.IsNullOrEmpty(key)) return "";

        if (!_entries.TryGetValue(key, out LocalizedEntry entry))
        {
            Debug.LogWarning($"[LocalizationManager] Brak tłumaczenia dla klucza '{key}'.");
            return $"#{key}#";
        }

        return CurrentLanguage == AppLanguage.Polish ? entry.pl : entry.en;
    }

    public void SetLanguage(AppLanguage lang)
    {
        if (CurrentLanguage == lang) return;

        CurrentLanguage = lang;
        PlayerPrefs.SetInt(PrefsLanguageKey, (int)lang);
        PlayerPrefs.Save();

        OnLanguageChanged?.Invoke();
    }

    public void SetLanguageByIndex(int index)
    {
        SetLanguage(index == 0 ? AppLanguage.Polish : AppLanguage.English);
    }
}