using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Slider))]
public class SliderValueLabel : MonoBehaviour
{
    [Header("Teksty")]
    public TMP_Text currentValueText;
    public TMP_Text minValueText;
    public TMP_Text maxValueText;

    [Header("Format")]
    public string valueFormat = "F0";
    public string minMaxFormat = "F0";

    [Header("Śledzenie uchwytu")]
    public float edgeInset = 10f;
    public float verticalOffset = 0f;
    private Slider _slider;
    private RectTransform _sliderRect;
    private float _baseY;

    // Pobiera referencje do slidera i jego pozycję
    void Awake()
    {
        _slider = GetComponent<Slider>();
        _sliderRect = GetComponent<RectTransform>();
    }

    // Wypełnia początkowe wartości tekstów i ustawia listener dla zmiany wartości slidera
    void Start()
    {
        if (minValueText != null) minValueText.text = _slider.minValue.ToString(minMaxFormat);
        if (maxValueText != null) maxValueText.text = _slider.maxValue.ToString(minMaxFormat);

        UpdateCurrentValueText(_slider.value);
        _slider.onValueChanged.AddListener(UpdateCurrentValueText);

        if (currentValueText != null)
            _baseY = currentValueText.rectTransform.anchoredPosition.y;

        UpdateHandlePosition();
    }

    // Aktualizuje tekst wyświetlający aktualną wartość slidera
    private void UpdateCurrentValueText(float v)
    {
        if (currentValueText != null)
            currentValueText.text = v.ToString(valueFormat);
    }

    // Wywołuje aktualizację pozycji uchwytu slidera w każdej klatce
    void LateUpdate()
    {
        UpdateHandlePosition();
    }

    private void UpdateHandlePosition()
    {
        if (currentValueText == null || _slider == null || _sliderRect == null) return;

        if (currentValueText.rectTransform.parent != _sliderRect) return;

        float t = _slider.normalizedValue; 

        float halfWidth = (_sliderRect.rect.width * 0.5f) - edgeInset;
        float localX = Mathf.Lerp(-halfWidth, halfWidth, t);

        Vector2 pos = currentValueText.rectTransform.anchoredPosition;
        pos.x = localX;
        pos.y = _baseY + verticalOffset;
        currentValueText.rectTransform.anchoredPosition = pos;
    }

    void OnDestroy()
    {
        if (_slider != null) _slider.onValueChanged.RemoveListener(UpdateCurrentValueText);
    }
}