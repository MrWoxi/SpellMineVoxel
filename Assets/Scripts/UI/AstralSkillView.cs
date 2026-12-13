using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Workshop skill-tree presentation. Purchase rules and ranks belong to AstralOreProgress.
internal sealed class AstralSkillView : MonoBehaviour
{
    private const float Width = 1440, Height = 900;
    private const string Art = "MiningAstral/";
    private const int MaterialSlots = 4;
    private const float PriceRowHeight = 19f;
    private static readonly Color Night = new Color32(46, 34, 47, 255);
    private static readonly Color Sheet = new Color32(62, 53, 70, 255);
    private static readonly Color Ink = new Color32(39, 31, 42, 255);
    private static readonly Color Paper = new Color32(253, 203, 176, 255);
    private static readonly Color Body = new Color32(199, 220, 208, 255);
    private static readonly Color Muted = new Color32(155, 171, 178, 255);
    private static readonly Color Gold = new Color32(251, 185, 84, 255);
    private static readonly Color UpgradeReady = new Color32(108, 255, 202, 255);
    private static readonly Color Edge = new Color32(98, 85, 101, 255);
    private static readonly Color Rust = new Color32(230, 144, 78, 255);
    private static readonly Color Shortage = new Color32(255, 163, 156, 255);
    private static readonly Vector2 TopLeft = new Vector2(0, 1);
    private static readonly string[] CaptionOnTwoLines =
        { "speed", "burst", "flight", "regen", "recovery", "walk" };

    private sealed class Node
    {
        public UnityEngine.UI.Button Button;
        public TMP_Text Caption, Rank, UpgradeMark;
        public RawImage UpgradeGlow, Rim, Face, Icon;
        public UnityEngine.UI.Image RankTag;
        public bool Locked;
        public RawImage[] Dots;
        public readonly List<UnityEngine.UI.Image> Thread = new();
    }

    private AstralSkillCatalog.Skill[] skills;
    private Texture2D[] icons;
    private Node[] nodes;
    private AstralOreProgress progress;
    private int selected, hover = -1;
    private bool[] path;
    private RectTransform root, stage, inspector, inventory;
    private CanvasGroup fade;
    private TMP_FontAsset font;
    private Texture2D stamp, dotOn, dotOff;
    private RawImage seal;
    private TMP_Text points, studied, branch, status, title, type, description, rank, raiseText, requirement;
    private TMP_Text coinCost, coinStock, inventoryButtonText, inventoryCoins;
    private readonly Dictionary<BlockType, TMP_Text> inventoryAmounts = new();
    private UnityEngine.UI.Button raise, back, inventoryButton;
    private RectTransform rankGroup, rows, recipe, coinRow;
    private bool inventoryOpen;
    private readonly RawImage[] detailDots = new RawImage[20];
    private readonly TMP_Text[] rowNames = new TMP_Text[9], rowValues = new TMP_Text[9];
    private readonly TMP_Text[] oreNames = new TMP_Text[MaterialSlots];
    private readonly TMP_Text[] oreCosts = new TMP_Text[MaterialSlots], oreStock = new TMP_Text[MaterialSlots];
    private readonly RectTransform[] oreRows = new RectTransform[MaterialSlots];

    internal static AstralSkillView Create(RectTransform parent, AstralOreProgress progress, Action back)
    {
        RectTransform root = Rect("AstralSkillTree", parent);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        var view = root.gameObject.AddComponent<AstralSkillView>();
        view.root = root;
        view.progress = progress;
        view.Build(back);
        return view;
    }

    internal void Focus()
    {
        if (nodes?.Length > 0) EventSystem.current?.SetSelectedGameObject(nodes[selected].Button.gameObject);
    }

    internal void Refresh()
    {
        if (raise != null) Render();
    }

    private void OnEnable()
    {
        if (fade == null) return;
        fade.alpha = 0f;
        PaintRoute();
    }

    private void OnDisable() => hover = -1;

    private void OnRectTransformDimensionsChange()
    {
        if (stage == null || root == null) return;
        float scale = Mathf.Min(root.rect.width / Width, root.rect.height / Height);
        stage.localScale = Vector3.one * Mathf.Max(.001f, scale);
    }

