using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MenuBackdrop : MonoBehaviour
{
    // Transparent frames exported from Design/MenuPreview. Coordinates follow the plate artwork.
    private const int FramesPerSecond = 30;
    private const int FramesPerSheet = 20;
    private const int Columns = 3;
    private const int CellWidth = 576;
    private const int CellHeight = 432;
    private const int FrameWidth = 572;
    private const int FrameHeight = 428;

    [SerializeField] private RawImage debris;
    [SerializeField] private Texture2D[] cliffSheets;
    [SerializeField] private RawImage hearthGlow;
    [SerializeField] private RectTransform highClouds;
    [SerializeField] private RectTransform valleyMist;

    private float cloudTime;
    private float mistTime;
    private bool animateClouds;
    private bool animateMist;
    private float burstTime;
    private bool burst;
    private int displayedFrame = -1;

    private void Awake()
    {
        SetFrame(0);
        SetGlow(0f);
        SetWeatherMotion(SettingsStorage.AnimateClouds, SettingsStorage.AnimateMist);
        MoveWeather();
    }

    private void Update()
    {
        if (animateClouds)
            cloudTime += Time.unscaledDeltaTime;
        if (animateMist)
            mistTime += Time.unscaledDeltaTime;
        MoveWeather();
        if (!burst)
            return;

        burstTime += Time.unscaledDeltaTime;
        SetFrame(Mathf.Min(Mathf.FloorToInt(burstTime * FramesPerSecond), cliffSheets.Length * FramesPerSheet - 1));

        float glow = burstTime < .22f
            ? Mathf.SmoothStep(0f, 1f, burstTime / .22f)
            : .67f + .33f * Mathf.Exp(-(burstTime - .22f) * 3f);

        float flicker = burstTime > 1f ? .045f * Mathf.Sin((burstTime - 1f) * 3f) : 0f;
        SetGlow(glow + flicker);
    }

    public void BreakCliff()
    {
        burst = true;
    }

    public void SetWeatherMotion(bool clouds, bool mist)
    {
        animateClouds = clouds;
        animateMist = mist;
    }

    private void MoveWeather()
    {
        float cloudTravel = -Mathf.Cos((cloudTime + 9f) * Mathf.PI / 29f);
        float mistTravel = -Mathf.Cos((mistTime + 3.2f) * Mathf.PI / 11f);
        highClouds.anchoredPosition = new Vector2(188f * cloudTravel, -16f * cloudTravel + 65f);
        valleyMist.anchoredPosition = new Vector2(159f * mistTravel, 14f * mistTravel + 14f);
        valleyMist.localScale = Vector3.one * (1.065f + .02f * mistTravel);
    }

    private void SetFrame(int frame)
    {
        if (displayedFrame == frame)
            return;

        displayedFrame = frame;
        Texture2D sheet = cliffSheets[frame / FramesPerSheet];
        int tile = frame % FramesPerSheet;
        int left = tile % Columns * CellWidth + 2;
        int top = tile / Columns * CellHeight + 2;
        debris.texture = sheet;
        debris.uvRect = new Rect(
            (float)left / sheet.width,
            1f - (float)(top + FrameHeight) / sheet.height,
            (float)FrameWidth / sheet.width,
            (float)FrameHeight / sheet.height);
    }

    private void SetGlow(float alpha)
    {
        hearthGlow.color = new Color(1f, 1f, 1f, alpha);
    }
}
