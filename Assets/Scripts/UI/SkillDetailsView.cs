using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SkillTreeStyle;

internal sealed class SkillDetailsView
{
    private const int MaterialSlots = 4;
    private const float PriceRowHeight = 19f;
    private static readonly Color Shortage = new Color32(255, 163, 156, 255);

    private readonly Texture2D dotOn, dotOff;
    private readonly RectTransform inspector, rankGroup, rows, recipe, coinRow;
    private readonly RawImage seal;
    private readonly TMP_Text branch, status, title, type, description, rank, raiseText, requirement, coinCost, coinStock;
    private readonly RawImage[] detailDots = new RawImage[20];
    private readonly TMP_Text[] rowNames = new TMP_Text[9], rowValues = new TMP_Text[9];
    private readonly TMP_Text[] oreNames = new TMP_Text[MaterialSlots];
    private readonly TMP_Text[] oreCosts = new TMP_Text[MaterialSlots], oreStock = new TMP_Text[MaterialSlots];
    private readonly RectTransform[] oreRows = new RectTransform[MaterialSlots];

    internal Button PurchaseButton { get; }

    internal SkillDetailsView(RectTransform stage, SkillTreeStyle style, Texture2D dotOn, Texture2D dotOff,
        Action purchase)
    {
        this.dotOn = dotOn;
        this.dotOff = dotOff;
        inspector = At(stage, "Inspector", 1041, 104, 343, 489);
        Panel(inspector);
        Paint(At(inspector, "GoldTop", 0, 0, 343, 3), Rust);
        branch = style.Text(inspector, "Branch", "", 24, 17, 211, 31, 13, Gold, tracking: 2f);
        status = style.Text(inspector, "State", "", 230, 17, 89, 31, 14, Body, TextAlignmentOptions.Right);
        status.enableAutoSizing = true;
        status.fontSizeMin = 11;
        status.fontSizeMax = 14;
        Paint(At(inspector, "BranchDivider", 24, 56, 295, 1), Edge);
        seal = Artwork(inspector, "SelectedIcon", null, 24, 76, 48, 48, Color.white);
        title = style.Text(inspector, "SkillName", "", 84, 74, 235, 32, 27, Paper);
        title.enableAutoSizing = true;
        title.fontSizeMin = 17;
        title.fontSizeMax = 27;
        type = style.Text(inspector, "SkillType", "", 84, 107, 235, 22, 15, Muted);
        description = style.Text(inspector, "Description", "", 24, 145, 295, 95, 18, Body, TextAlignmentOptions.TopLeft);
        description.textWrappingMode = TextWrappingModes.Normal;

        rows = At(inspector, "Values", 24, 218, 295, 175);
        for (int i = 0; i < rowNames.Length; i++)
        {
            float y = i * 22;
            rowNames[i] = style.Text(rows, "RowLabel", "", 0, y, 157, 21, 14, Muted);
            rowValues[i] = style.Text(rows, "RowValue", "", 143, y, 152, 21, 14, i == 1 ? Gold : Body, TextAlignmentOptions.Right);
        }

        rankGroup = At(inspector, "RankAndActions", 24, 348, 295, 260);
        Paint(At(rankGroup, "RankDivider", 0, 0, 295, 1), Edge);
        style.Text(rankGroup, "RankLabel", "УРОВЕНЬ НАВЫКА", 0, 11, 190, 31, 13, Muted, tracking: 2f);
        rank = style.Text(rankGroup, "Rank", "", 196, 10, 99, 31, 19, Paper, TextAlignmentOptions.Right);
        for (int i = 0; i < detailDots.Length; i++)
            detailDots[i] = Artwork(rankGroup, "RankPip", dotOff, i * 13.4f, 44, 9.5f, 9.5f, Muted);
        recipe = At(rankGroup, "Recipe", 0, 61, 295, 134);
        style.Text(recipe, "Resource", "Ресурс", 0, 0, 125, 19, 13, Muted);
        style.Text(recipe, "Needed", "Нужно", 132, 0, 65, 19, 13, Muted, TextAlignmentOptions.Right);
        style.Text(recipe, "Owned", "В запасе", 214, 0, 81, 19, 13, Muted, TextAlignmentOptions.Right);
        Paint(At(recipe, "Divider", 0, 19, 295, 1), Edge);
        coinRow = At(recipe, "Coins", 0, 20, 295, PriceRowHeight);
        style.Text(coinRow, "CoinName", "Монеты", 0, 0, 128, PriceRowHeight, 16, Gold);
        coinCost = style.Text(coinRow, "CoinPrice", "", 132, 0, 65, PriceRowHeight, 16, Gold, TextAlignmentOptions.Right);
        coinStock = style.Text(coinRow, "CoinStock", "", 214, 0, 81, PriceRowHeight, 16, Body, TextAlignmentOptions.Right);
        for (int i = 0; i < MaterialSlots; i++)
        {
            RectTransform price = oreRows[i] = At(recipe, "Material", 0, 0, 295, PriceRowHeight);
            oreNames[i] = style.Text(price, "OreName", "", 0, 0, 128, PriceRowHeight, 16, Body);
            oreCosts[i] = style.Text(price, "OrePrice", "", 132, 0, 65, PriceRowHeight, 16, Gold, TextAlignmentOptions.Right);
            oreStock[i] = style.Text(price, "OreStock", "", 214, 0, 81, PriceRowHeight, 16, Body, TextAlignmentOptions.Right);
            oreStock[i].enableAutoSizing = true;
            oreStock[i].fontSizeMin = 12;
            oreStock[i].fontSizeMax = 16;
        }
        requirement = style.Text(rankGroup, "Requirement", "", 0, 106, 295, 29, 15, Muted);
        requirement.enableAutoSizing = true;
        requirement.fontSizeMin = 12;
        requirement.fontSizeMax = 15;
        PurchaseButton = style.ActionButton(rankGroup, "IncreaseLevel", "Изучить", 0, 138, 295, 43, purchase, true);
        raiseText = PurchaseButton.GetComponentInChildren<TMP_Text>();
    }

