using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

internal static class SpellVoxSettingsUI
{
    private static readonly Color Ink = new Color32(24, 23, 31, 255);
    private static readonly Color Slate = new Color32(42, 54, 76, 255);
    private static readonly Color Steel = new Color32(140, 155, 181, 255);
    private static readonly Color Paper = new Color32(241, 233, 216, 255);
    private static readonly Color Gold = new Color32(248, 207, 130, 255);
    private static readonly Color Muted = new Color32(173, 186, 211, 255);
    private static readonly Color Line = new Color32(167, 179, 206, 45);

    internal const string PrefabPath = "Assets/Game/UI/Settings Panel.prefab";
    private const string FontPath = "Assets/Game/UI/Fonts/AlegreyaSans Settings.asset";

    public static GameObject Create(Transform parent, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var instance = prefab == null ? Build(parent, name) : (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = name;
        return instance;
    }

    internal static void RebuildPrefab()
    {
        var parent = new GameObject("Settings staging", typeof(RectTransform)) { layer = 5 };
        try
        {
            var settings = Build(parent.transform, "Settings Panel");
            PrefabUtility.SaveAsPrefabAsset(settings, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(parent);
        }
    }

    private static GameObject Build(Transform parent, string name)
    {
        var font = GetFont();
        var rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var arrow = LoadSprite("Value_Arrow");
        var root = Rect(name, parent, 0, 0, 1, 1);
        root.gameObject.SetActive(false);
        var controller = root.gameObject.AddComponent<SettingsController>();
        Image(root, new Color32(7, 11, 20, 218)).raycastTarget = true;

        // Scale the artwork and all its controls together, with room for both side buttons.
        var bounds = Rect("Settings Bounds", root, .145f, .105f, .855f, .895f);
        var panel = Rect("Painted Panel", bounds, 0, 0, 1, 1);
        var fit = panel.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 1396f / 854f;
        var artwork = new[] { LoadSprite("Settings_Panel"), LoadSprite("Settings_Panel_Controls") };
        var paintedPanel = Image(panel, Color.white, artwork[0]);
        var settingsContent = panel.gameObject.AddComponent<CanvasGroup>();

        var fields = new SerializedObject(controller);
        Set(fields, "settingsContent", settingsContent);
        Set(fields, "panel", paintedPanel);
        SetArray(fields, "tabArtwork", artwork);
        var tabs = new Button[2];
        var tabLabels = new TMP_Text[2];
        var pages = new GameObject[2];
        var contrastSurfaces = new Graphic[8];
        string[] titles = { "Настройки игры", "Управление" };
        for (int i = 0; i < tabs.Length; i++)
        {
            float left = .055f + i * .29f;
            tabs[i] = Button(font, null, Rect(titles[i], panel, left, .905f, left + .258f, .992f),
                titles[i], 32, Color.clear, i == 0 ? Gold : Muted);
            tabLabels[i] = tabs[i].GetComponentInChildren<TMP_Text>();
            tabs[i].transition = Selectable.Transition.None;
            var focusLine = Image(Rect("Tab Focus", tabs[i].transform, .18f, .12f, .82f, .15f), Color.clear);
            tabs[i].targetGraphic = focusLine;
            var colors = Feedback();
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color32(248, 207, 130, 145);
            colors.selectedColor = new Color32(248, 207, 130, 196);
            colors.pressedColor = Gold;
            focusLine.color = Color.white;
            focusLine.canvasRenderer.SetColor(Color.clear);
            tabs[i].colors = colors;
            tabs[i].transition = Selectable.Transition.ColorTint;
            pages[i] = Rect(titles[i] + " — параметры", panel, 0, 0, 1, 1).gameObject;
            UnityEventTools.AddIntPersistentListener(tabs[i].onClick, controller.SwitchTab, i);
        }

        SetArray(fields, "tabs", tabs);
        SetArray(fields, "tabLabels", tabLabels);
        SetArray(fields, "pages", pages);

        var graphics = Section(font, pages[0].transform, "Графика", 0, contrastSurfaces);
        Set(fields, "resolution", Dropdown(font, rounded, arrow, Row(font, graphics, "Разрешение", 0), controller.ChangeDisplay));
        Set(fields, "quality", Dropdown(font, rounded, arrow, Row(font, graphics, "Качество", 1), controller.ChangeDisplay));
        Set(fields, "fullscreenToggle", Check(font, rounded, graphics, "Во весь экран", 2, controller.ChangeDisplay));

        var sound = Section(font, pages[0].transform, "Звук", 1, contrastSurfaces);
        ConnectSlider(font, rounded, fields, sound, "Общая громкость", "volume", 0, 0f, 1f, controller.ChangeAudio);
        ConnectSlider(font, rounded, fields, sound, "Музыка", "music", 1, 0f, 1f, controller.ChangeAudio);
        ConnectSlider(font, rounded, fields, sound, "Эффекты и интерфейс", "effects", 2, 0f, 1f, controller.ChangeAudio);

        var motion = Section(font, pages[0].transform, "Анимация меню", 2, contrastSurfaces);
        Set(fields, "clouds", Check(font, rounded, motion, "Движение облаков", 0, controller.ChangeInterface));
        Set(fields, "mist", Check(font, rounded, motion, "Движение тумана", 1, controller.ChangeInterface));
        var appearance = Section(font, pages[0].transform, "Интерфейс", 3, contrastSurfaces);
        Set(fields, "contrast", Check(font, rounded, appearance, "Повышенный контраст", 0, controller.ChangeInterface));

        var camera = Section(font, pages[1].transform, "Камера", 4, contrastSurfaces);
        ConnectSlider(font, rounded, fields, camera, "Чувствительность мыши", "sensitivity", 0, .05f, 1f, controller.ChangeLook);
        ConnectSlider(font, rounded, fields, camera, "Угол обзора", "fieldOfView", 1,
            SettingsStorage.MinFieldOfView, SettingsStorage.MaxFieldOfView, controller.ChangeLook, true);
        Set(fields, "invertYToggle", Check(font, rounded, camera, "Инверсия оси Y", 2, controller.ChangeLook));
        var move = Section(font, pages[1].transform, "Движение", 5, contrastSurfaces);
        AddKey(font, rounded, move, 0, "Ходьба", "WASD / стрелки");
        AddKey(font, rounded, move, 1, "Прыжок", "Пробел");
        AddKey(font, rounded, move, 2, "Переключить полёт", "Дважды пробел");
        var wand = Section(font, pages[1].transform, "Жезл", 6, contrastSurfaces);
        AddKey(font, rounded, wand, 0, "Выстрел", "ЛКМ");
        AddKey(font, rounded, wand, 1, "Непрерывный огонь", "Зажать ЛКМ");
        var menu = Section(font, pages[1].transform, "Меню", 7, contrastSurfaces);
        AddKey(font, rounded, menu, 0, "Пауза", "Esc");
        AddKey(font, rounded, menu, 1, "Перемещение по пунктам", "Стрелки");

        SetArray(fields, "contrastSurfaces", contrastSurfaces);

        var reset = Button(font, rounded, Rect("По умолчанию", panel, .047f, .024f, .195f, .083f),
            "По умолчанию", 23, Slate, Paper);
        UnityEventTools.AddPersistentListener(reset.onClick, controller.RestoreDefaults);
        var backArt = Rect("Return Banner", panel, -.193f, .065f, .009f, .171f);
        var back = ArtworkButton(font, backArt, "Назад", "Вернуться", LoadSprite("Return_Banner"),
            .04f, .095f, .89f, .755f, 27);
        UnityEventTools.AddPersistentListener(back.onClick, controller.RequestBack);

        var quitArt = Rect("Exit Flame", panel, .67f, -.018f, 1.105f, .280f);
        var quit = ArtworkButton(font, quitArt, "Выйти из игры", "Выйти из игры", LoadSprite("Exit_Flame"),
            .36f, .010f, .96f, .240f, 32, glowTexture: "Exit_Flame_Glow");
        Set(fields, "quitButton", quit);
        UnityEventTools.AddPersistentListener(quit.onClick, controller.AskQuit);

        var confirm = Rect("Подтверждение выхода", root, 0, 0, 1, 1);
        var overlayCanvas = confirm.gameObject.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 16000;
        confirm.gameObject.AddComponent<GraphicRaycaster>();
        Image(confirm, new Color32(4, 8, 17, 200)).raycastTarget = true;
        var dialogBounds = Rect("Dialogue Bounds", confirm, .24f, .31f, .76f, .69f);
        var dialog = Rect("Диалог", dialogBounds, 0, 0, 1, 1);
        var dialogFit = dialog.gameObject.AddComponent<AspectRatioFitter>();
        dialogFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        dialogFit.aspectRatio = 650f / 298f;
        Image(dialog, Color.white, LoadSprite("Exit_Dialog")).raycastTarget = true;
        Label(font, Rect("Title", dialog, .06f, .51f, .94f, .87f), "Выйти из игры?", 43, Gold, TextAlignmentOptions.Center);
        var cancel = MenuTextButton(font, Rect("Отмена", dialog, .11f, .15f, .43f, .44f), "Отмена", 30, .86f);
        var exit = MenuTextButton(font, Rect("Выйти", dialog, .56f, .15f, .88f, .44f), "Выйти", 30, .86f);
        UnityEventTools.AddPersistentListener(cancel.onClick, controller.CancelQuit);
        UnityEventTools.AddPersistentListener(exit.onClick, controller.ConfirmQuit);
        Set(fields, "quitDialog", confirm.gameObject);
        Set(fields, "cancelQuitButton", cancel);
        confirm.gameObject.SetActive(false);

        fields.ApplyModifiedPropertiesWithoutUndo();
        pages[1].SetActive(false);
        return root.gameObject;
    }

    private static RectTransform Section(TMP_FontAsset font, Transform parent, string name, int index, Graphic[] contrastSurfaces)
    {
        float left = index % 2 == 0 ? .0355f : .508f;
        float top = index % 4 < 2 ? .798f : .442f;
        var section = Rect(name, parent, left, top - .337f, left + .458f, top);
        var surface = Image(Rect("Contrast", section, .016f, .018f, .984f, .982f), new Color32(10, 15, 25, 255));
        contrastSurfaces[index] = surface;
        surface.enabled = false;
        Label(font, Rect("Heading", section, .03f, .752f, .97f, .97f), name, 32, Gold, TextAlignmentOptions.Center);
        return section;
    }

    private static RectTransform Row(TMP_FontAsset font, Transform parent, string name, int index, bool showLabel = true)
    {
        float top = .742f - index * .167f;
        var row = Rect(name, parent, .047f, top - .161f, .953f, top);
        if (showLabel)
            Label(font, Rect("Label", row, 0, 0, .468f, 1), name, 23, Paper);
        return row;
    }

    private static Toggle Check(TMP_FontAsset font, Sprite rounded, Transform parent, string title, int index, UnityAction<bool> edit)
    {
        var row = Row(font, parent, title, index, false);
        Image(row, Color.clear).raycastTarget = true;
        var bounds = Rect("Check Bounds", row, 0, .20f, .075f, .80f);
        var tile = Image(Rect("Check Box", bounds, 0, 0, 1, 1), Steel, rounded);
        var fit = tile.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 1f;
        Image(Rect("Inset", tile.transform, .09f, .09f, .91f, .91f), Slate);
        var diamond = Rect("Checkmark", tile.transform, .28f, .28f, .72f, .72f);
        diamond.localRotation = Quaternion.Euler(0, 0, 45);
        var toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = tile;
        toggle.colors = Feedback();
        toggle.toggleTransition = UnityEngine.UI.Toggle.ToggleTransition.None;
        toggle.graphic = Image(diamond, Gold);
        Label(font, Rect("Label", row, .078f, 0, 1, 1), title, 23, Paper);
        UnityEventTools.AddPersistentListener(toggle.onValueChanged, edit);
        return toggle;
    }

    private static void AddKey(TMP_FontAsset font, Sprite rounded, Transform section, int index, string action, string key)
    {
        var row = Row(font, section, action, index);
        Image(Rect("Divider", row, 0, 0, 1, .025f), Line);
        var tile = Rect(key, row, .65f, .08f, 1f, .92f);
        Image(tile, Slate, rounded);
        Label(font, Rect("Key Label", tile, .045f, 0, .955f, 1), key, 20, Gold, TextAlignmentOptions.Center);
    }

    private static TMP_Dropdown Dropdown(TMP_FontAsset font, Sprite rounded, Sprite arrow, RectTransform row, UnityAction<int> edit)
    {
        var resources = new TMP_DefaultControls.Resources
        {
            standard = rounded,
            background = rounded,
            inputField = rounded,
            mask = rounded,
            dropdown = arrow,
            checkmark = arrow
        };
        var go = TMP_DefaultControls.CreateDropdown(resources);
        go.name = "Dropdown";
        var rect = (RectTransform)go.transform;
        rect.SetParent(row, false);
        rect.anchorMin = new Vector2(.474f, .061f);
        rect.anchorMax = new Vector2(1f, .939f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = row.gameObject.layer;

        var dropdown = go.GetComponent<TMP_Dropdown>();
        dropdown.targetGraphic.color = Slate;
        dropdown.colors = Feedback();
        dropdown.template.GetComponent<Image>().color = Slate;
        dropdown.template.sizeDelta = new Vector2(0, 180);
        var arrowIcon = rect.Find("Arrow").GetComponent<Image>();
        arrowIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
        arrowIcon.raycastTarget = false;
        arrowIcon.rectTransform.sizeDelta = new Vector2(13, 13);
        foreach (TMP_Text label in new[] { dropdown.captionText, dropdown.itemText })
        {
            label.font = font;
            label.fontSharedMaterial = font.material;
            label.color = Gold;
            label.fontSize = 21;
            label.enableAutoSizing = true;
            label.fontSizeMin = 13;
            label.fontSizeMax = 21;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
        }

        dropdown.captionText.rectTransform.offsetMin = new Vector2(9, 0);
        dropdown.captionText.rectTransform.offsetMax = new Vector2(-24, 0);
        var item = dropdown.itemText.GetComponentInParent<Toggle>(true);
        ((RectTransform)item.transform).sizeDelta = new Vector2(0, 37f);
        item.targetGraphic.color = new Color32(47, 62, 86, 255);
        item.graphic.color = Gold;
        item.colors = Feedback();
        dropdown.ClearOptions();
        UnityEventTools.AddPersistentListener(dropdown.onValueChanged, edit);
        return dropdown;
    }

    private static Button ArtworkButton(TMP_FontAsset font, RectTransform artwork, string name, string caption, Sprite sprite,
        float left, float bottom, float right, float top, float fontSize, string glowTexture = null)
    {
        Image(artwork, Color.white, sprite);
        var rect = Rect(name, artwork, left, bottom, right, top);
        if (glowTexture == null)
        {
            var button = MenuTextButton(font, rect, caption, fontSize, .46f);
            // Keep the label and glow inset while making the full banner clickable.
            Vector2 inset = rect.anchorMin;
            Vector2 size = rect.anchorMax - inset;
            foreach (RectTransform visual in rect)
            {
                visual.anchorMin = inset + Vector2.Scale(size, visual.anchorMin);
                visual.anchorMax = inset + Vector2.Scale(size, visual.anchorMax);
            }
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return button;
        }

        var glow = Rect("Flame Glow", artwork, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
        glow.texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/UI/Art/Settings/{glowTexture}.png");
        glow.transform.SetSiblingIndex(rect.GetSiblingIndex());
        return MenuTextButton(font, rect, caption, fontSize, .36f, glow);
    }

    internal static Button MenuTextButton(TMP_FontAsset font, RectTransform rect, string title, float size, float opacity,
        RawImage artworkGlow = null)
    {
        var button = Button(font, null, rect, title, size, Color.clear, Paper);
        button.transition = Selectable.Transition.None;
        var highlight = artworkGlow;
        if (highlight == null)
        {
            highlight = Rect("Golden Hover", rect, -.025f, -.06f, 1.15f, 1.06f).gameObject.AddComponent<RawImage>();
            highlight.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/UI/Art/MenuMotion/Action_Highlight.png");
            highlight.transform.SetAsFirstSibling();
        }
        highlight.color = Color.clear;
        highlight.raycastTarget = false;

        var motion = new SerializedObject(button.gameObject.AddComponent<MenuActionMotion>());
        Set(motion, "highlight", highlight);
        Set(motion, "label", button.GetComponentInChildren<TMP_Text>());
        motion.FindProperty("normalLabel").colorValue = Paper;
        motion.FindProperty("highlightedLabel").colorValue = new Color32(255, 222, 129, 255);
        motion.FindProperty("highlightOpacity").floatValue = opacity;
        motion.FindProperty("slideHighlight").boolValue = artworkGlow == null;
        motion.ApplyModifiedPropertiesWithoutUndo();
        return button;
    }

    private static void ConnectSlider(TMP_FontAsset font, Sprite rounded, SerializedObject fields,
        Transform parent, string caption, string property, int rowIndex, float min, float max,
        UnityAction<float> edit, bool wholeNumbers = false)
    {
        var row = Row(font, parent, caption, rowIndex);
        var rect = Rect("Slider", row, .475f, .195f, .855f, .805f);
        Image(rect, Color.clear).raycastTarget = true;
        var slider = rect.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = wholeNumbers;
        Image(Rect("Track", rect, 0, .43f, 1, .57f), new Color32(71, 66, 72, 255), rounded);
        var fillArea = Rect("Fill Area", rect, .02f, .43f, .98f, .57f);
        slider.fillRect = Image(Rect("Fill", fillArea, 0, 0, 1, 1), Gold).rectTransform;
        var handleArea = Rect("Handle Area", rect, .02f, 0, .98f, 1);
        var handle = Image(Rect("Handle", handleArea, 0, .325f, 0, .675f), Gold, rounded);
        handle.rectTransform.sizeDelta = new Vector2(13, 0);
        handle.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.colors = Feedback();
        var value = Label(font, Rect("Value", row, .874f, .06f, 1f, .94f), "", 22, Muted, TextAlignmentOptions.MidlineRight);
        UnityEventTools.AddPersistentListener(slider.onValueChanged, edit);
        Set(fields, property + "Slider", slider);
        Set(fields, property + "Value", value);
    }

    private static Button Button(TMP_FontAsset font, Sprite rounded, RectTransform rect, string text,
        float size, Color background, Color foreground)
    {
        var image = Image(rect, background.a == 0f ? Color.clear : Color.white, rounded);
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = Feedback();
        colors.normalColor = background;
        colors.highlightedColor = Color.Lerp(background, Paper, .24f);
        colors.selectedColor = Color.Lerp(background, Muted, .23f);
        colors.pressedColor = Color.Lerp(background, Ink, .26f);
        button.colors = colors;
        image.canvasRenderer.SetColor(background);
        Label(font, Rect("Label", rect, .05f, .04f, .95f, .96f), text, size, foreground, TextAlignmentOptions.Center);
        AddButtonAudio(button);
        return button;
    }

    private static void AddButtonAudio(Button button)
    {
        var audio = new SerializedObject(button.gameObject.AddComponent<AudioButton>());
        Set(audio, "HoverFx", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Sounds/ui_hover.mp3"));
        Set(audio, "ClickFx", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Sounds/ui_click.mp3"));
        audio.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite LoadSprite(string name)
    {
        string path = "Assets/Game/UI/Art/Settings/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != Vector4.zero)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.zero;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static ColorBlock Feedback() => new()
    {
        normalColor = Color.white,
        highlightedColor = new Color32(222, 243, 255, 255),
        selectedColor = new Color32(202, 231, 255, 255),
        pressedColor = new Color32(203, 170, 125, 255),
        disabledColor = new Color32(150, 150, 150, 120),
        colorMultiplier = 1f,
        fadeDuration = .14f
    };

    private static RectTransform Rect(string name, Transform parent, float l, float b, float r, float t)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(l, b);
        rect.anchorMax = new Vector2(r, t);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image Image(RectTransform rect, Color color, Sprite sprite = null)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Label(TMP_FontAsset font, RectTransform rect, string text, float size,
        Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.color = color;
        label.alignment = alignment;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        label.fontSharedMaterial = font.material;
        return label;
    }

    private static void Set(SerializedObject obj, string name, UnityEngine.Object value) =>
        obj.FindProperty(name).objectReferenceValue = value;

    private static void SetArray(SerializedObject obj, string name, UnityEngine.Object[] values)
    {
        var array = obj.FindProperty(name);
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    internal static TMP_FontAsset GetFont()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null)
            return font;

        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/UI/Fonts/AlegreyaSans-Bold.ttf");
        font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        const string extraGlyphs = "Ёё‹›×°";
        uint[] glyphs = new uint[95 + 64 + extraGlyphs.Length];
        for (int i = 0; i < 95; i++)
            glyphs[i] = (uint)(32 + i);
        for (int i = 0; i < 64; i++)
            glyphs[95 + i] = (uint)(0x410 + i);
        for (int i = 0; i < extraGlyphs.Length; i++)
            glyphs[159 + i] = extraGlyphs[i];

        if (!font.TryAddCharacters(glyphs, out uint[] missing))
            throw new InvalidOperationException("Missing settings font glyphs: " + string.Join(", ", missing));
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.name = "Alegreya Sans Settings";
        font.material.name = font.name + " Material";
        font.atlasTexture.name = font.name + " Atlas";
        AssetDatabase.CreateAsset(font, FontPath);
        AssetDatabase.AddObjectToAsset(font.material, font);
        AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
        EditorUtility.SetDirty(font);
        return font;
    }
}
