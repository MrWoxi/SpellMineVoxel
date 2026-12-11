using UnityEngine;

[DefaultExecutionOrder(1)]
[RequireComponent(typeof(PlayerStats))]
public class PlayerUI : MonoBehaviour
{
    [SerializeField] private CoinsUI coinsUI;
    [SerializeField] private UnityEngine.UI.Image HpBar;
    [SerializeField] private UnityEngine.UI.Image ManaBar;

    private PlayerStats playerStats;
    private InventoryHud inventoryHud;

    private void Awake()
    {
        playerStats = GetComponent<PlayerStats>();
    }

    private void OnEnable()
    {
        if (inventoryHud == null) inventoryHud = new InventoryHud();
        inventoryHud.SetActive(true);
        playerStats.BlockCountsChanged += UpdateInventory;
        UpdateInventory();
        playerStats.CountCoinsUpdate += UpdateCoins;
        playerStats.HpUpdate += UpdateHpBar;
        playerStats.ManaUpdate += UpdateManaBar;

        UpdateCoins(playerStats.SumCoins);
        UpdateHpBar(playerStats.Hp, playerStats.MaxHp);
        UpdateManaBar(playerStats.Mana, playerStats.MaxMana);
    }

    private void Start()
    {
        // CoinsUI initializes its text to zero in its own Start.
        UpdateCoins(playerStats.SumCoins);
    }

    private void OnDisable()
    {
        playerStats.BlockCountsChanged -= UpdateInventory;
        if (inventoryHud != null) inventoryHud.SetActive(false);
        playerStats.CountCoinsUpdate -= UpdateCoins;
        playerStats.HpUpdate -= UpdateHpBar;
        playerStats.ManaUpdate -= UpdateManaBar;
    }

    private void OnDestroy()
    {
        if (inventoryHud != null) inventoryHud.Destroy();
    }

    private void UpdateInventory() => inventoryHud.Refresh(playerStats);

    private void UpdateCoins(int sumCoins)
    {
        if (coinsUI != null) coinsUI.UpdateCoinsUI(sumCoins);
    }

    private void UpdateHpBar(float hp, float maxHp)
    {
        if (HpBar != null) HpBar.fillAmount = maxHp > 0f ? hp / maxHp : 0f;
    }

    private void UpdateManaBar(float mana, float maxMana)
    {
        if (ManaBar != null) ManaBar.fillAmount = maxMana > 0f ? mana / maxMana : 0f;
    }
}


// A separate overlay remains visible even if the scene's existing HUD Canvas is disabled.
internal sealed class InventoryHud
{
    private readonly GameObject root;
    private readonly BlockType[] types;
    private readonly GameObject[] rows;
    private readonly TMPro.TextMeshProUGUI[] counts;

    public InventoryHud()
    {
        root = new GameObject("InventoryHud", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        types = (BlockType[])System.Enum.GetValues(typeof(BlockType));
        rows = new GameObject[types.Length];
        counts = new TMPro.TextMeshProUGUI[types.Length];
        for (int i = 0; i < types.Length; i++)
        {
            var row = new GameObject("InventoryRow_" + types[i], typeof(RectTransform));
            row.transform.SetParent(root.transform, false);
            var rect = row.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(174, 46);
            rows[i] = row;

            var square = new GameObject("Color", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            square.transform.SetParent(row.transform, false);
            var squareRect = square.GetComponent<RectTransform>();
            squareRect.anchorMin = squareRect.anchorMax = squareRect.pivot = new Vector2(0, 0.5f);
            squareRect.anchoredPosition = new Vector2(6, 0);
            squareRect.sizeDelta = new Vector2(32, 32);
            var image = square.GetComponent<UnityEngine.UI.Image>();
            image.color = (Color)(types[i].GetColor() / 255f);
            image.raycastTarget = false;
            var outline = square.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.9f);
            outline.effectDistance = new Vector2(2, -2);

            var label = new GameObject("Count", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            label.transform.SetParent(row.transform, false);
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0, 0);
            labelRect.anchorMax = new Vector2(1, 1);
            labelRect.offsetMin = new Vector2(50, 0);
            labelRect.offsetMax = Vector2.zero;
            var text = label.GetComponent<TMPro.TextMeshProUGUI>();
            text.fontSize = 34;
            text.fontStyle = TMPro.FontStyles.Bold;
            text.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 34;
            text.outlineColor = Color.black;
            text.outlineWidth = 0.14f;
            counts[i] = text;
            row.SetActive(false);
        }
    }

    public void SetActive(bool active)
    {
        if (root != null) root.SetActive(active);
    }
    public void Destroy()
    {
        if (root != null) UnityEngine.Object.Destroy(root);
    }

    public void Refresh(PlayerStats stats)
    {
        int visible = 0;
        for (int i = 0; i < types.Length; i++)
        {
            int count = stats.GetBlockCount(types[i]);
            bool show = count > 0;
            rows[i].SetActive(show);
            if (!show) continue;
            rows[i].GetComponent<RectTransform>().anchoredPosition = new Vector2(-24, -24 - 46 * visible++);
            counts[i].text = count.ToString();
        }
    }
}