    private void Update()
    {
        if (fade != null && fade.alpha < 1f)
            fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, Time.unscaledDeltaTime / .17f);
    }

    private void OnDestroy()
    {
        if (dotOn != null) Destroy(dotOn);
        if (dotOff != null) Destroy(dotOff);
    }

    private void Build(Action goBack)
    {
        skills = AstralSkillCatalog.Skills;
        path = new bool[skills.Length];
        nodes = new Node[skills.Length];
        icons = new Texture2D[skills.Length];
        for (int i = 0; i < skills.Length; i++)
            icons[i] = Resources.Load<Texture2D>(Art + (i == 0 ? "Core" : skills[i].Icon));
        stamp = Resources.Load<Texture2D>(Art + "Stamp");
        dotOn = MakeDot(true);
        dotOff = MakeDot(false);
        font = Resources.Load<MiningTreeTheme>("MiningTreeTheme")?.Font ?? TMP_Settings.defaultFontAsset;

        fade = gameObject.AddComponent<CanvasGroup>();
        Paint(root, Night);
        stage = Rect("ReferenceLayout", root);
        stage.anchorMin = stage.anchorMax = stage.pivot = Vector2.one * .5f;
        stage.anchoredPosition = Vector2.zero;
        stage.sizeDelta = new Vector2(Width, Height);
        OnRectTransformDimensionsChange();

        Artwork(stage, "Emblem", icons[0], 56, 27, 49, 49, Color.white);
        Text(stage, "Brand", "SPELLMINEVOXEL", 122, 11, 330, 25, 14f, Gold, tracking: 3f);
        Text(stage, "Title", "Древо навыков", 119, 31, 620, 66, 57, Paper);
        points = Text(stage, "TotalLevels", "", 1017, 22, 185, 39, 31, Gold);
        Text(stage, "TotalLevelsLabel", "ИЗУЧЕНО УРОВНЕЙ", 1017, 60, 184, 20, 13, Muted, tracking: 2);
        Paint(At(stage, "HeaderSeparator", 1215, 28, 1, 50), Edge);
        studied = Text(stage, "TotalSkills", "", 1236, 22, 150, 39, 31, Body);
        Text(stage, "TotalSkillsLabel", "ИЗУЧЕНО НАВЫКОВ", 1236, 60, 155, 20, 13, Muted, tracking: 2);

        Panel(At(stage, "MapFrame", 56, 104, 948, 732));
        RectTransform map = At(stage, "Map", 92, 105, 960, 800);
        map.localScale = Vector3.one * .9125f;
        Artwork(map, "MapPlate", Resources.Load<Texture2D>(Art + "MapPlate"), 0, 0, 960, 800, Color.white);
        MapLabel(map, "ВЗРЫВ", 480, 28, "Взрыв");
        MapLabel(map, "ДОБЫЧА", 882, 395, "Добыча");
        MapLabel(map, "МАГ И ДВИЖЕНИЕ", 480, 777, "Маг и движение");
        MapLabel(map, "СНАРЯДЫ", 89, 395, "Снаряды");
        var lines = Rect("Routes", map);
        var tiles = Rect("Nodes", map);
        Place(lines, 0, 0, 960, 800);
        Place(tiles, 0, 0, 960, 800);
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = new Node();
            if (i > 0) BuildThread(lines, i);
            BuildNode(tiles, i);
        }

        BuildInspector();
        BuildInventory();
        back = ActionButton(stage, "Back", "Назад", 56, 851, 110, 34, goBack);
        inventoryButton = ActionButton(stage, "ToggleInventory", "Запасы материалов", 1041, 851, 343, 34,
            () => ShowInventory(!inventoryOpen));
        inventoryButtonText = inventoryButton.GetComponentInChildren<TMP_Text>();
        Render();
    }

    private void MapLabel(RectTransform map, string label, float x, float y, string school)
        => Text(map, "BranchLabel", label, x - 144, y - 15, 288, 23, 16, BranchColor(school),
            TextAlignmentOptions.Center, tracking: 3.1f);

    private void BuildNode(RectTransform map, int index)
    {
        AstralSkillCatalog.Skill skill = skills[index];
        Node view = nodes[index];
        float radius = Radius(index);
        float side = radius * 2;
        RectTransform tile = At(map, skill.Id, skill.X - radius, skill.Y - radius, side, side);
        // The narrow rank tag and decorative items are not raycast targets.
        var hit = Paint(tile, Color.clear);
        hit.raycastTarget = true;
        // Keep the mint contour visible outside the gold focus ring and clear of the rank dots.
        view.UpgradeGlow = Artwork(tile, "UpgradeGlow", stamp, -7, -8, side + 14, side + 14, UpgradeReady);
        view.Rim = Artwork(tile, "Outline", stamp, -4, -4, side + 8, side + 8, Edge);
        Artwork(tile, "StampShadow", stamp, -1, -1, side + 2, side + 2, Ink);
        view.Face = Artwork(tile, "Stamp", stamp, 1.5f, 1.5f, side - 3, side - 3, Swatch(skill.Branch));
        float iconSide = index == 0 ? 48 : Mathf.Round(radius * 1.52f);
        view.Icon = Artwork(tile, "Icon", icons[index], radius - iconSide / 2, radius - iconSide / 2 - 1.4f, iconSide, iconSide, Color.white);
        float spacing = Mathf.Min(8.5f, 74f / Mathf.Max(1, skill.Max - 1));
        float dot = skill.Max > 15 ? 3.4f : skill.Max > 10 ? 4.2f : 5.6f;
        view.Dots = new RawImage[skill.Max];
        for (int i = 0; i < skill.Max; i++)
        {
            float x = radius + (i - (skill.Max - 1) * .5f) * spacing;
            view.Dots[i] = Artwork(tile, "LevelPip", dotOff,
                x - dot * .5f, side + 6 - dot * .5f, dot, dot, Body);
        }
        float rankX = side + 3;
        float rankY = index == 0 ? 9 : radius - 4;
        view.RankTag = Paint(At(tile, "RankTag", rankX, rankY, 21, 17), Gold);
        view.Rank = Text(tile, "RankValue", "0", rankX, rankY, 21, 16, 15, Ink, TextAlignmentOptions.Center);
        view.UpgradeMark = Text(tile, "UpgradeMark", "+", rankX + 18, rankY, 12, 16, 17, Ink, TextAlignmentOptions.Center);
        bool split = Array.IndexOf(CaptionOnTwoLines, skill.Id) >= 0;
        string caption = split ? skill.Name.Replace(' ', '\n') : skill.Name;
        view.Caption = Text(tile, "Caption", caption, radius - 88, side + 14, 176, split ? 41 : 23, 17, Body,
            split ? TextAlignmentOptions.Top : TextAlignmentOptions.Center);
        view.Button = tile.gameObject.AddComponent<UnityEngine.UI.Button>();
        view.Button.targetGraphic = hit;
        view.Button.transition = Selectable.Transition.None;
        view.Button.onClick.AddListener(() => Select(index));
        var trigger = tile.gameObject.AddComponent<EventTrigger>();
        Event(trigger, EventTriggerType.PointerEnter, () => { hover = index; PaintRoute(); });
        Event(trigger, EventTriggerType.PointerExit, () => { if (hover == index) hover = -1; PaintRoute(); });
        Event(trigger, EventTriggerType.Select, PaintRoute);
        Event(trigger, EventTriggerType.Deselect, () => PaintRoute(ignoreFocus: true));
    }

    private void BuildThread(RectTransform lines, int index)
    {
        AstralSkillCatalog.Skill to = skills[index], from = skills[to.Parent];
        var delta = new Vector2(to.X - from.X, to.Y - from.Y);
        Vector2 direction = delta.normalized;
        float a = Radius(to.Parent) * (direction.y > .55f ? 1.36f : .85f);
        if (to.Parent == 0 && direction.y > .55f)
            a = Radius(0) + 35f;
        float b = Radius(index) * (direction.y < -.55f ? 1.36f : .85f);
        Vector2 start = new Vector2(from.X, from.Y) + direction * a;
        Vector2 end = new Vector2(to.X, to.Y) - direction * b;
        float bend = Mathf.Min(14f, delta.magnitude * .105f);
        Vector2 control = new Vector2((from.X + to.X) * .5f + Math.Sign(delta.y) * bend,
            (from.Y + to.Y) * .5f - Math.Sign(delta.x) * bend);
        int count = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(start, end) / 8.5f));
        for (int i = 0; i < count; i++)
        {
            Vector2 first = Curve(start, control, end, (i + .05f) / count);
            Vector2 last = Curve(start, control, end, (i + .57f) / count);
            Vector2 step = last - first;
            var line = At(lines, "Link", first.x, first.y, step.magnitude, 1.25f);
            line.pivot = new Vector2(0, .5f);
            line.anchoredPosition = new Vector2(first.x, -first.y);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-step.y, step.x) * Mathf.Rad2Deg);
            nodes[index].Thread.Add(Paint(line, WithAlpha(Body, .67f)));
        }
    }

    private void BuildInspector()
    {
        inspector = At(stage, "Inspector", 1041, 104, 343, 489);
        Panel(inspector);
        Paint(At(inspector, "GoldTop", 0, 0, 343, 3), Rust);
        branch = Text(inspector, "Branch", "", 24, 17, 211, 31, 13, Gold, tracking: 2f);
        status = Text(inspector, "State", "", 230, 17, 89, 31, 14, Body, TextAlignmentOptions.Right);
        status.enableAutoSizing = true;
        status.fontSizeMin = 11;
        status.fontSizeMax = 14;
        Paint(At(inspector, "BranchDivider", 24, 56, 295, 1), Edge);
        seal = Artwork(inspector, "SelectedIcon", null, 24, 76, 48, 48, Color.white);
        title = Text(inspector, "SkillName", "", 84, 74, 235, 32, 27, Paper);
        title.enableAutoSizing = true;
        title.fontSizeMin = 17;
        title.fontSizeMax = 27;
        type = Text(inspector, "SkillType", "", 84, 107, 235, 22, 15, Muted);
        description = Text(inspector, "Description", "", 24, 145, 295, 95, 18, Body, TextAlignmentOptions.TopLeft);
        description.textWrappingMode = TextWrappingModes.Normal;

        rows = At(inspector, "Values", 24, 218, 295, 175);
        for (int i = 0; i < rowNames.Length; i++)
        {
            float y = i * 22;
            rowNames[i] = Text(rows, "RowLabel", "", 0, y, 157, 21, 14, Muted);
            rowValues[i] = Text(rows, "RowValue", "", 143, y, 152, 21, 14, i == 1 ? Gold : Body, TextAlignmentOptions.Right);
        }

        rankGroup = At(inspector, "RankAndActions", 24, 348, 295, 260);
        Paint(At(rankGroup, "RankDivider", 0, 0, 295, 1), Edge);
        Text(rankGroup, "RankLabel", "УРОВЕНЬ НАВЫКА", 0, 11, 190, 31, 13, Muted, tracking: 2f);
        rank = Text(rankGroup, "Rank", "", 196, 10, 99, 31, 19, Paper, TextAlignmentOptions.Right);
        for (int i = 0; i < detailDots.Length; i++)
            detailDots[i] = Artwork(rankGroup, "RankPip", dotOff, i * 13.4f, 44, 9.5f, 9.5f, Muted);
        recipe = At(rankGroup, "Recipe", 0, 61, 295, 134);
        Text(recipe, "Resource", "Ресурс", 0, 0, 125, 19, 13, Muted);
        Text(recipe, "Needed", "Нужно", 132, 0, 65, 19, 13, Muted, TextAlignmentOptions.Right);
        Text(recipe, "Owned", "В запасе", 214, 0, 81, 19, 13, Muted, TextAlignmentOptions.Right);
        Paint(At(recipe, "Divider", 0, 19, 295, 1), Edge);
        coinRow = At(recipe, "Coins", 0, 20, 295, PriceRowHeight);
        Text(coinRow, "CoinName", "Монеты", 0, 0, 128, PriceRowHeight, 16, Gold);
        coinCost = Text(coinRow, "CoinPrice", "", 132, 0, 65, PriceRowHeight, 16, Gold, TextAlignmentOptions.Right);
        coinStock = Text(coinRow, "CoinStock", "", 214, 0, 81, PriceRowHeight, 16, Body, TextAlignmentOptions.Right);
        for (int i = 0; i < MaterialSlots; i++)
        {
            RectTransform price = oreRows[i] = At(recipe, "Material", 0, 0, 295, PriceRowHeight);
            oreNames[i] = Text(price, "OreName", "", 0, 0, 128, PriceRowHeight, 16, Body);
            oreCosts[i] = Text(price, "OrePrice", "", 132, 0, 65, PriceRowHeight, 16, Gold, TextAlignmentOptions.Right);
            oreStock[i] = Text(price, "OreStock", "", 214, 0, 81, PriceRowHeight, 16, Body, TextAlignmentOptions.Right);
            oreStock[i].enableAutoSizing = true;
            oreStock[i].fontSizeMin = 12;
            oreStock[i].fontSizeMax = 16;
        }
        requirement = Text(rankGroup, "Requirement", "", 0, 106, 295, 29, 15, Muted);
        requirement.enableAutoSizing = true;
        requirement.fontSizeMin = 12;
        requirement.fontSizeMax = 15;
        raise = ActionButton(rankGroup, "IncreaseLevel", "Изучить", 0, 138, 295, 43, Purchase, true);
        raiseText = raise.GetComponentInChildren<TMP_Text>();
    }

    private void BuildInventory()
    {
        inventory = At(stage, "OreInventory", 1041, 104, 343, 475);
        Panel(inventory);
        Paint(At(inventory, "GoldTop", 0, 0, 343, 3), Rust);
        Text(inventory, "InventoryTitle", "Запасы материалов", 24, 18, 295, 37, 28, Paper);
        inventoryCoins = Text(inventory, "InventoryCoins", "", 24, 57, 295, 25, 16, Gold);
        Paint(At(inventory, "Divider", 24, 91, 295, 1), Edge);
        AddInventoryRow(BlockType.Stone);
        foreach (var ore in Workshop.OreTypes)
            AddInventoryRow(ore);
        inventory.gameObject.SetActive(false);
    }

    private void AddInventoryRow(BlockType material)
    {
        float y = 100 + 27 * inventoryAmounts.Count;
        Paint(At(inventory, $"{material}Swatch", 22, y + 4, 18, 18), Color.white).sprite = BlockIcons.Get(material);
        Text(inventory, $"{material}Name", AstralOreProgress.OreName(material), 46, y, 177, 26, 17, Body);
        inventoryAmounts.Add(material,
            Text(inventory, $"{material}Count", "", 232, y, 87, 26, 17, Paper, TextAlignmentOptions.Right));
    }

    private void ShowInventory(bool show)
    {
        inventoryOpen = show;
        inventory.gameObject.SetActive(show);
        inspector.gameObject.SetActive(!show);
        inventoryButtonText.text = show ? "К навыку" : "Запасы материалов";
        Render();
    }

    private void Select(int index)
    {
        selected = index;
        if (inventoryOpen) ShowInventory(false);
        else Render();
    }

    private void Purchase()
    {
        progress.TryPurchase(selected);
        Refresh();
    }

    private void Render()
    {
        int total = 0, learned = 0;
        for (int i = 0; i < skills.Length; i++)
        {
            int learnedRank = progress.Rank(i);
            total += learnedRank;
            if (learnedRank > 0) learned++;
            var n = nodes[i];
            var state = progress.GetOffer(i).State;
            n.Locked = state == AstralOreProgress.State.Locked;
            bool ready = state == AstralOreProgress.State.Available;
            n.UpgradeGlow.enabled = ready;
            n.UpgradeMark.enabled = ready;
            n.Rank.text = n.Locked ? "-" : learnedRank.ToString();
            n.Rank.color = n.Locked ? Body : Ink;
            n.RankTag.color = ready ? UpgradeReady : n.Locked ? Edge : Gold;
            n.RankTag.rectTransform.sizeDelta = new Vector2(ready ? 32 : 21, 17);
            n.Icon.color = n.Locked ? new Color(.53f, .53f, .57f, .82f) : Color.white;
            n.Face.color = n.Locked ? Color.Lerp(Swatch(skills[i].Branch), Ink, .72f) : Swatch(skills[i].Branch);
            for (int j = 0; j < n.Dots.Length; j++)
            {
                n.Dots[j].texture = j < learnedRank ? dotOn : dotOff;
                n.Dots[j].color = j < learnedRank ? Gold : n.Locked ? WithAlpha(Muted, .45f) : Body;
            }
        }
        points.text = total.ToString();
        studied.text = $"{learned} / {skills.Length}";
        inventoryCoins.text = $"Монеты: {progress.OwnedCoins}";
        foreach (var material in inventoryAmounts)
        {
            int amount = progress.OwnedOre(material.Key);
            material.Value.text = amount.ToString();
            material.Value.color = amount > 0 ? Paper : Muted;
        }
        RenderSelection();
        PaintRoute();
        WireNavigation();
        if (!raise.interactable && EventSystem.current?.currentSelectedGameObject == raise.gameObject)
            Focus();
    }

    private void RenderSelection()
    {
        var active = skills[selected];
        int current = progress.Rank(selected);
        var offer = progress.GetOffer(selected);
        bool isMiningLevel = selected == 0;
        seal.texture = icons[selected];
        seal.enabled = seal.texture != null;
        branch.text = active.Branch.ToUpperInvariant();
        status.text = offer.State switch
        {
            AstralOreProgress.State.Locked => "Закрыт",
            AstralOreProgress.State.MissingOre => isMiningLevel ? "Мало ресурсов" : "Нет руды",
            AstralOreProgress.State.MissingCoins => "Мало монет",
            AstralOreProgress.State.MissingBoth => "Мало ресурсов",
            AstralOreProgress.State.Maxed => "Максимум",
            _ => "Доступен"
        };
        status.color = offer.State switch
        {
            AstralOreProgress.State.Available => UpgradeReady,
            AstralOreProgress.State.Maxed => Gold,
            _ => Muted
        };
        title.text = active.Name;
        type.text = active.Type;
        description.text = active.Description;
        rows.gameObject.SetActive(!isMiningLevel);

        float bodyY = 145 + Mathf.Max(45f, description.GetPreferredValues(active.Description, 295f, 0).y) + 10f;
        int count = 0;
        if (!isMiningLevel)
        {
            WriteRow(ref count, "Сейчас", active.Value(current));
            WriteRow(ref count, "Далее", current == active.Max ? "Максимум" : active.Value(current + 1));
            if (active.Type == "Характеристика") WriteRow(ref count, "Начальное значение", active.Value(0));
            WriteRow(ref count, active.Progression.Length > 0 ? "Прокачка" : "За уровень", active.Step);
            if (active.Type == "Характеристика") WriteRow(ref count, "На максимуме", active.Value(active.Max));
            for (int i = 0; i < active.Progression.Length && count < rowNames.Length; i++)
            {
                string milestone = active.Progression[i];
                int separator = milestone.IndexOf("    ", StringComparison.Ordinal);
                WriteRow(ref count, $"Уровень {i + 1}", separator >= 0 ? milestone.Substring(separator + 4) : milestone,
                    highlight: i + 1 == current);
            }
            for (int i = count; i < rowNames.Length; i++)
            {
                rowNames[i].gameObject.SetActive(false);
                rowValues[i].gameObject.SetActive(false);
            }
            rows.anchoredPosition = new Vector2(24, -bodyY);
        }
        float rankY = bodyY + count * 22 + 15;
        rankGroup.anchoredPosition = new Vector2(24, -rankY);
        rank.text = $"{current} / {active.Max}";
        for (int i = 0; i < detailDots.Length; i++)
        {
            detailDots[i].gameObject.SetActive(i < active.Max);
            detailDots[i].texture = i < current ? dotOn : dotOff;
            detailDots[i].color = i < current ? Gold : Muted;
        }
        bool maxed = offer.State == AstralOreProgress.State.Maxed;
        recipe.gameObject.SetActive(!maxed);
        bool showCoins = offer.CoinCost > 0;
        coinRow.gameObject.SetActive(showCoins);
        if (showCoins)
        {
            coinCost.text = offer.CoinCost.ToString();
            coinStock.text = offer.OwnedCoins.ToString();
            coinStock.color = offer.OwnedCoins < offer.CoinCost ? Shortage : Body;
        }
        float priceY = 20 + (showCoins ? PriceRowHeight : 0f);
        for (int i = 0; i < MaterialSlots; i++)
        {
            bool visible = i < offer.Materials.Count;
            oreRows[i].gameObject.SetActive(visible);
            if (!visible) continue;
            oreRows[i].anchoredPosition = new Vector2(0, -priceY);
            priceY += PriceRowHeight;
            var line = offer.Materials[i];
            oreNames[i].text = AstralOreProgress.OreName(line.Ore);
            oreCosts[i].text = line.Cost.ToString();
            oreStock[i].text = line.Owned.ToString();
            oreStock[i].color = line.Owned < line.Cost ? Shortage : Body;
        }
        requirement.text = offer.State switch
        {
            AstralOreProgress.State.Locked => $"Требуется «{skills[offer.RequiredParent].Name}», ур. 1",
            AstralOreProgress.State.MissingOre => isMiningLevel ? "Не хватает материалов" : "Не хватает руды",
            AstralOreProgress.State.MissingCoins => $"Не хватает монет: {offer.CoinCost - offer.OwnedCoins}",
            AstralOreProgress.State.MissingBoth => "Не хватает руды и монет",
            _ => ""
        };
        float requirementY = maxed ? 57 : 61 + priceY + 3;
        bool showRequirement = requirement.text.Length > 0;
        requirement.gameObject.SetActive(showRequirement);
        Place(requirement.rectTransform, 0, requirementY, 295, 25);
        float buttonY = requirementY + (showRequirement ? 30 : 3);
        Place((RectTransform)raise.transform, 0, buttonY, 295, 43);
        inspector.sizeDelta = new Vector2(343, rankY + buttonY + 63);
        raise.interactable = offer.State == AstralOreProgress.State.Available;
        raiseText.text = offer.State switch
        {
            AstralOreProgress.State.Locked => "Навык закрыт",
            AstralOreProgress.State.MissingOre => isMiningLevel ? "Недостаточно материалов" : "Недостаточно руды",
            AstralOreProgress.State.MissingCoins => "Недостаточно монет",
            AstralOreProgress.State.MissingBoth => "Недостаточно ресурсов",
            AstralOreProgress.State.Maxed => "Максимальный уровень",
            _ => current == 0 && !isMiningLevel ? "Изучить" : $"Улучшить до ур. {current + 1}"
        };
    }

    private void WriteRow(ref int count, string label, string value, bool highlight = false)
    {
        rowNames[count].gameObject.SetActive(true);
        rowValues[count].gameObject.SetActive(true);
        rowNames[count].text = label;
        rowValues[count].text = value;
        rowValues[count].color = count == 1 || highlight ? Gold : Body;
        count++;
    }

    private void PaintRoute() => PaintRoute(false);

    private void PaintRoute(bool ignoreFocus)
    {
        if (nodes == null || path == null) return;
        int focus = -1;
        GameObject focused = EventSystem.current?.currentSelectedGameObject;
        if (!ignoreFocus && focused != null)
            for (int i = 0; i < nodes.Length; i++)
                if (nodes[i]?.Button?.gameObject == focused) { focus = i; break; }
        int target = hover >= 0 ? hover : focus >= 0 ? focus : selected;
        Array.Clear(path, 0, path.Length);
        for (int i = target; i >= 0; i = skills[i].Parent) path[i] = true;
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i];
            if (n?.Rim == null) continue;
            n.Rim.color = i == selected ? Gold : path[i] ? WithAlpha(Gold, .60f) : Color.clear;
            if (n.Caption != null) n.Caption.color = i == selected ? Gold : n.Locked ? Muted : path[i] ? Gold : Body;
            foreach (var segment in n.Thread)
            {
                int learnedRank = progress.Rank(i);
                segment.color = n.Locked ? WithAlpha(Muted, .46f) : path[i] ? Gold : learnedRank > 0 ? Rust : WithAlpha(Body, .67f);
                segment.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    n.Locked ? 1.25f : path[i] ? 2.6f : learnedRank > 0 ? 2.2f : 1.25f);
            }
        }
    }

    private void WireNavigation()
    {
        var detailsAction = raise.isActiveAndEnabled && raise.interactable ? raise : inventoryButton;
        for (int i = 0; i < nodes.Length; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnLeft = Nearest(i, Vector2.left) ?? back;
            nav.selectOnRight = Nearest(i, Vector2.right) ?? detailsAction;
            nav.selectOnUp = Nearest(i, Vector2.up);
            nav.selectOnDown = Nearest(i, Vector2.down) ?? back;
            nodes[i].Button.navigation = nav;
        }
        SetNavigation(back, null, inventoryButton, nodes[selected].Button, null);
        SetNavigation(inventoryButton, back, null, detailsAction == raise ? raise : nodes[selected].Button, null);
        SetNavigation(raise, nodes[selected].Button, inventoryButton, null, inventoryButton);
    }

    private UnityEngine.UI.Button Nearest(int index, Vector2 direction)
    {
        var from = skills[index];
        float best = float.MaxValue;
        UnityEngine.UI.Button next = null;
        for (int i = 0; i < skills.Length; i++)
        {
            if (i == index) continue;
            Vector2 d = new Vector2(skills[i].X - from.X, from.Y - skills[i].Y);
            float along = Vector2.Dot(d, direction);
            if (along <= .01f) continue;
            float score = along + 2f * Mathf.Abs(Vector2.Dot(d, Vector2.Perpendicular(direction)));
            if (score >= best) continue;
            best = score;
            next = nodes[i].Button;
        }
        return next;
    }

    private static void SetNavigation(Selectable control, Selectable left, Selectable right, Selectable up, Selectable down)
        => control.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left,
            selectOnRight = right, selectOnUp = up, selectOnDown = down };

    private float Radius(int index)
    {
        if (index == 0) return 39;
        for (int i = 1; i < skills.Length; i++) if (skills[i].Parent == index) return 26;
        return 29;
    }

    private UnityEngine.UI.Button ActionButton(RectTransform parent, string name, string title,
        float x, float y, float w, float h, Action action, bool primary = false)
    {
        RectTransform rect = At(parent, name, x, y, w, h);
        var border = Paint(rect, primary ? Paper : Edge);
        border.raycastTarget = true;
        var face = Paint(At(rect, "Surface", 1, 1, w - 2, h - 2), Color.white);
        Text(rect, "Label", title, 4, 0, w - 8, h, h >= 40 ? 18 : 16, primary ? Ink : Paper, TextAlignmentOptions.Center);
        var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = face;
        var colors = button.colors;
        colors.normalColor = primary ? Paper : Sheet;
        colors.highlightedColor = primary ? Gold : new Color32(96, 75, 96, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? Rust : Edge;
        colors.disabledColor = primary ? Muted : WithAlpha(Sheet, .62f);
        colors.fadeDuration = .14f;
        button.colors = colors;
        button.onClick.AddListener(() => action());
        return button;
    }

    private TMP_Text Text(RectTransform parent, string name, string value, float x, float y, float w, float h,
        float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, float tracking = 0)
    {
        var t = At(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.text = value;
        t.characterSpacing = tracking;
        t.richText = false;
        t.alignment = alignment;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void Event(EventTrigger trigger, EventTriggerType type, Action callback)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => callback());
        trigger.triggers.Add(entry);
    }

    private static void Panel(RectTransform r)
    {
        Paint(r, Sheet);
        var outline = r.gameObject.AddComponent<Outline>();
        outline.effectDistance = Vector2.one;
        outline.effectColor = Edge;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        return r;
    }

    private static RectTransform At(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var r = Rect(name, parent);
        Place(r, x, y, w, h);
        return r;
    }

    private static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = TopLeft;
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, -y);
    }

    private static UnityEngine.UI.Image Paint(RectTransform r, Color color)
    {
        var image = r.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RawImage Artwork(RectTransform parent, string name, Texture texture, float x, float y, float w, float h, Color color)
    {
        var image = At(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.enabled = texture != null;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Texture2D MakeDot(bool filled)
    {
        const int size = 16;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var data = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * size * .5f);
            float opacity = Mathf.Clamp01(7.7f - d) * (filled ? 1f : Mathf.Clamp01(d - 5f));
            data[x + y * size] = new Color32(255, 255, 255, (byte)(255 * opacity));
        }
        texture.SetPixels32(data);
        texture.Apply(false, true);
        return texture;
    }

    private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, float t)
        => Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);

    private static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

    private static Color Swatch(string branch) => branch switch
    {
        "Взрыв" => new Color32(205, 104, 61, 255),
        "Снаряды" => new Color32(103, 102, 51, 255),
        "Добыча" => new Color32(11, 138, 143, 255),
        "Маг и движение" => new Color32(77, 101, 180, 255),
        _ => new Color32(158, 69, 57, 255),
    };

    private static Color BranchColor(string branch) => branch switch
    {
        "Взрыв" => new Color32(245, 125, 74, 255),
        "Снаряды" => new Color32(205, 223, 108, 255),
        "Добыча" => new Color32(143, 248, 226, 255),
        _ => new Color32(143, 211, 255, 255),
    };
}
