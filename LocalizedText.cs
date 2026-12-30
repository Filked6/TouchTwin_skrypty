using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    public string key;

    private TMP_Text _text;
    private bool _subscribed;

    void Awake()
    {
        _text = GetComponent<TMP_Text>();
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
        if (LocalizationManager.Instance == null || _text == null) return;
        _text.text = LocalizationManager.Instance.GetText(key);
    }
}