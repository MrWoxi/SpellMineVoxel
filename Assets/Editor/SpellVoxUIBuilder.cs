using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class SpellVoxUIBuilder
{
    private const string MenuPath = "Assets/Game/Scenes/Menu.unity";
    private const string LoadingPath = "Assets/Game/Scenes/Loading.unity";
    private const string GamePath = "Assets/Game/Scenes/SampleScene.unity";
    private const string FontPath = "Assets/Game/UI/Fonts/SpellVoxDynamic.asset";

    private static TMP_FontAsset font;

    [MenuItem("Tools/SpellVox/Rebuild Loading and Pause UI")]
    public static void BuildAll()
    {
        PrepareAssets();
        BuildLoadingScene();
        BuildPauseMenu();
        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("SpellVox Loading and Pause UI rebuilt.");
    }

    private static void PrepareAssets()
    {
        EnsureFolder("Assets/Game/UI");
        EnsureFolder("Assets/Game/UI/Fonts");
        EnsureFolder("Assets/Game/UI/Art");
        EnsureFolder("Assets/Editor");

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
        {
            Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Import/TextMesh Pro/Fonts/LiberationSans.ttf");
            font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            font.name = "SpellVox Dynamic";
            AssetDatabase.CreateAsset(font, FontPath);

            if (font.material != null)
            {
                font.material.name = "SpellVox Dynamic Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
            }

            foreach (Texture2D atlas in font.atlasTextures)
            {
                if (atlas == null || AssetDatabase.Contains(atlas))
                    continue;
                atlas.name = "SpellVox Dynamic Atlas";
                AssetDatabase.AddObjectToAsset(atlas, font);
            }

            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
        }
    }

    public static void BuildLoadingScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RectTransform canvas = CreateCanvas("Loading UI", 0).GetComponent<RectTransform>();

        Texture2D valley = LoadArtwork("SpellVox_Menu_VoxelValley_Intact.png");
        RawImage background = CreateRawImage("Valley", canvas, valley, Vector2.zero, Vector2.one);
        var cover = background.gameObject.AddComponent<AspectRatioFitter>();
        cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        cover.aspectRatio = (float)valley.width / valley.height;
        CreateRawImage("Upper Clouds", background.transform, LoadArtwork("SpellVox_Menu_HighClouds.png"),
            Vector2.zero, Vector2.one).color = new Color(1f, 1f, 1f, .52f);
        CreateRawImage("Valley Mist", background.transform, LoadArtwork("SpellVox_Menu_ValleyMist.png"),
            Vector2.zero, Vector2.one).color = new Color(1f, 1f, 1f, .70f);
        CreateImage("Loading Veil", canvas, Hex("08111F", .83f), Vector2.zero, Vector2.one).raycastTarget = false;

        var titleBounds = CreateUIObject("Wordmark Bounds", canvas).GetComponent<RectTransform>();
        SetRect(titleBounds, new Vector2(.275f, .43f), new Vector2(.725f, .65f), Vector2.zero, Vector2.zero);
        Texture2D titleArt = LoadArtwork("SpellVox_Menu_Logo.png");
        RawImage wordmark = CreateRawImage("Spell Vox", titleBounds, titleArt, Vector2.zero, Vector2.one);
        FitArtwork(wordmark, 3f);

        var bounds = CreateUIObject("Rune Circle Bounds", canvas).GetComponent<RectTransform>();
        SetRect(bounds, new Vector2(.25f, .075f), new Vector2(.75f, .395f), Vector2.zero, Vector2.zero);
        var wheel = CreateRawImage("Rune Circle", bounds, LoadArtwork("Loading/Rune_Circle.png"),
            Vector2.zero, Vector2.one);
        FitArtwork(wheel, 1f);

        Image progress = CreateImage("Rune Progress", wheel.transform, Color.white, Vector2.zero, Vector2.one);
        progress.sprite = LoadLoadingProgress();
        progress.type = Image.Type.Filled;
        progress.fillMethod = Image.FillMethod.Radial360;
        progress.fillOrigin = (int)Image.Origin360.Top;
        progress.fillClockwise = true;
        progress.fillAmount = 0f;
        progress.raycastTarget = false;

        var controller = new GameObject("Loading Controller").AddComponent<LoadingSceneController>();
        controller.transform.SetParent(canvas, false);
        SetObjectReference(controller, "wheel", wheel.rectTransform);
        SetObjectReference(controller, "progress", progress);

        EditorSceneManager.SaveScene(scene, LoadingPath);
    }

    private static Texture2D LoadArtwork(string name)
    {
        string path = "Assets/Game/UI/Art/" + name;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
            throw new InvalidOperationException($"UI texture is missing: {path}");
        return texture;
    }

    private static RawImage CreateRawImage(string name, Transform parent, Texture2D texture, Vector2 min, Vector2 max)
    {
        GameObject go = CreateUIObject(name, parent);
        SetRect(go.GetComponent<RectTransform>(), min, max, Vector2.zero, Vector2.zero);
        var image = go.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    private static void FitArtwork(RawImage artwork, float aspectRatio)
    {
        var fit = artwork.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = aspectRatio;
    }

    private static Sprite LoadLoadingProgress()
    {
        const string path = "Assets/Game/UI/Art/Loading/Rune_Progress.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    public static void BuildPauseMenu()
    {
        Scene scene = EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);
        DeleteNamed("SpellVox Pause UI");

        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            CreateEventSystem();

        if (UnityEngine.Object.FindAnyObjectByType<AudioManager>() == null)
        {
            var audio = new GameObject("AudioManager", typeof(AudioSource), typeof(AudioManager), typeof(SettingsAudio));
            audio.GetComponent<AudioSource>().playOnAwake = false;
        }

        GameObject canvasObject = CreateCanvas("SpellVox Pause UI", 500);
        RectTransform canvas = canvasObject.GetComponent<RectTransform>();
        PauseMenuController controller = canvasObject.AddComponent<PauseMenuController>();

        var pausePanel = CreateImage("Pause Panel", canvas, Hex("0C1220", .80f), Vector2.zero, Vector2.one).gameObject;
        var pauseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/UI/Fonts/AlegreyaSans Menu.asset");
        var content = (RectTransform)CreateUIObject("Pause Content", pausePanel.transform).transform;
        SetRect(content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var actions = content.gameObject.AddComponent<CanvasGroup>();
        content.gameObject.AddComponent<UIFadeIn>();

        var logoBounds = (RectTransform)CreateUIObject("Wordmark Bounds", content).transform;
        SetRect(logoBounds, new Vector2(.055f, .68f), new Vector2(.345f, .95f), Vector2.zero, Vector2.zero);
        var wordmark = CreateRawImage("Spell Vox", logoBounds, LoadArtwork("SpellVox_Menu_Logo.png"), Vector2.zero, Vector2.one);
        FitArtwork(wordmark, 3f);

        Button resume = CreatePauseAction("Resume", "Продолжить", content, pauseFont, .61f);
        Button settings = CreatePauseAction("Settings", "Настройки", content, pauseFont, .50f);
        Button menu = CreatePauseAction("Return to Main Menu", "В главное меню", content, pauseFont, .39f);
        Button quit = CreatePauseAction("Quit Game", "Выйти из игры", content, pauseFont, .19f);
        UnityEventTools.AddPersistentListener(resume.onClick, controller.Resume);
        UnityEventTools.AddPersistentListener(settings.onClick, controller.OpenSettings);
        UnityEventTools.AddPersistentListener(menu.onClick, controller.AskReturnToMenu);
        UnityEventTools.AddPersistentListener(quit.onClick, controller.AskQuitGame);

        GameObject settingsPanel = SpellVoxSettingsUI.Create(canvas, "Pause Settings Panel");
        var exitDialog = CreateImage("Pause Exit Dialog", pausePanel.transform, Hex("070B15", .70f),
            Vector2.zero, Vector2.one).gameObject;
        GameObject dialogBounds = CreateUIObject("Exit Dialog Bounds", exitDialog.transform);
        SetRect((RectTransform)dialogBounds.transform, new Vector2(.22f, .29f), new Vector2(.78f, .71f), Vector2.zero, Vector2.zero);
        var dialog = CreateRawImage("Exit Artwork", dialogBounds.transform, LoadArtwork("Settings/Exit_Dialog.png"),
            Vector2.zero, Vector2.one);
        FitArtwork(dialog, 650f / 298f);
        var exitTitle = CreatePauseTitle("Выйти из игры?", dialog.transform, pauseFont, 62,
            new Vector2(.10f, .52f), new Vector2(.90f, .86f));

        Button cancel = CreatePauseDialogButton("Cancel Exit", "Отмена", dialog.transform, pauseFont,
            new Vector2(.09f, .15f), new Vector2(.47f, .43f));
        Button confirm = CreatePauseDialogButton("Confirm Exit", "Выйти", dialog.transform, pauseFont,
            new Vector2(.53f, .15f), new Vector2(.91f, .43f));
        UnityEventTools.AddPersistentListener(cancel.onClick, controller.CancelExit);
        UnityEventTools.AddPersistentListener(confirm.onClick, controller.ConfirmExit);

        SetObjectReference(controller, "pausePanel", pausePanel);
        SetObjectReference(controller, "settingsPanel", settingsPanel);
        SetObjectReference(controller, "pauseActions", actions);
        SetObjectReference(controller, "exitDialog", exitDialog);
        SetObjectReference(controller, "resumeButton", resume);
        SetObjectReference(controller, "mainMenuButton", menu);
        SetObjectReference(controller, "quitGameButton", quit);
        SetObjectReference(controller, "cancelExitButton", cancel);
        SetObjectReference(controller, "exitTitle", exitTitle);
        SetObjectReference(controller, "confirmExitLabel", confirm.GetComponentInChildren<TMP_Text>());
        exitDialog.SetActive(false);
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static TMP_Text CreatePauseTitle(string caption, Transform parent, TMP_FontAsset pauseFont,
        float size, Vector2 min, Vector2 max)
    {
        var title = CreateText("Title", parent, caption, size, FontStyles.Normal, Hex("FFDB92"),
            TextAlignmentOptions.Center, min, max, Vector2.zero, Vector2.zero);
        title.font = pauseFont;
        title.enableAutoSizing = true;
        title.fontSizeMin = 12f;
        title.fontSizeMax = size;
        title.raycastTarget = false;
        return title;
    }

    private static Button CreatePauseAction(string name, string caption, Transform parent, TMP_FontAsset pauseFont,
        float center)
    {
        var rect = (RectTransform)CreateUIObject(name, parent).transform;
        SetRect(rect, new Vector2(.075f, center - .039f), new Vector2(.34f, center + .039f), Vector2.zero, Vector2.zero);
        var button = SpellVoxSettingsUI.MenuTextButton(pauseFont, rect, caption, 50, 1f);
        var label = button.GetComponentInChildren<TMP_Text>();
        label.alignment = TextAlignmentOptions.MidlineLeft;
        SetRect(label.rectTransform, new Vector2(.08f, .04f), new Vector2(.95f, .96f), Vector2.zero, Vector2.zero);
        var motion = new SerializedObject(button.GetComponent<MenuActionMotion>());
        motion.FindProperty("normalLabel").colorValue = new Color32(241, 237, 228, 255);
        motion.FindProperty("highlightedLabel").colorValue = new Color32(255, 246, 219, 255);
        motion.ApplyModifiedPropertiesWithoutUndo();
        return button;
    }

    private static Button CreatePauseDialogButton(string name, string caption, Transform parent, TMP_FontAsset pauseFont,
        Vector2 min, Vector2 max)
    {
        var rect = (RectTransform)CreateUIObject(name, parent).transform;
        SetRect(rect, min, max, Vector2.zero, Vector2.zero);
        return SpellVoxSettingsUI.MenuTextButton(pauseFont, rect, caption, 41, .70f);
    }

    private static GameObject CreateCanvas(string name, int sortingOrder)
    {
        GameObject go = new(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return go;
    }

    private static void CreateEventSystem()
    {
        GameObject eventSystem = new("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private static TMP_Text CreateText(string name, Transform parent, string value, float size, FontStyles style, Color color,
        TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = CreateUIObject(name, parent);
        SetRect(go.GetComponent<RectTransform>(), anchorMin, anchorMax, offsetMin, offsetMax);
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    private static Image CreateImage(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = CreateUIObject(name, parent);
        SetRect(go.GetComponent<RectTransform>(), anchorMin, anchorMax, Vector2.zero, Vector2.zero);
        Image image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        rect.localScale = Vector3.one;
    }

    private static void SetObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
    {
        SerializedObject serialized = new(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuPath, true),
            new EditorBuildSettingsScene(LoadingPath, true),
            new EditorBuildSettingsScene(GamePath, true)
        };
    }

    private static void DeleteNamed(string name)
    {
        GameObject existing = GameObject.Find(name);
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        string folder = System.IO.Path.GetFileName(path);
        AssetDatabase.CreateFolder(parent, folder);
    }

    private static Color Hex(string value, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + value, out Color color);
        color.a = alpha;
        return color;
    }
}
