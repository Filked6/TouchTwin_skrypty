using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class LocalizedDynamicText : MonoBehaviour
{
    private TMP_Text _text;
    private string _currentKey;
    private object[] _currentArgs;
    private bool _useFormat;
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

    public void SetKey(string key)
    {
        _currentKey = key;
        _useFormat = false;
        _currentArgs = null;
        Refresh();
    }

    public void SetKeyFormatted(string key, params object[] args)
    {
        _currentKey = key;
        _useFormat = true;
        _currentArgs = args;
        Refresh();
    }

    public void SetRawText(string raw)
    {
        _currentKey = null;
        if (_text != null) _text.text = raw;
    }

    public void ClearText()
    {
        _currentKey = null;
        _useFormat = false;
        _currentArgs = null;
        if (_text != null) _text.text = "";
    }

    private void Refresh()
    {
        if (LocalizationManager.Instance == null || _text == null || string.IsNullOrEmpty(_currentKey)) return;

        string template = LocalizationManager.Instance.GetText(_currentKey);
        _text.text = _useFormat ? string.Format(template, _currentArgs) : template;
    }
}