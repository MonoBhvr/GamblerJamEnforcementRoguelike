using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class GameUIBuilder
{
    private const string BorderPath = "Assets/Sprites/UI/Border.png";
    private const string CardPath = "Assets/Prefabs/UI/CharacterCard.prefab";
    private const string GameUIPath = "Assets/Resources/UI/GameUI.prefab";
    private const string TitleScenePath = "Assets/Scenes/Title.unity";
    private const string ConfigPath = "Assets/Resources/GameFlowConfig.asset";
    private const string EssentialsPath = "Assets/Prefabs/Essentials.prefab";

    private static readonly Color Background = new Color(0.04f, 0.05f, 0.09f, 0.38f);
    private static readonly Color Gold = new Color(0.89f, 0.72f, 0.4f);
    private const float HeadingSize = 120f;
    private const float ButtonSize = 38f;
    private const float ButtonWidth = 300f;
    private const float ButtonHeight = 100f;
    private static readonly Color Crimson = new Color(0.78f, 0.28f, 0.28f);
    private static readonly Color Cream = new Color(0.93f, 0.9f, 0.84f);

    private static TMP_FontAsset _bold;
    private static TMP_FontAsset _semiBold;
    private static TMP_FontAsset _medium;

    private static TMP_FontAsset FontAsset(string name)
    {
        string path = "Assets/Fonts/" + name + " SDF.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null)
            return existing;

        var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/" + name + ".ttf");
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        asset.name = name + " SDF";
        AssetDatabase.CreateAsset(asset, path);
        asset.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        foreach (Texture2D atlas in asset.atlasTextures)
        {
            atlas.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
        }
        string ascii = "";
        for (char c = ' '; c <= '~'; c++)
            ascii += c;
        asset.TryAddCharacters(ascii, out _);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    [MenuItem("Tools/Game Flow/Build UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Build UI", "Exit play mode first.", "OK");
            return;
        }

        Sprite border = EnsureBorder();
        _bold = FontAsset("Inter_24pt-Bold");
        _semiBold = FontAsset("Inter_28pt-SemiBold");
        _medium = FontAsset("Inter_28pt-Medium");
        UpdateConfig();
        CharacterCardView card = BuildCard(border);
        BuildGameUI(border);
        BuildTitleScene(border, card);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("GameUIBuilder: UI built.");
    }

    private static Sprite EnsureBorder()
    {
        if (File.Exists(BorderPath))
            AssetDatabase.DeleteAsset(BorderPath);

        Directory.CreateDirectory(Path.GetDirectoryName(BorderPath));
        const int size = 12;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color edge = new Color(0.72f, 0.6f, 0.4f, 1f);
        Color fill = new Color(0.075f, 0.08f, 0.12f, 1f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                texture.SetPixel(x, y, x < 2 || y < 2 || x >= size - 2 || y >= size - 2 ? edge : fill);
        texture.Apply();
        File.WriteAllBytes(BorderPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(BorderPath);

        var importer = (TextureImporter)AssetImporter.GetAtPath(BorderPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.spriteBorder = new Vector4(3f, 3f, 3f, 3f);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(BorderPath);
    }

    private static void UpdateConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<GameFlowConfig>(ConfigPath);
        var essentials = AssetDatabase.LoadAssetAtPath<GameObject>(EssentialsPath);
        var characters = essentials.GetComponentInChildren<CharacterManager>(true);
        var sim = essentials.GetComponentInChildren<GameSimulationController>(true);
        var resonance = essentials.GetComponentInChildren<ResonanceManager>(true);

        var entries = new List<CharacterEntry>();
        foreach (CharacterSO character in characters.characters)
        {
            if (character == null)
                continue;
            var entry = new CharacterEntry { character = character };
            if (character.walkClip < sim.spriteClips.Length)
            {
                SpriteClip clip = sim.spriteClips[character.walkClip];
                Texture2D sheet = clip.textureSlice < sim.spriteSheets.Length ? sim.spriteSheets[clip.textureSlice] : null;
                if (sheet != null)
                {
                    entry.portraitSheet = sheet;
                    entry.portraitRect = new Rect(clip.baseUVOffset.x * sheet.width, clip.baseUVOffset.y * sheet.height,
                        clip.cellUVSize.x * sheet.width, clip.cellUVSize.y * sheet.height);
                }
            }
            foreach (ResonanceIconSlot slot in resonance.iconSlots)
                if (slot != null && slot.id == character.baseResonance)
                {
                    entry.accent = slot.gaugeColor;
                    if (slot.sprites != null && slot.sprites.Length > 0)
                        entry.resonanceIcon = slot.sprites[0];
                }
            entries.Add(entry);
        }

        config.entries = entries.ToArray();
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
    }

    private static Sprite Slice(string path, string name)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First(s => s.name == name);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Center(RectTransform rect, Vector2 position, Vector2 size)
    {
        Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
    }

    private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string value, float size, Color color, TMP_FontAsset font = null)
    {
        RectTransform rect = NewRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font != null ? font : _bold;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static Button NewButton(string name, Transform parent, Sprite border, string label, float fontSize)
    {
        RectTransform rect = NewRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = border;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.6f;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = new ColorBlock
        {
            normalColor = new Color(0.85f, 0.85f, 0.85f),
            highlightedColor = Color.white,
            pressedColor = new Color(0.6f, 0.58f, 0.55f),
            selectedColor = new Color(0.85f, 0.85f, 0.85f),
            disabledColor = new Color(0.4f, 0.4f, 0.4f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f
        };
        TextMeshProUGUI text = NewText("Label", rect, label, fontSize, Cream);
        Stretch(text.rectTransform, 8f, 8f, 8f, 8f);
        return button;
    }

    private static LayoutElement Element(GameObject go, float width, float height)
    {
        var element = go.AddComponent<LayoutElement>();
        element.preferredWidth = width;
        element.preferredHeight = height;
        return element;
    }

    private static Canvas NewCanvas(string name, Transform parent, int order, Vector2 reference, float match, bool raycaster)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = match;
        if (raycaster)
            go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static CharacterCardView BuildCard(Sprite border)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CardPath));
        Sprite smallDisc = Slice("Assets/Resources/UI/ui_Small.png", "ui_Small_1");
        Sprite smallRing = Slice("Assets/Resources/UI/ui_Small.png", "ui_Small_0");

        RectTransform root = NewRect("CharacterCard", null);
        var rootImage = root.gameObject.AddComponent<Image>();
        rootImage.sprite = border;
        rootImage.type = Image.Type.Sliced;
        rootImage.pixelsPerUnitMultiplier = 1.6f;
        rootImage.raycastTarget = true;
        root.sizeDelta = new Vector2(380f, 600f);
        Element(root.gameObject, 380f, 600f);
        var view = root.gameObject.AddComponent<CharacterCardView>();

        RectTransform inner = NewRect("Inner", root);
        Stretch(inner, 8f, 116f, 8f, 8f);
        inner.gameObject.AddComponent<RectMask2D>();
        Image backdrop = NewImage("Backdrop", inner, null, new Color(0.085f, 0.095f, 0.15f, 1f));
        backdrop.raycastTarget = true;
        Stretch(backdrop.rectTransform);

        Image portrait = NewImage("Portrait", inner, null, Color.white);
        portrait.preserveAspect = true;
        Place(portrait.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f),
            new Vector2(330f, 330f));

        Image band = NewImage("Band", inner, null, new Color(0.2f, 0.2f, 0.28f, 1f));
        view.band = band;
        Place(band.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f),
            new Vector2(700f, 100f));
        band.rectTransform.localEulerAngles = new Vector3(0f, 0f, -8f);
        TextMeshProUGUI nameText = NewText("Name", band.transform, "NAME", 52f, Cream);
        Stretch(nameText.rectTransform);
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 24f;
        nameText.fontSizeMax = 52f;
        nameText.margin = new Vector4(180f, 0f, 180f, 0f);

        RectTransform badge = NewRect("Resonance", inner);
        Place(badge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(58f, -58f), new Vector2(84f, 84f));
        NewImage("Disc", badge, smallDisc, Color.white);
        Stretch((RectTransform)badge.Find("Disc"));
        Image icon = NewImage("Icon", badge, null, Color.white);
        icon.preserveAspect = true;
        Center(icon.rectTransform, Vector2.zero, new Vector2(68f, 68f));
        NewImage("Ring", badge, smallRing, Color.white);
        Stretch((RectTransform)badge.Find("Ring"));

        TextMeshProUGUI wip = NewText("Wip", inner, "WIP", 30f, Gold, _semiBold);
        Place(wip.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f),
            new Vector2(120f, 40f));
        wip.alignment = TextAlignmentOptions.TopRight;

        Button select = NewButton("SelectButton", root, border, "SELECT", ButtonSize);
        Place((RectTransform)select.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f),
            new Vector2(-32f, 84f));

        view.portrait = portrait;
        view.resonanceIcon = icon;
        view.nameText = nameText;
        view.wipTag = wip.gameObject;
        view.selectButton = select;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root.gameObject, CardPath);
        Object.DestroyImmediate(root.gameObject);
        return saved.GetComponent<CharacterCardView>();
    }

    private static GameObject NewPanel(string name, Transform parent, Color background)
    {
        RectTransform rect = NewRect(name, parent);
        Stretch(rect);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = background;
        rect.gameObject.AddComponent<CanvasGroup>();
        return rect.gameObject;
    }

    private static RectTransform NewColumn(string name, Transform parent, float width, float height, float spacing)
    {
        RectTransform rect = NewRect(name, parent);
        Center(rect, Vector2.zero, new Vector2(width, height));
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return rect;
    }

    private static RectTransform NewRow(string name, Transform parent, float spacing)
    {
        RectTransform rect = NewRect(name, parent);
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        Element(rect.gameObject, -1f, 100f);
        return rect;
    }

    private static TextMeshProUGUI NewHeading(string name, Transform parent, string text, float size, Color color, float height, TMP_FontAsset font = null)
    {
        TextMeshProUGUI heading = NewText(name, parent, text, size, color, font);
        Element(heading.gameObject, 1000f, height);
        return heading;
    }

    private static void BuildGameUI(Sprite border)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(GameUIPath));
        var root = new GameObject("GameUI", typeof(RectTransform));
        var ui = root.AddComponent<GameUI>();

        string basePath = "Assets/Resources/UI/UI_base.png";
        Canvas hudCanvas = NewCanvas("HUD", root.transform, 100, new Vector2(800f, 600f), 0f, false);
        RectTransform data = NewRect("Player_Dat", hudCanvas.transform);
        Place(data, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(172f, 88f), new Vector2(214.58334f, 87.5f));
        data.localScale = new Vector3(1.45f, 1.45f, 1f);
        NewImage("Frame", data, Slice(basePath, "UI_base_0"), Color.white);
        Stretch((RectTransform)data.Find("Frame"));

        Image fill = NewImage("Health_Bar", data, Slice("Assets/Resources/UI/ui_bar.png", "ui_bar_0"), Color.white);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        Center(fill.rectTransform, new Vector2(32.8125f, 6.25f), new Vector2(132.29167f, 10.416667f));

        Image bigDisc = NewImage("Big_IMG", data, Slice("Assets/Resources/UI/ui_big.png", "ui_big_1"), Color.white);
        Place(bigDisc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-60.937515f, -39.3125f), new Vector2(80.208336f, 78.125f));
        bigDisc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Image portrait = NewImage("Portrait", bigDisc.transform, null, Color.white);
        portrait.preserveAspect = true;
        portrait.enabled = false;
        Image bigRing = NewImage("Side", bigDisc.transform, Slice("Assets/Resources/UI/ui_big.png", "ui_big_0"), Color.white);
        Center(bigRing.rectTransform, Vector2.zero, bigDisc.rectTransform.sizeDelta);

        Image smallDisc = NewImage("Small_IMG", data, Slice("Assets/Resources/UI/ui_Small.png", "ui_Small_1"), Color.white);
        Center(smallDisc.rectTransform, new Vector2(-84.37499f, -20.833f), new Vector2(45.833336f, 45.833336f));
        smallDisc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Image icon = NewImage("Resonance", smallDisc.transform, null, Color.white);
        icon.preserveAspect = true;
        icon.enabled = false;
        Center(icon.rectTransform, Vector2.zero, new Vector2(36f, 36f));
        Image smallRing = NewImage("Side", smallDisc.transform, Slice("Assets/Resources/UI/ui_Small.png", "ui_Small_0"), Color.white);
        Center(smallRing.rectTransform, Vector2.zero, smallDisc.rectTransform.sizeDelta);

        TextMeshProUGUI goldText = NewText("Gold", data, "0", 11f, Cream);
        goldText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(goldText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-6f, -14.6f), new Vector2(90f, 16f));

        var bar = hudCanvas.gameObject.AddComponent<PlayerHealthBar>();
        bar.fill = fill;
        bar.portrait = portrait;
        bar.resonanceIcon = icon;
        bar.goldText = goldText;

        Canvas overlay = NewCanvas("Overlay", root.transform, 4000, new Vector2(1920f, 1080f), 0.5f, true);

        GameObject pause = NewPanel("PausePanel", overlay.transform, new Color(0.02f, 0.02f, 0.05f, 0.82f));
        RectTransform pauseColumn = NewColumn("Column", pause.transform, 1000f, 420f, 60f);
        NewHeading("Title", pauseColumn, "PAUSED", HeadingSize, Cream, 160f);
        RectTransform pauseRow = NewRow("Buttons", pauseColumn, 40f);
        Button resume = NewButton("Resume", pauseRow, border, "RESUME", ButtonSize);
        Element(resume.gameObject, ButtonWidth, ButtonHeight);
        Button restart = NewButton("Restart", pauseRow, border, "RESTART", ButtonSize);
        Element(restart.gameObject, ButtonWidth, ButtonHeight);
        Button pauseTitle = NewButton("Title", pauseRow, border, "TITLE", ButtonSize);
        Element(pauseTitle.gameObject, ButtonWidth, ButtonHeight);

        GameObject over = NewPanel("GameOverPanel", overlay.transform, new Color(0.02f, 0.02f, 0.03f, 1f));
        RectTransform overColumn = NewColumn("Column", over.transform, 1000f, 420f, 70f);
        NewHeading("Title", overColumn, "GameOver", HeadingSize, Crimson, 160f);
        RectTransform overRow = NewRow("Buttons", overColumn, 50f);
        Button retry = NewButton("Retry", overRow, border, "RETRY", ButtonSize);
        Element(retry.gameObject, ButtonWidth, ButtonHeight);
        Button overTitle = NewButton("Title", overRow, border, "TITLE", ButtonSize);
        Element(overTitle.gameObject, ButtonWidth, ButtonHeight);

        GameObject victory = NewPanel("VictoryPanel", overlay.transform, new Color(0.02f, 0.03f, 0.04f, 1f));
        RectTransform victoryColumn = NewColumn("Column", victory.transform, 1000f, 480f, 50f);
        NewHeading("Title", victoryColumn, "VICTORY", HeadingSize, Gold, 160f);
        TextMeshProUGUI time = NewHeading("Time", victoryColumn, "00:00", 56f, Cream, 80f, _semiBold);
        RectTransform victoryRow = NewRow("Buttons", victoryColumn, 0f);
        Button victoryTitle = NewButton("Title", victoryRow, border, "TITLE", ButtonSize);
        Element(victoryTitle.gameObject, ButtonWidth, ButtonHeight);

        ui.pausePanel = pause;
        ui.gameOverPanel = over;
        ui.victoryPanel = victory;
        ui.pauseResume = resume;
        ui.pauseRestart = restart;
        ui.pauseTitle = pauseTitle;
        ui.gameOverRetry = retry;
        ui.gameOverTitle = overTitle;
        ui.victoryTitle = victoryTitle;
        ui.victoryTime = time;

        pause.SetActive(false);
        over.SetActive(false);
        victory.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, GameUIPath);
        Object.DestroyImmediate(root);
    }

    private const string StageScenePath = "Assets/Scenes/Stage01.unity";

    private static void BuildBackdrop(UnityEngine.SceneManagement.Scene scene)
    {
        var stage = EditorSceneManager.OpenScene(StageScenePath, OpenSceneMode.Additive);
        foreach (GameObject root in stage.GetRootGameObjects())
        {
            if (root.name != "Hybrid Lighting World")
                continue;
            GameObject copy = Object.Instantiate(root);
            copy.name = root.name;
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, scene);
        }
        EditorSceneManager.CloseScene(stage, true);
        EditorSceneManager.SetActiveScene(scene);

        Color haze = new Color(0.12f, 0.15f, 0.2f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.33f, 0.36f, 0.42f);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "Main Camera")
                continue;
            var camera = root.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = haze;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 55f;
            var orbit = root.GetComponent<TitleCameraOrbit>();
            if (orbit == null)
                orbit = root.AddComponent<TitleCameraOrbit>();
            orbit.center = new Vector3(38f, 0.5f, 38f);
            orbit.radius = 26f;
            orbit.height = 13f;
        }
    }

    private static void BuildTitleScene(Sprite border, CharacterCardView cardPrefab)
    {
        var scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name != "Main Camera")
                Object.DestroyImmediate(go);

        BuildBackdrop(scene);

        var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
        var module = eventSystem.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();

        Canvas canvas = NewCanvas("TitleCanvas", null, 0, new Vector2(1920f, 1080f), 0.5f, true);
        var menu = canvas.gameObject.AddComponent<TitleMenu>();
        NewImage("Background", canvas.transform, null, Background);
        Stretch((RectTransform)canvas.transform.Find("Background"));
        GameObject titlePanel = new GameObject("TitlePanel", typeof(RectTransform));
        titlePanel.transform.SetParent(canvas.transform, false);
        Stretch((RectTransform)titlePanel.transform);
        TextMeshProUGUI title = NewText("Title", titlePanel.transform, "GOLDEN FAIRYTALE", 120f, Gold);
        title.characterSpacing = 6f;
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 200f),
            new Vector2(1800f, 220f));
        RectTransform menuColumn = NewColumn("Menu", titlePanel.transform, 420f, 300f, 28f);
        menuColumn.anchoredPosition = new Vector2(0f, -130f);
        Button start = NewButton("Start", menuColumn, border, "START", ButtonSize);
        Element(start.gameObject, ButtonWidth, ButtonHeight);
        Button quit = NewButton("Quit", menuColumn, border, "QUIT", ButtonSize);
        Element(quit.gameObject, ButtonWidth, ButtonHeight);

        GameObject selectPanel = new GameObject("SelectPanel", typeof(RectTransform));
        selectPanel.transform.SetParent(canvas.transform, false);
        Stretch((RectTransform)selectPanel.transform);
        TextMeshProUGUI heading = NewText("Heading", selectPanel.transform, "SELECT", HeadingSize, Cream);
        Place(heading.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f),
            new Vector2(800f, 140f));
        Button back = NewButton("Back", selectPanel.transform, border, "BACK", ButtonSize);
        Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -48f),
            new Vector2(180f, 72f));

        RectTransform scrollRect = NewRect("Scroll", selectPanel.transform);
        Place(scrollRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f),
            new Vector2(0f, 660f));
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 60f;

        RectTransform viewport = NewRect("Viewport", scrollRect);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image viewportHit = viewport.gameObject.AddComponent<Image>();
        viewportHit.color = new Color(0f, 0f, 0f, 0f);
        RectTransform content = NewRect("Content", viewport);
        Place(content, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        var layout = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(160, 160, 20, 20);
        layout.spacing = 56f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.viewport = viewport;
        scroll.content = content;

        RectTransform barRect = NewRect("Scrollbar", selectPanel.transform);
        Place(barRect, new Vector2(0.25f, 0f), new Vector2(0.75f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(0f, 14f));
        var track = barRect.gameObject.AddComponent<Image>();
        track.color = new Color(0.14f, 0.15f, 0.22f, 1f);
        RectTransform sliding = NewRect("Sliding Area", barRect);
        Stretch(sliding);
        Image handle = NewImage("Handle", sliding, null, Gold);
        handle.raycastTarget = true;
        Stretch(handle.rectTransform);
        var scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.LeftToRight;
        scrollbar.handleRect = handle.rectTransform;
        scrollbar.targetGraphic = handle;
        scroll.horizontalScrollbar = scrollbar;
        scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scroll.horizontalScrollbarSpacing = 0f;

        menu.titlePanel = titlePanel;
        menu.selectPanel = selectPanel;
        menu.startButton = start;
        menu.quitButton = quit;
        menu.backButton = back;
        menu.scroll = scroll;
        menu.content = content;
        menu.cardPrefab = cardPrefab;
        selectPanel.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
