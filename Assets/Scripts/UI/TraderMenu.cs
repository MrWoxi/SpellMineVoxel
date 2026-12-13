using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class TraderMenu : MonoBehaviour
{
    private TradingView trading;
    private AstralSkillView astralTree;
    private AstralOreProgress astralProgress;
    private PlayerStats stats;
    private Func<bool> canTrade;
    private Action requestClose;
    private RectTransform overlay;
    private GameObject hint;
    private bool subscribed;

    internal static TraderMenu Create(PlayerStats stats, Func<bool> canTrade, Action requestClose)
    {
        // Above the gameplay HUD, below the pause canvas.
        var root = UIFactory.CreateOverlayCanvas("WorkshopCanvas", 400, new Vector2(1200f, 800f),
            CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, receivesInput: true, matchWidthOrHeight: 0.35f);

        var menu = root.AddComponent<TraderMenu>();
        menu.stats = stats;
        menu.canTrade = canTrade;
        menu.astralProgress = new AstralOreProgress(stats, menu.CanPurchaseHere);
        menu.requestClose = requestClose;

        var theme = Resources.Load<TraderTheme>("WorkshopTheme");
        var hintPanel = UIFactory.CreateRect("WorkshopHint", root.transform);
        UIFactory.AddImage(hintPanel, new Color32(23, 31, 47, 235));
        hintPanel.anchorMin = hintPanel.anchorMax = new Vector2(0.5f, 0.19f);
        hintPanel.sizeDelta = new Vector2(245f, 42f);
        var labelRect = UIFactory.CreateRect("HintText", hintPanel);
        UIFactory.Stretch(labelRect);
        var label = UIFactory.AddText(labelRect, theme.Font, 21, TradingView.Gold, TextAlignmentOptions.Center);
        label.text = "E   Поговорить с гоблином";
        menu.hint = hintPanel.gameObject;
        menu.hint.SetActive(false);

        menu.overlay = UIFactory.CreateRect("Overlay", root.transform);
        UIFactory.AddImage(menu.overlay, new Color32(7, 11, 20, 218), raycastTarget: true);
        UIFactory.Stretch(menu.overlay);
        var exchange = new OreExchange(stats, menu.CanPurchaseHere, menu.astralProgress);
        menu.trading = new TradingView(menu.overlay, theme, stats, exchange,
            menu.CanPurchaseHere, menu.OpenTree, requestClose);
        menu.overlay.gameObject.SetActive(false);
        menu.OnRectTransformDimensionsChange();
        return menu;
    }

    private void OnRectTransformDimensionsChange() => trading?.Fit(((RectTransform)transform).rect.size);

    internal void SetHintVisible(bool visible)
    {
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
        stats.CoinsChanged += OnCoinsChanged;
        subscribed = true;
        ShowTrading();
    }

    internal void Hide()
    {
        if (!subscribed) return;
        stats.BlockCountsChanged -= Refresh;
        stats.CoinsChanged -= OnCoinsChanged;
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
        else trading.Refresh();
    }

    internal bool TryBackFromTree()
    {
        if (!subscribed || astralTree == null || !astralTree.gameObject.activeSelf) return false;
        ShowTrading();
        return true;
    }

    private void ShowTrading()
    {
        if (astralTree != null) astralTree.gameObject.SetActive(false);
        trading.Show();
    }

    private void OpenTree()
    {
        if (!subscribed) return;
        if (astralTree == null)
            astralTree = AstralSkillView.Create(overlay, astralProgress, ShowTrading);
        trading.Hide();
        astralTree.gameObject.SetActive(true);
        astralTree.Refresh();
        astralTree.Focus();
    }

    private bool CanPurchaseHere() => subscribed && canTrade();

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
