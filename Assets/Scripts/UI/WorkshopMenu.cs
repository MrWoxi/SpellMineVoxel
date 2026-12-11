using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class WorkshopMenu : MonoBehaviour
{
    private static readonly Color Ink = new Color32(9, 18, 19, 255);
    private static readonly Color Panel = new Color32(20, 35, 36, 255);
    private static readonly Color Card = new Color32(32, 54, 53, 255);
    private static readonly Color Foreground = new Color32(244, 241, 222, 255);
    private static readonly Color Muted = new Color32(184, 207, 196, 255);
    private static readonly Color Gold = new Color32(246, 200, 105, 255);

    private readonly Dictionary<BlockType, OreRow> oreRows = new();
    private readonly List<SkillRow> skillRows = new();
    private PlayerStats stats;
    private Workshop workshop;
    private UpgradeTree upgrades;
    private Action requestClose;
    private Font font;
    private GameObject overlay;
    private GameObject hint;
    private Text coins;
    private Text emptyOre;
    private bool subscribed;

    internal static WorkshopMenu Create(PlayerStats stats, Workshop workshop, UpgradeTree upgrades, Action requestClose)
    {
        var root = new GameObject("WorkshopCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1200f, 800f);
        scaler.matchWidthOrHeight = 0.35f;

        var menu = root.AddComponent<WorkshopMenu>();
        menu.stats = stats;
        menu.workshop = workshop;
        menu.upgrades = upgrades;
        menu.requestClose = requestClose;
        menu.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        menu.Build(root.GetComponent<RectTransform>());
        return menu;
    }

    internal void SetHintVisible(bool visible)
    {
        if (hint != null && hint.activeSelf != visible)
            hint.SetActive(visible);
    }

    internal void Show()
    {
        if (subscribed)
            return;

        EnsureEventSystem();
        SetHintVisible(false);
        overlay.SetActive(true);
        stats.BlockCountsChanged += Refresh;
        stats.CountCoinsUpdate += OnCoinsChanged;
        upgrades.Changed += Refresh;
        subscribed = true;
        Refresh();
    }

    internal void Hide()
    {
        if (!subscribed)
            return;

        stats.BlockCountsChanged -= Refresh;
        stats.CountCoinsUpdate -= OnCoinsChanged;
        upgrades.Changed -= Refresh;
        subscribed = false;
        if (overlay != null)
            overlay.SetActive(false);
    }

    private void OnDisable()
    {
        Hide();
        requestClose?.Invoke();
    }

    private void OnCoinsChanged(int value) => Refresh();

    private void Refresh()
    {
        coins.text = $"Монеты: {stats.SumCoins}";
        bool hasOre = false;
        foreach (var entry in oreRows)
        {
            int amount = stats.GetBlockCount(entry.Key);
            bool visible = amount > 0;
            entry.Value.Root.SetActive(visible);
            if (!visible)
                continue;

            hasOre = true;
            int price = Workshop.GetUnitPrice(entry.Key);
            entry.Value.Count.text = $"В запасе: {amount}   ·   {price} мон. за ед.";
            entry.Value.ButtonText.text = $"Продать всё\n+{(long)amount * price} мон.";
        }
        emptyOre.gameObject.SetActive(!hasOre);

        foreach (var row in skillRows)
        {
            var state = upgrades.GetPurchaseState(row.Data);
            row.Button.interactable = state == UpgradePurchaseState.Available;
            row.Status.text = state switch
            {
                UpgradePurchaseState.Available => "Доступно",
                UpgradePurchaseState.Owned => "Куплено",
                UpgradePurchaseState.Locked => "Закрыто",
                UpgradePurchaseState.InsufficientResources => "Не хватает ресурсов",
                _ => "Недоступно"
            };
            row.Status.color = state == UpgradePurchaseState.Owned ? Gold : Muted;
        }
    }

    private void Build(RectTransform canvas)
    {
        var hintPanel = Rect("WorkshopHint", canvas);
        hintPanel.anchorMin = hintPanel.anchorMax = new Vector2(0.5f, 0.19f);
        hintPanel.sizeDelta = new Vector2(205f, 42f);
        AddImage(hintPanel, new Color32(9, 18, 19, 225), false);
        var hintText = Label("HintText", hintPanel, "E — мастерская", 17, Gold, FontStyle.Bold);
        hintText.alignment = TextAnchor.MiddleCenter;
        Fill(hintText.rectTransform);
        hint = hintPanel.gameObject;
        hint.SetActive(false);

        var dim = Rect("Overlay", canvas);
        Fill(dim);
        AddImage(dim, new Color32(3, 10, 11, 219));
        overlay = dim.gameObject;
        var content = Rect("Workshop", dim);
        content.anchorMin = new Vector2(0.05f, 0.075f);
        content.anchorMax = new Vector2(0.95f, 0.925f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        AddImage(content, Panel);

        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 21, 22);
        layout.spacing = 16f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var header = Rect("Header", content);
        var headerSize = header.gameObject.AddComponent<LayoutElement>();
        headerSize.preferredHeight = 45f;
        headerSize.flexibleHeight = 0f;
        var headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 16f;
        headerLayout.childControlWidth = headerLayout.childControlHeight = true;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = true;
        var title = Label("Title", header, "Мастерская", 34, Foreground, FontStyle.Bold);
        title.alignment = TextAnchor.MiddleLeft;
        title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        coins = Label("Coins", header, "", 21, Gold, FontStyle.Bold);
        coins.alignment = TextAnchor.MiddleRight;
        coins.gameObject.AddComponent<LayoutElement>().preferredWidth = 178f;
        var close = ActionButton("CloseWorkshop", header, "Закрыть", requestClose, out _);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 112f;

        var separator = Rect("Separator", content);
        AddImage(separator, Card, false);
        separator.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

        var columns = Rect("Columns", content);
        columns.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        var columnLayout = columns.gameObject.AddComponent<HorizontalLayoutGroup>();
        columnLayout.spacing = 14f;
        columnLayout.childControlWidth = columnLayout.childControlHeight = true;
        columnLayout.childForceExpandWidth = false;
        columnLayout.childForceExpandHeight = true;

        var saleList = ScrollColumn("Sale", columns, "Продажа руды", 2f);
        foreach (BlockType type in Workshop.OreTypes)
            BuildOreRow(saleList, type);
        emptyOre = Label("NoOre", saleList, "В рюкзаке пока нет руды для продажи.", 16, Muted);

        var skillsList = ScrollColumn("Skills", columns, "Навыки", 3f);
        foreach (UpgradeData data in upgrades.Definitions)
            BuildSkillRow(skillsList, data);
        if (skillRows.Count == 0)
            Label("NoSkills", skillsList, "Навыки пока недоступны.", 16, Muted);

        overlay.SetActive(false);
    }

    private RectTransform ScrollColumn(string name, RectTransform parent, string title, float widthWeight)
    {
        var column = Rect(name, parent);
        column.gameObject.AddComponent<LayoutElement>().flexibleWidth = widthWeight;
        AddImage(column, Ink);
        var columnLayout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        columnLayout.padding = new RectOffset(13, 13, 12, 12);
        columnLayout.spacing = 11f;
        columnLayout.childControlWidth = columnLayout.childControlHeight = true;
        columnLayout.childForceExpandWidth = true;
        columnLayout.childForceExpandHeight = false;
        Label("Title", column, title, 23, Foreground, FontStyle.Bold);

        var scrollArea = Rect("Scroll", column);
        scrollArea.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        var scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 33f;

        var viewport = Rect("Viewport", scrollArea);
        Fill(viewport);
        viewport.offsetMax = new Vector2(-13f, 0f);
        AddImage(viewport, Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;

        var list = Rect("Rows", viewport);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = Vector2.one;
        list.pivot = new Vector2(0.5f, 1f);
        list.sizeDelta = Vector2.zero;
        AddVerticalLayout(list, 8f);
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = list;

        var track = Rect("Scrollbar", scrollArea);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = Vector2.one;
        track.pivot = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(6f, 0f);
        AddImage(track, Panel);
        var slidingArea = Rect("SlidingArea", track);
        Fill(slidingArea);
        var handle = Rect("Handle", slidingArea);
        Fill(handle);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.targetGraphic = AddImage(handle, Muted);
        scrollbar.handleRect = handle;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return list;
    }

    private void BuildOreRow(RectTransform parent, BlockType type)
    {
        var row = Rect("SellRow_" + type, parent);
        var details = AddRowLayout(row);
        Label("Title", details, ResourceName(type), 18, Foreground, FontStyle.Bold);
        var count = Label("Count", details, "", 15, Muted);
        var button = ActionButton("Sell", row, "Продать всё", () => Sell(type), out Text buttonText);
        var element = button.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = 115f;
        element.preferredHeight = 43f;
        oreRows.Add(type, new OreRow(row.gameObject, count, buttonText));
    }

    private void BuildSkillRow(RectTransform parent, UpgradeData data)
    {
        var row = Rect("SkillRow_" + data.Id, parent);
        var details = AddRowLayout(row);
        Label("Title", details, data.Title, 19, Foreground, FontStyle.Bold);
        Label("Effect", details, data.Description, 16, Muted);
        Label("Price", details, FormatPrice(data), 15, Gold);
        if (data.Prerequisites != null && data.Prerequisites.Length > 0)
        {
            var titles = new List<string>();
            foreach (var requirement in data.Prerequisites)
                if (requirement != null)
                    titles.Add(requirement.Title);
            if (titles.Count > 0)
                Label("Prerequisites", details, $"Требуется: {string.Join(", ", titles)}", 15, Muted);
        }

        var action = Rect("Action", row);
        var actionSize = action.gameObject.AddComponent<LayoutElement>();
        actionSize.preferredWidth = 120f;
        actionSize.flexibleWidth = 0f;
        AddVerticalLayout(action, 5f).childAlignment = TextAnchor.MiddleCenter;
        var button = ActionButton("Buy", action, "Купить", () => Purchase(data), out _);
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        var status = Label("Status", action, "", 14, Muted);
        status.alignment = TextAnchor.MiddleCenter;
        skillRows.Add(new SkillRow(data, button, status));
    }

    private RectTransform AddRowLayout(RectTransform row)
    {
        AddImage(row, Card);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 9, 9);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var details = Rect("Details", row);
        var sizing = details.gameObject.AddComponent<LayoutElement>();
        sizing.minWidth = 0f;
        sizing.preferredWidth = 0f;
        sizing.flexibleWidth = 1f;
        AddVerticalLayout(details, 3f);
        return details;
    }

    private void Sell(BlockType type)
    {
        if (subscribed && workshop != null && workshop.CanInteract(stats))
            workshop.TrySell(stats, type, stats.GetBlockCount(type));
    }

    private void Purchase(UpgradeData data)
    {
        if (subscribed && workshop != null && workshop.CanInteract(stats))
            upgrades.TryPurchase(data);
    }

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

    private static string FormatPrice(UpgradeData data)
    {
        var costs = new List<string>();
        if (data.CoinCost > 0)
            costs.Add($"{data.CoinCost} мон.");
        if (data.Resources != null)
            foreach (var resource in data.Resources)
                costs.Add($"{ResourceName(resource.Type)} ×{resource.Amount}");
        return costs.Count == 0 ? "Бесплатно" : string.Join("  +  ", costs);
    }

    private static string ResourceName(BlockType type) => type switch
    {
        BlockType.Grass => "Трава",
        BlockType.Stone => "Камень",
        BlockType.Snow => "Снег",
        BlockType.Leaves => "Листва",
        BlockType.Wood => "Дерево",
        BlockType.Bedrock => "Коренная порода",
        BlockType.Ground => "Земля",
        BlockType.Coal => "Уголь",
        BlockType.Copper => "Медь",
        BlockType.Tin => "Олово",
        BlockType.Iron => "Железо",
        BlockType.Silver => "Серебро",
        BlockType.Gold => "Золото",
        BlockType.Mithril => "Мифрил",
        BlockType.Orichalcum => "Орихалк",
        BlockType.Adamantine => "Адамантин",
        BlockType.Chlorophyte => "Хлорофит",
        BlockType.Demonite => "Демонит",
        BlockType.Luminite => "Люминит",
        _ => type.ToString()
    };

    private static RectTransform Rect(string name, Transform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image AddImage(RectTransform rect, Color color, bool raycast = true)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static VerticalLayoutGroup AddVerticalLayout(RectTransform rect, float spacing)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    private Text Label(string name, Transform parent, string value, int size, Color color, FontStyle style = FontStyle.Normal)
    {
        var label = Rect(name, parent).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.fontStyle = style;
        label.supportRichText = false;
        label.text = value;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private Button ActionButton(string name, RectTransform parent, string caption, Action clicked, out Text label)
    {
        var rect = Rect(name, parent);
        var image = AddImage(rect, Color.white);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color32(65, 103, 91, 255);
        colors.highlightedColor = new Color32(91, 139, 120, 255);
        colors.pressedColor = new Color32(40, 74, 65, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color32(49, 64, 62, 255);
        button.colors = colors;
        button.onClick.AddListener(() => clicked());
        label = Label("Caption", rect, caption, 16, Foreground, FontStyle.Bold);
        Fill(label.rectTransform);
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private sealed class OreRow
    {
        internal readonly GameObject Root;
        internal readonly Text Count;
        internal readonly Text ButtonText;

        internal OreRow(GameObject root, Text count, Text buttonText)
        {
            Root = root;
            Count = count;
            ButtonText = buttonText;
        }
    }

    private sealed class SkillRow
    {
        internal readonly UpgradeData Data;
        internal readonly Button Button;
        internal readonly Text Status;

        internal SkillRow(UpgradeData data, Button button, Text status)
        {
            Data = data;
            Button = button;
            Status = status;
        }
    }
}
