using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class WorkshopMenu : MonoBehaviour
{
    private WorkshopCounter counter;
    private AstralSkillView astralTree;
    private AstralOreProgress astralProgress;
    private PlayerStats stats;
    private Workshop workshop;
    private Action requestClose;
    private RectTransform overlay;
    private GameObject hint;
    private TextMeshProUGUI hintLabel;
    private bool subscribed;

    internal static WorkshopMenu Create(PlayerStats stats, Workshop workshop, Action requestClose)
    {
        var root = new GameObject("WorkshopCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Above the gameplay HUD (100), below the pause canvas (500).
        canvas.sortingOrder = 400;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1200f, 800f);
        scaler.matchWidthOrHeight = 0.35f;

        var menu = root.AddComponent<WorkshopMenu>();
        menu.stats = stats;
        menu.workshop = workshop;
        menu.astralProgress = new AstralOreProgress(stats, menu.CanPurchaseHere);
        menu.requestClose = requestClose;

        var theme = Resources.Load<WorkshopTheme>("WorkshopTheme");
        var hintPanel = Panel("WorkshopHint", root.transform, new Color32(23, 31, 47, 235));
        hintPanel.anchorMin = hintPanel.anchorMax = new Vector2(0.5f, 0.19f);
        hintPanel.sizeDelta = new Vector2(265f, 42f);
        var label = new GameObject("HintText", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(hintPanel, false);
        Fill(label.rectTransform);
        label.font = theme.Font;
        label.fontSize = 21;
        label.color = WorkshopCounter.Gold;
        menu.hintLabel = label;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        menu.hint = hintPanel.gameObject;
        menu.hint.SetActive(false);

        menu.overlay = Panel("Overlay", root.transform, new Color32(7, 11, 20, 218));
        Fill(menu.overlay);
        menu.overlay.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
        var exchange = new OreExchange(stats, workshop, menu.astralProgress);
        menu.counter = new WorkshopCounter(menu.overlay, theme, stats, exchange,
            menu.CanPurchaseHere, menu.OpenTree, requestClose);
        menu.overlay.gameObject.SetActive(false);
        menu.OnRectTransformDimensionsChange();
        return menu;
    }

    private static RectTransform Panel(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void OnRectTransformDimensionsChange() => counter?.Fit(((RectTransform)transform).rect.size);

    internal void SetHintVisible(bool visible, bool graveNearby = false)
    {
        if (visible) hintLabel.text = graveNearby ? "E   Забрать добычу" : "E   Мастерская";
        if (hint != null && hint.activeSelf != visible)
            hint.SetActive(visible);
    }

    internal void Show()
    {
        if (subscribed) return;
        EnsureEventSystem();
        SetHintVisible(false);
        overlay.gameObject.SetActive(true);
        stats.BlockCountsChanged += Refresh;
        stats.CountCoinsUpdate += OnCoinsChanged;
        subscribed = true;
        ShowCounter();
    }

    internal void Hide()
    {
        if (!subscribed) return;
        stats.BlockCountsChanged -= Refresh;
        stats.CountCoinsUpdate -= OnCoinsChanged;
        subscribed = false;
        if (overlay != null) overlay.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        Hide();
        requestClose?.Invoke();
    }

    private void OnCoinsChanged(int value) => Refresh();

    private void Refresh()
    {
        if (astralTree != null && astralTree.isActiveAndEnabled) astralTree.Refresh();
        else counter.Refresh();
    }

    internal bool TryBackFromTree()
    {
        if (!subscribed || astralTree == null || !astralTree.gameObject.activeSelf) return false;
        ShowCounter();
        return true;
    }

    private void ShowCounter()
    {
        if (astralTree != null) astralTree.gameObject.SetActive(false);
        counter.Show();
    }

    private void OpenTree()
    {
        if (!subscribed) return;
        if (astralTree == null)
            astralTree = AstralSkillView.Create(overlay, astralProgress, ShowCounter);
        counter.Hide();
        astralTree.gameObject.SetActive(true);
        astralTree.Refresh();
        astralTree.Focus();
    }

    private bool CanPurchaseHere() => subscribed && workshop != null && workshop.CanInteract(stats);

    private void EnsureEventSystem()
    {
        var events = EventSystem.current;
        if (events == null)
            events = FindAnyObjectByType<EventSystem>();
        if (events == null)
        {
            var fallback = new GameObject("WorkshopEventSystem");
            fallback.transform.SetParent(transform, false);
            events = fallback.AddComponent<EventSystem>();
        }
        if (!events.TryGetComponent<InputSystemUIInputModule>(out var module))
        {
            if (events.TryGetComponent<StandaloneInputModule>(out var legacy))
                legacy.enabled = false;
            module = events.gameObject.AddComponent<InputSystemUIInputModule>();
        }
        module.enabled = true;
    }
}
