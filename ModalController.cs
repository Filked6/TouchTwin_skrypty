using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ModalController : MonoBehaviour
{
    [Header("Blokada wejścia gry")]
    public bool blockGameInput = true;

    [Header("Pełnoekranowa szyba (raycast blocker)")]
    public bool createFullscreenBlocker = true;

    public Color blockerColor = new Color(0f, 0f, 0f, 0f);

    [Header("Dodatkowe (opcjonalne) elementy do wyłączenia")]
    public List<CanvasGroup> extraCanvasGroupsToBlock = new List<CanvasGroup>();

    private GameObject _blockerObject;
    private readonly List<CanvasGroup> _groupsWeDisabled = new List<CanvasGroup>();
    private bool _isCounted = false;

    void OnEnable()
    {
        if (blockGameInput)
        {
            UIModalState.Push();
            _isCounted = true;
        }

        ShowBlocker(true);
        DisableExtraGroups(true);
    }

    void OnDisable()
    {
        if (_isCounted)
        {
            UIModalState.Pop();
            _isCounted = false;
        }

        ShowBlocker(false);
        DisableExtraGroups(false);
    }

    public void Open() => gameObject.SetActive(true);
    public void Close() => gameObject.SetActive(false);
    public void Toggle() => gameObject.SetActive(!gameObject.activeSelf);

    private void ShowBlocker(bool show)
    {
        if (!createFullscreenBlocker) return;

        if (show)
        {
            if (_blockerObject == null)
                CreateBlocker();
            if (_blockerObject != null)
                _blockerObject.SetActive(true);

            RaiseToTop();
        }
        else
        {
            if (_blockerObject != null)
                _blockerObject.SetActive(false);
        }
    }

    private void RaiseToTop()
    {
        if (_blockerObject != null)
            _blockerObject.transform.SetAsLastSibling();
        transform.SetAsLastSibling();                    
    }

    private void CreateBlocker()
    {
        Transform parent = transform.parent;
        if (parent == null)
        {
            return;
        }

        _blockerObject = new GameObject($"__ModalBlocker_{name}", typeof(RectTransform), typeof(Image));
        _blockerObject.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)_blockerObject.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = _blockerObject.GetComponent<Image>();
        img.color = blockerColor;
        img.raycastTarget = true;
    }

    private void DisableExtraGroups(bool disable)
    {
        if (disable)
        {
            _groupsWeDisabled.Clear();
            foreach (var g in extraCanvasGroupsToBlock)
            {
                if (g == null) continue;
                if (!g.blocksRaycasts && !g.interactable) continue;
                g.interactable = false;
                g.blocksRaycasts = false;
                _groupsWeDisabled.Add(g);
            }
        }
        else
        {
            foreach (var g in _groupsWeDisabled)
            {
                if (g == null) continue;
                g.interactable = true;
                g.blocksRaycasts = true;
            }
            _groupsWeDisabled.Clear();
        }
    }
}