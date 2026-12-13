using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    internal sealed class PlayerScreenEffects
    {
        private readonly GameObject root;
        private readonly UnityEngine.UI.Image hitVignette;
        private readonly UnityEngine.UI.Image deathFade;
        private readonly Texture2D vignetteTexture;
        private readonly Sprite vignetteSprite;

        internal PlayerScreenEffects()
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

            deathFade = Image(FullscreenRect("DeathFade"), Color.clear);
            deathFade.enabled = false;
        }

        internal void Show()
        {
            root.SetActive(true);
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

        private RectTransform FullscreenRect(string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(root.transform, false);
            rect.anchorMin = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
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
    }
}
