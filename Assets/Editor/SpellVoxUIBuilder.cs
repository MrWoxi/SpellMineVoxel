using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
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
    private const string MenuBackgroundPath = "Assets/Game/UI/Art/SpellVox_Menu_Background.png";

    private static readonly Color Ink = Hex("0B0909");
    private static readonly Color DeepInk = Hex("090607");
    private static readonly Color Panel = Hex("151214", 0.97f);
    private static readonly Color Gold = Hex("D7B56D");
    private static readonly Color GoldMuted = Hex("9A7847");
    private static readonly Color Paper = Hex("F1E7D2");
    private static readonly Color Muted = Hex("A79B8D");
    private static readonly Color Danger = Hex("C87867");

    private static TMP_FontAsset font;
    private static Sprite uiSprite;
    private static Sprite menuBackground;

    [MenuItem("Tools/SpellVox/Rebuild Loading and Pause UI")]
    public static void BuildAll()
    {
        PrepareAssets();
        BuildLoadingScene();
        BuildPauseMenu();
        ConfigureBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("SpellVox UI build complete: Menu, Loading and Pause UI are ready.");
    }

    public static void CapturePreviews()
    {
        PrepareAssets();
        CaptureScene(MenuPath, "/tmp/SpellVox_Menu.png", null);
        CaptureScene(MenuPath, "/tmp/SpellVox_Settings.png", "Settings Panel");
        CaptureScene(LoadingPath, "/tmp/SpellVox_Loading.png", null);
        CaptureScene(GamePath, "/tmp/SpellVox_Pause.png", "Pause Panel");
        Debug.Log("SpellVox previews captured to /tmp.");
    }

    public static void BuildMacPreview()
    {
        const string outputDirectory = "/tmp/SpellVoxPreview";
        const string outputPath = outputDirectory + "/SpellVox.app";
        Directory.CreateDirectory(outputDirectory);

        var enabledScenes = new List<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled)
                enabledScenes.Add(scene.path);
        }

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = enabledScenes.ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"SpellVox preview build failed: {report.summary.result}");

        Debug.Log($"SpellVox macOS preview built: {outputPath}");
    }

    private static void CaptureScene(string scenePath, string outputPath, string panelToActivate)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!string.IsNullOrEmpty(panelToActivate))
        {
            if (panelToActivate.Contains("Settings"))
            {
                GameObject mainActions = FindSceneObject("Main Actions");
                GameObject pausePanel = FindSceneObject("Pause Panel");
                if (mainActions != null)
                    mainActions.SetActive(false);
                if (pausePanel != null)
                    pausePanel.SetActive(false);
            }

            GameObject panel = FindSceneObject(panelToActivate);
            if (panel != null)
                panel.SetActive(true);
        }

        Camera camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        bool temporaryCamera = camera == null;
        if (temporaryCamera)
        {
            GameObject cameraObject = new("Preview Camera", typeof(Camera));
            camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DeepInk;
        }

        const int width = 1440;
        const int height = 810;
        RenderTexture target = new(width, height, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = target;

        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var originalModes = new List<(Canvas canvas, RenderMode mode, Camera worldCamera)>();
        foreach (Canvas canvas in canvases)
        {
            originalModes.Add((canvas, canvas.renderMode, canvas.worldCamera));
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
        }

        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        Texture2D image = new(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        File.WriteAllBytes(outputPath, image.EncodeToPNG());
        RenderTexture.active = previous;

        foreach (var state in originalModes)
        {
            state.canvas.renderMode = state.mode;
            state.canvas.worldCamera = state.worldCamera;
        }

        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(target);
        if (temporaryCamera)
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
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

        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        AssetDatabase.ImportAsset(MenuBackgroundPath, ImportAssetOptions.ForceSynchronousImport);
        if (AssetImporter.GetAtPath(MenuBackgroundPath) is TextureImporter backgroundImporter)
        {
            bool needsImport = backgroundImporter.textureType != TextureImporterType.Sprite ||
                               backgroundImporter.spriteImportMode != SpriteImportMode.Single ||
                               backgroundImporter.mipmapEnabled;
            if (needsImport)
            {
                backgroundImporter.textureType = TextureImporterType.Sprite;
                backgroundImporter.spriteImportMode = SpriteImportMode.Single;
                backgroundImporter.mipmapEnabled = false;
                backgroundImporter.textureCompression = TextureImporterCompression.CompressedHQ;
                backgroundImporter.SaveAndReimport();
            }
        }
        menuBackground = AssetDatabase.LoadAssetAtPath<Sprite>(MenuBackgroundPath);
    }

    private static void BuildMenuScene()
    {
        Scene scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
        DeleteNamed("SpellVox UI");
        DeleteNamed("EventSystem");

        Camera camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (camera != null)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DeepInk;
        }

        GameObject canvasObject = CreateCanvas("SpellVox UI", 0);
        RectTransform canvas = canvasObject.GetComponent<RectTransform>();
        CreateBackdrop(canvas);
        CreateEventSystem();

        GameObject controllerObject = new("Main Menu Controller");
        controllerObject.transform.SetParent(canvas, false);
        MainMenuController controller = controllerObject.AddComponent<MainMenuController>();

        GameObject brand = CreateUIObject("Brand", canvas);
        SetRect(brand.GetComponent<RectTransform>(), new Vector2(0.055f, 0.56f), new Vector2(0.46f, 0.89f), Vector2.zero, Vector2.zero);
        CreateText("Eyebrow", brand.transform, "МАГИЯ ИЗ ОСКОЛКОВ", 16, FontStyles.Bold, Gold, TextAlignmentOptions.Left,
            new Vector2(0f, 0.84f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero).characterSpacing = 5f;
        TMP_Text title = CreateText("Title", brand.transform, "SPELLVOX", 92, FontStyles.Bold, Paper, TextAlignmentOptions.Left,
            new Vector2(0f, 0.34f), new Vector2(1f, 0.86f), Vector2.zero, Vector2.zero);
        title.characterSpacing = 1.5f;
        CreateImage("Title Rule", brand.transform, GoldMuted, new Vector2(0f, 0.32f), new Vector2(0.72f, 0.327f)).raycastTarget = false;
        CreateText("Subtitle", brand.transform, "ARCANE  /  VOXEL  /  ROGUELIKE", 14, FontStyles.Bold, Muted, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 0.12f), new Vector2(0.78f, 0.27f), Vector2.zero, Vector2.zero).characterSpacing = 3f;

        GameObject mainPanel = CreateUIObject("Main Actions", canvas);
        SetRect(mainPanel.GetComponent<RectTransform>(), new Vector2(0.055f, 0.20f), new Vector2(0.39f, 0.55f), Vector2.zero, Vector2.zero);
        mainPanel.AddComponent<CanvasGroup>();
        mainPanel.AddComponent<UIFadeIn>();

        VerticalLayoutGroup layout = mainPanel.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlHeight = false;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.padding = new RectOffset(0, 0, 8, 0);

        CreateText("Section", mainPanel.transform, "ГЛАВНОЕ МЕНЮ", 13, FontStyles.Bold, Muted, TextAlignmentOptions.Left,
            Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(0, 30)).gameObject.AddComponent<LayoutElement>().preferredHeight = 30;

        Button start = CreateMenuButton("Start", mainPanel.transform, "НАЧАТЬ ИГРУ", true);
        Button settings = CreateMenuButton("Settings", mainPanel.transform, "НАСТРОЙКИ", false);
        Button quit = CreateMenuButton("Quit", mainPanel.transform, "ВЫХОД", false, true);
        UnityEventTools.AddPersistentListener(start.onClick, controller.StartGame);
        UnityEventTools.AddPersistentListener(settings.onClick, controller.OpenSettings);
        UnityEventTools.AddPersistentListener(quit.onClick, controller.QuitGame);

        GameObject settingsPanel = SpellVoxSettingsUI.Create(canvas, "Settings Panel");
        settingsPanel.SetActive(false);

        SetObjectReference(controller, "mainPanel", mainPanel);
        SetObjectReference(controller, "settingsPanel", settingsPanel);

        CreateText("Version", canvas, "PRE-ALPHA  /  SPRINT 01", 12, FontStyles.Normal, Hex("817365"), TextAlignmentOptions.BottomLeft,
            new Vector2(0.055f, 0.035f), new Vector2(0.45f, 0.09f), Vector2.zero, Vector2.zero).characterSpacing = 2f;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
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

    private static void CreateBackdrop(RectTransform canvas)
    {
        Image background = CreateImage("Background", canvas, DeepInk, Vector2.zero, Vector2.one);
        background.sprite = menuBackground;
        background.color = menuBackground == null ? DeepInk : Color.white;
        background.preserveAspect = false;
        background.raycastTarget = false;

        CreateImage("Left Veil", canvas, Hex("090607", 0.24f), Vector2.zero, new Vector2(0.49f, 1f)).raycastTarget = false;
        CreateImage("Bottom Shade", canvas, Hex("090607", 0.34f), Vector2.zero, new Vector2(1f, 0.19f)).raycastTarget = false;
        CreateImage("Top Rule", canvas, Hex("D7B56D", 0.28f), new Vector2(0.055f, 0.93f), new Vector2(0.45f, 0.932f)).raycastTarget = false;
    }

    private static Button CreateMenuButton(string name, Transform parent, string label, bool primary, bool danger = false)
    {
        GameObject go = CreateUIObject(name, parent);
        LayoutElement element = go.AddComponent<LayoutElement>();
        element.preferredHeight = 64f;
        Image image = go.AddComponent<Image>();
        image.sprite = uiSprite;
        image.type = Image.Type.Sliced;
        image.color = primary ? Hex("1D1A16", 0.98f) : Hex("121315", 0.96f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = ButtonColors(primary, danger);
        go.AddComponent<UIButtonMotion>();
        Image rail = CreateImage("Gold Rail", go.transform, danger ? Danger : Gold, Vector2.zero, new Vector2(0.008f, 1f));
        rail.raycastTarget = false;
        CreateImage("Bottom Edge", go.transform, Hex("D7B56D", 0.17f), Vector2.zero, new Vector2(1f, 0.025f)).raycastTarget = false;
        TMP_Text text = CreateText("Label", go.transform, label, 17, FontStyles.Bold,
            danger ? Danger : Gold, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-24, 0));
        text.characterSpacing = 4f;
        text.raycastTarget = false;
        return button;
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

    private static ColorBlock ButtonColors(bool primary, bool danger)
    {
        Color baseColor = primary ? Hex("1D1A16") : danger ? Hex("211516") : Hex("121315");
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = baseColor;
        colors.highlightedColor = primary ? Hex("3A3022") : danger ? Hex("3A2220") : Hex("2D2822");
        colors.pressedColor = primary ? Hex("241E17") : danger ? Hex("1B1112") : Hex("0D0E10");
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = Hex("211D1A", 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        return colors;
    }

    private static ColorBlock FilledGoldButtonColors()
    {
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = Gold;
        colors.highlightedColor = Hex("E7CC91");
        colors.pressedColor = GoldMuted;
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = Hex("6B5937", 0.5f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        return colors;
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

    private static GameObject FindSceneObject(string name)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in transforms)
            {
                if (child.name == name)
                    return child.gameObject;
            }
        }
        return null;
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
