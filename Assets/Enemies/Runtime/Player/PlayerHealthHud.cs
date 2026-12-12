using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    internal sealed class PlayerHealthHud
    {
        private const float HitFlashSeconds = 0.28f;
        private static readonly Color Ink = new Color32(9, 18, 19, 245);
        private static readonly Color Track = new Color32(32, 54, 53, 255);
        private static readonly Color Foreground = new Color32(244, 241, 222, 255);
        private static readonly Color Muted = new Color32(184, 207, 196, 255);
        private static readonly Color Health = new Color32(223, 104, 100, 255);
        private static readonly Color LowHealth = new Color32(255, 128, 83, 255);
        private static readonly Color DamagePanel = new Color32(108, 33, 39, 248);
        private static readonly Color DamageFlash = new Color32(255, 218, 198, 255);
        private static readonly Color Gold = new Color32(246, 200, 105, 255);

        private readonly GameObject root;
        private readonly UnityEngine.UI.Image panel;
        private readonly UnityEngine.UI.Image accent;
        private readonly UnityEngine.UI.Image fill;
        private readonly UnityEngine.UI.Image hitVignette;
        private readonly UnityEngine.UI.Image deathFade;
        private readonly Texture2D vignetteTexture;
        private readonly Sprite vignetteSprite;
        private readonly UnityEngine.UI.Text label;
        private readonly UnityEngine.UI.Text value;
        private float health;
        private float fraction;
        private double hitFlashUntil;
        private bool showingRespawn;

        internal PlayerHealthHud()
        {
            root = new GameObject("HealthHud", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            vignetteTexture = CreateVignetteTexture();
            vignetteSprite = Sprite.Create(vignetteTexture, new UnityEngine.Rect(0, 0,
                vignetteTexture.width, vignetteTexture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            hitVignette = Image(FullscreenRect("HitVignette"), Color.clear);
            hitVignette.sprite = vignetteSprite;
            hitVignette.enabled = false;

            var bounds = Rect("HealthPanel", root.transform, 24f, 24f, 246f, 56f);
            // The main HUD already displays HP; keep this canvas for screen feedback.
            bounds.gameObject.SetActive(false);
            panel = Image(bounds, Ink);
            accent = Image(Rect("HealthAccent", bounds, 0f, 0f, 3f, 56f), Health);
            var track = Rect("HealthTrack", bounds, 13f, 11f, 220f, 6f);
            Image(track, Track);
            var fillBounds = Rect("HealthFill", track, 0f, 0f, 0f, 0f);
            fillBounds.anchorMax = Vector2.one;
            fill = Image(fillBounds, Health);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label = Text(Rect("HealthLabel", bounds, 13f, 20f, 120f, 30f), font, 17, TextAnchor.MiddleLeft);
            label.text = "Здоровье";
            label.color = Muted;
            value = Text(Rect("HealthValue", bounds, 133f, 20f, 100f, 30f), font, 22, TextAnchor.MiddleRight);
            value.color = Foreground;
            deathFade = Image(FullscreenRect("DeathFade"), Color.clear);
            deathFade.enabled = false;
        }

        internal void Show(float current, float maximum)
        {
            root.SetActive(true);
            health = current;
            hitFlashUntil = 0d;
            SetHealth(current, maximum);
            UpdateFeedback(false);
            SetScreenFeedback(0f, 0f);
        }

        internal void Hide()
        {
            // Scene unload can destroy the overlay before the player.
            if (root != null) root.SetActive(false);
        }

        internal void Destroy()
        {
            if (root != null) Object.Destroy(root);
            Object.Destroy(vignetteSprite);
            Object.Destroy(vignetteTexture);
        }

        internal void SetScreenFeedback(float hurt, float blackout)
        {
            hitVignette.enabled = hurt > 0.001f;
            if (hitVignette.enabled) hitVignette.color = new Color(0.68f, 0.045f, 0.055f, hurt);
            deathFade.enabled = blackout > 0.001f;
            if (deathFade.enabled) deathFade.color = new Color(0f, 0f, 0f, blackout);
        }

        internal void SetHealth(float current, float maximum)
        {
            if (current < health)
                hitFlashUntil = Time.unscaledTimeAsDouble + HitFlashSeconds;

            health = current;
            fraction = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            fill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            value.text = $"{Mathf.Ceil(current):0} / {Mathf.Ceil(maximum):0}";
        }

        internal void UpdateFeedback(bool respawnProtected)
        {
            if (showingRespawn != respawnProtected)
            {
                showingRespawn = respawnProtected;
                label.text = respawnProtected ? "Возрождение" : "Здоровье";
                label.color = respawnProtected ? Gold : Muted;
            }

            Color baseColor = fraction <= 0.25f ? LowHealth : Health;
            if (respawnProtected)
                baseColor = Gold;

            float flash = Mathf.Clamp01((float)(hitFlashUntil - Time.unscaledTimeAsDouble) / HitFlashSeconds);
            panel.color = Color.Lerp(Ink, DamagePanel, flash);
            fill.color = accent.color = Color.Lerp(baseColor, DamageFlash, flash);
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private RectTransform FullscreenRect(string name)
        {
            var rect = Rect(name, root.transform, 0f, 0f, 0f, 0f);
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private static Texture2D CreateVignetteTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PlayerHitVignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = 2f * x / (size - 1) - 1f;
                float ny = 2f * y / (size - 1) - 1f;
                float edge = Mathf.InverseLerp(0.55f, 1.04f, new Vector2(nx, ny).magnitude);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, edge) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static UnityEngine.UI.Text Text(RectTransform rect, Font font, int size, TextAnchor alignment)
        {
            var text = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }
    }
}
