using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralTalents.Editor
{
    public static class SkillTreeBuilder
    {
        private const string Root = "Assets/Game/AstralTalents";
        private const string TestScene = "Assets/Game/Scenes/SkillTreeTest.unity";
        private const string FontPath = "Assets/Game/Import/TextMesh Pro/Fonts/LiberationSans.ttf";

        [Serializable] private sealed class Catalog { public Entry[] items; }
        [Serializable] private sealed class Entry
        {
            public string id, parent, shortcut, name, branch, description;
            public float x, y;
            public int maxRank;
            public bool keystone, starting;
        }

        public static string Build()
        {
            var scene = SceneManager.GetSceneByPath(TestScene);
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            if (scene.GetRootGameObjects().Any(go => go.name == "Astral Skill Tree"))
                throw new InvalidOperationException("The Astral canvas is already present in SkillTreeTest.");

            var catalog = JsonUtility.FromJson<Catalog>(Read<TextAsset>("Data/Catalog.json").text);
            if (catalog.items == null || catalog.items.Length != 37 || catalog.items.Select(item => item.id).Distinct().Count() != 37)
                throw new InvalidOperationException("Expected 36 unique skills and the root.");
            ImportSprites();
            var tree = BuildDefinitions(catalog.items);
            var prefab = Read<GameObject>("Prefabs/SkillNode.prefab");
            ConfigureNodePrefab(prefab);
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null || !font.HasCharacter('Я'))
                throw new InvalidOperationException("The UI font must contain Cyrillic glyphs.");

            var root = new GameObject("Astral Skill Tree", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 960);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var background = Image("Screen Background", root.transform, 0, 0, 0, 0, Hex("2E222F"));
            Stretch(background.rectTransform);
            var layout = Rect("Layout", root.transform, 0, 0, 1440, 960);
            var view = root.AddComponent<SkillTreeView>();
            view.tree = tree;

            Image("Astral Title", layout, -438, 413, 450, 68, Color.white, Sprite("Title"));
            view.freePoints = Label("Free Points", layout, font, 407, 423, 144, 32, 29, tree.gold, TextAnchor.MiddleLeft);
            var freeLabel = Label("Free Points Caption", layout, font, 430, 396, 190, 18, 12, tree.closedInk, TextAnchor.MiddleLeft);
            freeLabel.text = "СВОБОДНЫЕ ОЧКИ";
            Image("Counter Divider", layout, 531, 414, 1, 45, Hex("625565"));
            view.keystones = Label("Keystones", layout, font, 623, 423, 145, 32, 29, tree.paper, TextAnchor.MiddleLeft);
            var finalLabel = Label("Keystone Caption", layout, font, 629, 396, 158, 18, 12, tree.closedInk, TextAnchor.MiddleLeft);
            finalLabel.text = "ВЫСШИЕ ТАЛАНТЫ";

            var board = Rect("Talent Map", layout, -185, -12, 954, 794);
            board.localScale = Vector3.one * .99375f;
            Image("Map Border", board, 0, 0, 962, 802, Hex("625565"));
            Image("Chart and Paper", board, 0, 0, 960, 800, Color.white, Sprite("Chart"));
            var edges = Rect("Connections", board, 0, 0, 960, 800).gameObject.AddComponent<SkillConnections>();
            edges.raycastTarget = false;
            view.connections = edges;
            BranchLabel(board, font, "НАТИСК", 0, 377, Hex("F57D4A"));
            BranchLabel(board, font, "ЧУТЬЁ", 418, 8, Hex("8FF8E2"));
            BranchLabel(board, font, "ИМПУЛЬС", 0, -375, Hex("8FD3FF"));
            BranchLabel(board, font, "ОПОРА", -416, 8, Hex("CDDF6C"));

            var nodeRoot = Rect("Nodes", board, 0, 0, 960, 800);
            view.nodes = new SkillTreeView.Node[tree.skills.Length];
            for (int i = 0; i < tree.skills.Length; i++)
            {
                var skill = tree.skills[i];
                var nodeObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, nodeRoot);
                nodeObject.name = skill.id + " · " + skill.displayName;
                ((RectTransform)nodeObject.transform).anchoredPosition = skill.position;
                view.nodes[i] = new SkillTreeView.Node { skill = skill, button = nodeObject.GetComponent<SkillNodeButton>() };
            }

            var panel = Rect("Description Card", layout, 491, -12, 342, 374);
            view.panelFrame = Image("Panel Frame", panel, 0, 0, 342, 374, Color.white, tree.panelFrame);
            view.panelFrame.type = UnityEngine.UI.Image.Type.Sliced;
            var detailContent = Rect("Details", panel, 0, 0, 282, 318);
            view.branch = Label("Branch", detailContent, font, -71, 140, 140, 22, 12, tree.gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            view.status = Label("State", detailContent, font, 87, 140, 108, 22, 13, tree.paper, TextAnchor.MiddleRight);
            Dashes("Top seam", detailContent, 117);
            view.detailStamp = Image("Emblem Paint", detailContent, -108, 64, 62, 62, Color.white, tree.stamp);
            Image("Emblem Ink", detailContent, -108, 64, 62, 62, Color.white, tree.ornament);
            view.detailIcon = Image("Emblem", detailContent, -108, 66, 42, 42, Color.white);
            view.skillName = Label("Name", detailContent, font, 36, 76, 205, 48, 30, tree.paper, TextAnchor.MiddleLeft, FontStyle.Bold);
            view.skillName.resizeTextForBestFit = true;
            view.skillName.resizeTextMinSize = 17;
            view.skillName.resizeTextMaxSize = 30;
            view.skillType = Label("Type", detailContent, font, 36, 40, 205, 18, 13, tree.closedInk, TextAnchor.MiddleLeft);
            view.description = Label("Description", detailContent, font, 0, -6, 282, 69, 16, Hex("C7DCD0"), TextAnchor.UpperLeft);
            view.description.supportRichText = true;
            view.requirement = Label("Prerequisites", detailContent, font, 0, -57, 282, 42, 12, tree.paper, TextAnchor.UpperLeft);
            view.requirement.horizontalOverflow = HorizontalWrapMode.Wrap;
            Dashes("Rank seam", detailContent, -81);
            var rankCaption = Label("Rank Caption", detailContent, font, -62, -99, 158, 18, 11, tree.closedInk, TextAnchor.MiddleLeft);
            rankCaption.text = "УРОВЕНЬ ТАЛАНТА";
            view.rankLabel = Label("Rank", detailContent, font, 120, -99, 42, 20, 15, tree.paper, TextAnchor.MiddleRight);
            view.rankDots = new Image[3];
            for (int i = 0; i < 3; i++)
                view.rankDots[i] = Image("Detail Rank " + (i + 1), detailContent, 66 + i * 11, -99, 7, 7, tree.gold, tree.filledDot);
            Text refundLabel;
            view.refund = Button("Refund", detailContent, font, -121, -137, 40, 41, Hex("625565"), tree.paper, "−", out refundLabel);
            view.buy = Button("Upgrade", detailContent, font, 23, -137, 236, 41, tree.paper, tree.dark, "Улучшить", out view.buyLabel);
            view.buyLabel.alignment = TextAnchor.MiddleLeft;
            Stretch(view.buyLabel.rectTransform);
            view.buyLabel.rectTransform.offsetMin = new Vector2(12, 0);
            view.buyLabel.rectTransform.offsetMax = new Vector2(-30, 0);
            view.costLabel = Label("Purchase Cost", view.buy.transform, font, 98, 0, 23, 24, 14, tree.dark, TextAnchor.MiddleCenter);
            Text resetLabel;
            view.reset = Button("Reset Points", layout, font, 599, -447, 144, 32, Hex("625565"), tree.paper, "Сбросить очки", out resetLabel);
            Footer(layout, font, -657, "Изучен", tree.filledDot, tree.gold);
            Footer(layout, font, -548, "Следующий уровень", tree.emptyDot, tree.closedInk);
            Footer(layout, font, -379, "Дополнительный путь", tree.emptyDot, tree.closedInk);

            if (!scene.GetRootGameObjects().Any(go => go.GetComponent<EventSystem>() != null))
            {
                var input = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            view.PreviewDefault();
            var outputPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(root, Root + "/Prefabs/AstralSkillTree.prefab", InteractionMode.AutomatedAction);
            if (outputPrefab == null) throw new InvalidOperationException("Failed to save the tree prefab.");
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save SkillTreeTest.");
            Selection.activeGameObject = root;
            return "Saved SkillTreeTest with " + tree.skills.Length + " nodes and fully bound controls.";
        }

        private static SkillTreeDefinition BuildDefinitions(Entry[] rows)
        {
            if (!AssetDatabase.IsValidFolder(Root + "/Data/Skills"))
                AssetDatabase.CreateFolder(Root + "/Data", "Skills");
            var byId = new Dictionary<string, SkillDefinition>();
            foreach (var row in rows)
            {
                var path = Root + "/Data/Skills/" + row.id + ".asset";
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
                if (skill == null)
                {
                    skill = ScriptableObject.CreateInstance<SkillDefinition>();
                    AssetDatabase.CreateAsset(skill, path);
                }
                skill.id = row.id;
                skill.displayName = row.name;
                skill.branch = row.branch;
                skill.description = row.description;
                skill.maxRank = row.maxRank;
                skill.position = new Vector2(row.x, row.y);
                skill.isKeystone = row.keystone;
                skill.upgradeCosts = Enumerable.Repeat(1, row.maxRank).ToArray();
                var colors = School(row.branch);
                skill.visual = new SkillVisual
                {
                    icon = Sprite(row.id), face = colors.Item1, ink = colors.Item2,
                    radius = row.parent.Length == 0 ? 39 : row.keystone ? 29 : 26,
                    iconSize = row.parent.Length == 0 ? 48 : row.keystone ? 34 : 32
                };
                byId.Add(row.id, skill);
            }

            foreach (var row in rows)
            {
                var skill = byId[row.id];
                skill.primaryParent = row.parent.Length > 0 ? byId[row.parent] : null;
                skill.alternativeParents = row.shortcut.Length > 0
                    ? new[] { byId[row.shortcut] } : Array.Empty<SkillDefinition>();
                EditorUtility.SetDirty(skill);
            }

            const string treePath = Root + "/Data/AstralTree.asset";
            var tree = AssetDatabase.LoadAssetAtPath<SkillTreeDefinition>(treePath);
            if (tree == null)
            {
                tree = ScriptableObject.CreateInstance<SkillTreeDefinition>();
                AssetDatabase.CreateAsset(tree, treePath);
            }
            tree.skills = rows.Select(row => byId[row.id]).ToArray();
            tree.startingSkills = rows.Where(row => row.starting).Select(row => byId[row.id]).ToArray();
            tree.stamp = Sprite("Stamp");
            tree.ornament = Sprite("StampInk");
            tree.outline = Sprite("StampOutline");
            tree.emptyDot = Sprite("DotEmpty");
            tree.filledDot = Sprite("DotFill");
            tree.lockIcon = Sprite("Lock");
            tree.panelFrame = Sprite("Panel");
            EditorUtility.SetDirty(tree);
            return tree;
        }

        private static void ConfigureNodePrefab(GameObject prefab)
        {
            var prefabPath = AssetDatabase.GetAssetPath(prefab);
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                contents.transform.Find("Lock").GetComponent<Image>().sprite = Sprite("Lock");
                contents.transform.Find("Cost").GetComponent<Image>().sprite = Sprite("Cost");
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        private static void ImportSprites()
        {
            foreach (string file in Directory.GetFiles(Root + "/Art", "*.png"))
            {
                string path = file.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                    throw new InvalidOperationException("Texture not imported: " + path);
                var isPanel = Path.GetFileNameWithoutExtension(path) == "Panel";
                Vector4 border = isPanel ? new Vector4(26, 26, 26, 26) : Vector4.zero;
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.spriteBorder = border;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
        }

        private static Sprite Sprite(string name) => Read<Sprite>("Art/" + name + ".png");

        private static T Read<T>(string relative) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + "/" + relative);
            if (asset == null) throw new InvalidOperationException("Missing asset: " + relative);
            return asset;
        }

        private static Tuple<Color, Color> School(string branch)
        {
            switch (branch)
            {
                case "Натиск": return Tuple.Create(Hex("CD683D"), Hex("FDCBB0"));
                case "Чутьё": return Tuple.Create(Hex("0B8A8F"), Hex("C7DCD0"));
                case "Импульс": return Tuple.Create(Hex("4D65B4"), Hex("C7DCD0"));
                case "Опора": return Tuple.Create(Hex("676633"), Hex("CDDF6C"));
                default: return Tuple.Create(Hex("9E4539"), Hex("FBB954"));
            }
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Image Image(string name, Transform parent, float x, float y, float w, float h, Color color, Sprite sprite = null)
        {
            var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(string name, Transform parent, Font font, float x, float y, float w, float h,
            int size, Color ink, TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = ink;
            label.fontStyle = style;
            label.alignment = anchor;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private static Button Button(string name, Transform parent, Font font, float x, float y, float w, float h,
            Color fill, Color ink, string value, out Text label)
        {
            var image = Image(name, parent, x, y, w, h, Color.white, Sprite("Cost"));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = fill;
            colors.highlightedColor = Color.Lerp(fill, Color.white, .18f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(fill, Color.black, .16f);
            colors.disabledColor = Hex("625565");
            button.colors = colors;
            button.targetGraphic = image;
            label = Label("Label", image.transform, font, 0, 0, w - 4, h, 14, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.text = value;
            return button;
        }

        private static void Stretch(RectTransform target)
        {
            target.anchorMin = Vector2.zero;
            target.anchorMax = Vector2.one;
            target.offsetMin = target.offsetMax = Vector2.zero;
        }

        private static void Dashes(string name, Transform parent, float y)
        {
            var row = Rect(name, parent, 0, y, 282, 1);
            for (int i = 0; i < 47; i++)
                Image("Dash " + (i + 1), row, -139 + i * 6, 0, 3.8f, 1, Hex("625565"));
        }

        private static void Footer(Transform parent, Font font, float x, string text, Sprite dot, Color color)
        {
            Image(text + " Mark", parent, x, -446, 8, 8, color, dot);
            Label(text, parent, font, x + 84, -446, 148, 18, 12, Hex("C7DCD0"), TextAnchor.MiddleLeft).text = text;
        }

        private static void BranchLabel(Transform parent, Font font, string title, float x, float y, Color color)
        {
            Label(title, parent, font, x, y, 110, 22, 13, color, TextAnchor.MiddleCenter, FontStyle.Bold).text = title;
        }
    }
}
