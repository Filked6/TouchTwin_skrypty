using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Dropdown))]
public class LocalizedDropdown : MonoBehaviour
{
    public string[] optionKeys;
    private TMP_Dropdown _dropdown;
    private bool _subscribed;

    void Awake()
    {
        _dropdown = GetComponent<TMP_Dropdown>();
    }

    void OnEnable()
    {
        TrySubscribe();
    }

    void Start()
    {
        TrySubscribe();
    }

    private void TrySubscribe()
    {
        if (_subscribed || LocalizationManager.Instance == null) return;
        LocalizationManager.Instance.OnLanguageChanged += Refresh;
        _subscribed = true;
        Refresh();
    }

    void OnDisable()
    {
        if (!_subscribed) return;
        if (LocalizationManager.Instance != null)
            LocalizationManager.Instance.OnLanguageChanged -= Refresh;
        _subscribed = false;
    }

    private void Refresh()
    {
        if (LocalizationManager.Instance == null || _dropdown == null || optionKeys == null) return;

        for (int i = 0; i < optionKeys.Length && i < _dropdown.options.Count; i++)
        {
            if (string.IsNullOrEmpty(optionKeys[i])) continue;
            _dropdown.options[i].text = LocalizationManager.Instance.GetText(optionKeys[i]);
        }

        _dropdown.RefreshShownValue();
    }
}