    internal void SetVisible(bool visible) => inspector.gameObject.SetActive(visible);

    internal void Render(AstralSkillCatalog.Skill active, int current, AstralOreProgress.Offer offer, Texture2D icon)
    {
        bool isMiningLevel = active.Id == SkillId.Core;
        seal.texture = icon;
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
            oreNames[i].text = ResourceCatalog.OreName(line.Ore);
            oreCosts[i].text = line.Cost.ToString();
            oreStock[i].text = line.Owned.ToString();
            oreStock[i].color = line.Owned < line.Cost ? Shortage : Body;
        }
        requirement.text = offer.State switch
        {
            AstralOreProgress.State.Locked => $"Требуется «{AstralSkillCatalog.Skills[offer.RequiredParent].Name}», ур. 1",
            AstralOreProgress.State.MissingOre => isMiningLevel ? "Не хватает материалов" : "Не хватает руды",
            AstralOreProgress.State.MissingCoins => $"Не хватает монет: {offer.CoinCost - offer.OwnedCoins}",
            AstralOreProgress.State.MissingBoth => "Не хватает руды и монет",
            _ => ""
        };
        float requirementY = maxed ? 57 : 61 + priceY + 3;
        bool showRequirement = requirement.text.Length > 0;
        requirement.gameObject.SetActive(showRequirement);
        UIFactory.SetTopLeft(requirement.rectTransform, 0, requirementY, 295, 25);
        float buttonY = requirementY + (showRequirement ? 30 : 3);
        UIFactory.SetTopLeft((RectTransform)PurchaseButton.transform, 0, buttonY, 295, 43);
        inspector.sizeDelta = new Vector2(343, rankY + buttonY + 63);
        PurchaseButton.interactable = offer.State == AstralOreProgress.State.Available;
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
}
