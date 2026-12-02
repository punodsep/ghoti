using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Builds the Game scene UI from the Figma "Game" frame (232:1002) - Tools/Ghoti/Build Game UI
/// - BackdropCanvas (Screen Space - Camera, behind the fish): ocean background + tank frame that follows the physics jar
/// - Canvas/SafePanel: pause, score pill, highscore, next-fish bubble, fish evolution row
/// - Canvas: ADS bar, Pause panel, Game Over panel
/// Also moves the jar walls / floor / game-over line / dropper so the playfield matches the frame (120 px per world unit at 1080x1920).
/// All values live here, so running the builder again never reverts a tweak.
public static class GameUIBuilder
{
    private const string ScenePath = "Assets/Scenes/Game.unity";
    private const string CirclePath = "Assets/Art/UI/Circle.png";

    // ---- playfield (world units). Figma tank: inner x 102..978, floor y 1559, top y 573 (1080x1920, 120 px / unit)
    private const float WallInner = 3.65f;
    private const float WallThick = 1f;
    private const float FloorTopY = -5f;
    private const float FloorThick = 1f;
    private const float TopLineY = 3.2f;
    private const float SpawnY = 4.4f;
    private const float FrameBorder = 20f;

    private static readonly Color Brown = new Color32(0x38, 0x21, 0x00, 0xFF);
    private static readonly Color Teal = new Color32(0x12, 0x75, 0x8D, 0xFF);
    private static readonly Color Yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
    private static readonly Color BlueText = new Color32(0x3E, 0x9B, 0xE8, 0xFF);
    private static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);

    private static TMP_FontAsset titleFont;
    private static TMP_FontAsset bodyFont;
    private static Material outlineCream;
    private static Material outlineBrown;

    [MenuItem("Tools/Ghoti/Build Game UI")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[GameUIBuilder] Exit Play mode first");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath);
        }

        Canvas canvas = null;
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (c.isRootCanvas && c.gameObject.name == "Canvas") { canvas = c; break; }
        }
        if (canvas == null) { Debug.LogError("[GameUIBuilder] Canvas not found in Game scene"); return; }

        Transform safe = canvas.transform.Find("SafePanel");
        if (safe == null) { Debug.LogError("[GameUIBuilder] Canvas/SafePanel not found"); return; }

        GameHUD hud = Object.FindAnyObjectByType<GameHUD>(FindObjectsInactive.Include);
        FishDropper dropper = Object.FindAnyObjectByType<FishDropper>(FindObjectsInactive.Include);
        GameOverLine line = Object.FindAnyObjectByType<GameOverLine>(FindObjectsInactive.Include);
        CameraFit camFit = Object.FindAnyObjectByType<CameraFit>(FindObjectsInactive.Include);
        GameObject jar = GameObject.Find("Jar");
        if (hud == null || jar == null || camFit == null)
        {
            Debug.LogError("[GameUIBuilder] GameHUD / Jar / CameraFit not found in Game scene");
            return;
        }
        Transform tLeft = jar.transform.Find("LeftWall");
        Transform tRight = jar.transform.Find("RightWall");
        Transform tFloor = jar.transform.Find("Floor");
        if (tLeft == null || tRight == null || tFloor == null)
        {
            Debug.LogError("[GameUIBuilder] Jar needs LeftWall / RightWall / Floor children");
            return;
        }
        Camera cam = camFit.GetComponent<Camera>();

        // ---- resources
        AssetDatabase.Refresh();
        GhotiAssets.EnsureAll();
        bodyFont = GhotiAssets.BodyFont();
        titleFont = GhotiAssets.TitleFont() ?? bodyFont;
        outlineCream = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Cream", new Color32(0xFF, 0xF4, 0xE0, 0xFF), 0.25f);
        outlineBrown = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Brown", Brown, 0.3f);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Game UI");

        ConfigureScaler(canvas.gameObject);
        FixEventSystem();

        // ---- clear previous build
        for (int i = safe.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(safe.GetChild(i).gameObject);
        foreach (string n in new[] { "AdBar", "PausePanel", "GameOverPanel" })
        {
            Transform old = canvas.transform.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }
        GameObject oldBackdrop = GameObject.Find("BackdropCanvas");
        if (oldBackdrop != null) Undo.DestroyObjectImmediate(oldBackdrop);

        // ---- playfield (jar / line / dropper / camera)
        PlacePlayfield(tLeft, tRight, tFloor, line, dropper, camFit);

        // ---- backdrop (behind the fish)
        BuildBackdrop(cam, tLeft.GetComponent<Collider2D>(), tRight.GetComponent<Collider2D>(), tFloor.GetComponent<Collider2D>());

        // ---- HUD
        RectTransform safeRt = (RectTransform)safe;
        Button pause = BuildPauseButton(safeRt);
        TMP_Text score = BuildScorePill(safeRt);
        TMP_Text highScore = BuildHighscore(safeRt);
        TMP_Text multiplier = BuildMultiplier(safeRt);
        Image nextFish = BuildNextBubble(safeRt);
        Transform chain = BuildChainRow(safeRt);

        // ---- full-screen layers on the root canvas
        BuildAdBar(canvas.transform);
        GameObject pausePanel = BuildPausePanel(canvas.transform, out Button resume, out Button pauseMenu);
        GameObject gameOver = BuildGameOverPanel(canvas.transform, out TMP_Text finalScore, out Button restart, out Button menu);

        // ---- wire GameHUD
        Wire(hud, "scoreText", score);
        Wire(hud, "nextFishImage", nextFish);
        Wire(hud, "multiplierText", multiplier);
        Wire(hud, "chainContainer", chain);
        Wire(hud, "chainRingSprite", GhotiAssets.Load("slot_fish"));
        WireVector2(hud, "chainSizeRange", new Vector2(92.5f, 174f));   // circle ~83..157 px + sprite padding
        Wire(hud, "highScoreText", highScore);
        Wire(hud, "pauseButton", pause);
        Wire(hud, "pausePanel", pausePanel);
        Wire(hud, "resumeButton", resume);
        Wire(hud, "pauseMenuButton", pauseMenu);
        Wire(hud, "gameOverPanel", gameOver);
        Wire(hud, "finalScoreText", finalScore);
        Wire(hud, "restartButton", restart);
        Wire(hud, "menuButton", menu);

        pausePanel.SetActive(false);
        gameOver.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[GameUIBuilder] Game UI rebuilt (Undo with Ctrl+Z)");
    }

    // ================================================================ world / scene

    private static void PlacePlayfield(Transform left, Transform right, Transform floor, GameOverLine line, FishDropper dropper, CameraFit camFit)
    {
        float wallX = WallInner + WallThick * 0.5f;
        SetPos(left, new Vector3(-wallX, 0f, 0f));
        SetPos(right, new Vector3(wallX, 0f, 0f));
        SetPos(floor, new Vector3(0f, FloorTopY - FloorThick * 0.5f, 0f));

        BoxCollider2D fb = floor.GetComponent<BoxCollider2D>();
        if (fb != null)
        {
            Undo.RecordObject(fb, "Build Game UI");
            fb.size = new Vector2(2f * (WallInner + WallThick) + 1f, FloorThick);
            fb.offset = Vector2.zero;
        }

        if (line != null)
        {
            SetPos(line.transform, new Vector3(0f, TopLineY, 0f));
            WireVector2(line, "size", new Vector2(2f * WallInner, 0.3f));
        }
        if (dropper != null)
        {
            WireFloat(dropper, "minX", -WallInner);
            WireFloat(dropper, "maxX", WallInner);
            WireFloat(dropper, "spawnY", SpawnY);
        }

        // camera sees at least the full 1080 px width (9 units) so the 120 px/unit mapping holds on every aspect
        WireFloat(camFit, "minWidth", 9f);
        WireFloat(camFit, "minHeight", 16f);
        Camera cam = camFit.GetComponent<Camera>();
        if (cam != null)
        {
            Undo.RecordObject(cam, "Build Game UI");
            cam.orthographicSize = 8f;
        }
    }

    private static void SetPos(Transform t, Vector3 p)
    {
        Undo.RecordObject(t, "Build Game UI");
        t.position = p;
    }

    // ================================================================ backdrop canvas

    private static void BuildBackdrop(Camera cam, Collider2D left, Collider2D right, Collider2D floor)
    {
        GameObject go = new GameObject("BackdropCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.layer = 5;
        Undo.RegisterCreatedObjectUndo(go, "Build Game UI");

        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceCamera;
        c.worldCamera = cam;
        c.planeDistance = 50f;
        c.sortingOrder = -100;     // below the fish sprites (order 0)
        ConfigureScaler(go);

        RectTransform root = (RectTransform)go.transform;

        // ocean background: bg_game.png (Figma "Background 1" of the Game frame) if present, else bg_ocean
        Sprite bgSprite = null;
        if (File.Exists(GhotiAssets.Dir + "/bg_game.png")) bgSprite = GhotiAssets.Load("bg_game");
        if (bgSprite == null) bgSprite = GhotiAssets.Load("bg_ocean");

        RectTransform bg = Node("Background", root);
        Stretch(bg);
        if (bgSprite != null)
        {
            RectTransform img = Node("Image", bg);
            Stretch(img);
            Image i = Img(img, bgSprite, Color.white);
            i.preserveAspect = false;
            AspectRatioFitter fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = bgSprite.rect.width / bgSprite.rect.height;
        }
        else
        {
            Img(bg, null, Color.white);
            UIGradient g = bg.gameObject.AddComponent<UIGradient>();
            g.top = new Color32(0xC2, 0xF0, 0xFA, 0xFF);
            g.bottom = new Color32(0x5F, 0xC9, 0xE6, 0xFF);
        }

        // tank frame: follows the jar colliders (WorldRectFrame)
        RectTransform frame = Node("TankFrame", root);
        Sprite fs = GhotiAssets.Load("frame_game_tank");
        Image fi = Img(frame, fs, fs != null ? Color.white : new Color(0.15f, 0.65f, 0.77f, 0.4f), true);
        fi.raycastTarget = false;
        WorldRectFrame wf = frame.gameObject.AddComponent<WorldRectFrame>();
        Wire(wf, "leftWall", left);
        Wire(wf, "rightWall", right);
        Wire(wf, "floor", floor);
        WireFloat(wf, "topWorldY", TopLineY);
        WireVector4(wf, "borderPixels", new Vector4(FrameBorder, FrameBorder, FrameBorder, 0f));
        Wire(wf, "worldCamera", cam);
    }

    // ================================================================ HUD pieces (Figma 1080x1920, top-left origin)

    private static Button BuildPauseButton(RectTransform parent)
    {
        RectTransform rt = Node("PauseButton", parent);
        Place(rt, 63f, 106f, 158f, 158f);
        Sprite s = GhotiAssets.Load("btn_pause");
        Image img = Img(rt, s, s != null ? Color.white : new Color32(0x08, 0xF6, 0x94, 0xFF), false, true);
        if (s != null) img.preserveAspect = true;
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        StyleButton(b);
        rt.gameObject.AddComponent<ButtonBounce>();
        return b;
    }

    /// pill_score.png already contains the "SCORE" label; the number sits inside the pill body
    private static TMP_Text BuildScorePill(RectTransform parent)
    {
        RectTransform pill = Node("ScorePill", parent);
        Place(pill, 249f, 106f, 547f, 135f);
        Sprite s = GhotiAssets.Load("pill_score");
        Img(pill, s, s != null ? Color.white : new Color(1f, 1f, 1f, 0.9f), false, false);
        if (s != null) pill.GetComponent<Image>().preserveAspect = true;

        TMP_Text t = Txt(pill, "0", 70f, Brown, titleFont, null);
        t.name = "ScoreText";
        t.enableAutoSizing = true;
        t.fontSizeMin = 28f;
        t.fontSizeMax = 70f;
        RectTransform tr = (RectTransform)t.transform;
        tr.offsetMin = new Vector2(60f, 21f);
        tr.offsetMax = new Vector2(-60f, -36f);
        return t;
    }

    private static TMP_Text BuildHighscore(RectTransform parent)
    {
        RectTransform label = Node("HighscoreLabel", parent);
        Place(label, 287f, 244f, 270f, 46f);
        TMP_Text l = Txt(label, "Highscore", 32f, Teal, titleFont, null, TextAlignmentOptions.Left);
        l.characterSpacing = 2f;

        RectTransform value = Node("HighscoreValue", parent);
        Place(value, 569f, 244f, 220f, 46f);
        TMP_Text v = Txt(value, "0", 32f, Teal, titleFont, null, TextAlignmentOptions.Left);
        v.characterSpacing = 2f;
        v.enableAutoSizing = true;
        v.fontSizeMin = 18f;
        v.fontSizeMax = 32f;
        return v;
    }

    private static TMP_Text BuildMultiplier(RectTransform parent)
    {
        RectTransform rt = Node("MultiplierText", parent);
        Place(rt, 340f, 296f, 400f, 70f);
        return Txt(rt, "x2", 56f, Yellow, titleFont, outlineBrown);
    }

    private static Image BuildNextBubble(RectTransform parent)
    {
        RectTransform bubble = Node("NextBubble", parent);
        Place(bubble, 807f, 143f, 218f, 218f);
        Sprite bs = GhotiAssets.Load("bubble_next");
        if (bs == null) bs = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
        Image bi = Img(bubble, bs, bs != null && GhotiAssets.Load("bubble_next") != null ? Color.white : new Color(1f, 1f, 1f, 0.3f));
        bi.preserveAspect = true;

        RectTransform fish = Node("NextFishImage", bubble);
        Center(fish, 120f, 120f);
        fish.anchoredPosition = new Vector2(0f, 6f);
        Image fi = Img(fish, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Fish/Fish_1.png"), Color.white);
        fi.preserveAspect = true;

        // label sits on the lower rim of the bubble (drawn after the fish previews)
        RectTransform label = Node("NextLabel", parent);
        Place(label, 858f, 311f, 116f, 70f);
        TMP_Text t = Txt(label, "Next", 48f, Color.white, titleFont, outlineBrown);
        t.characterSpacing = 3f;
        return fi;
    }

    /// 7 circles, smallest -> largest, centred 250 px above the bottom (Figma y = 1670), 83 px side margins
    private static Transform BuildChainRow(RectTransform parent)
    {
        RectTransform rt = Node("ChainContainer", parent);
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(83f, 160f);
        rt.offsetMax = new Vector2(-83f, 340f);

        HorizontalLayoutGroup h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 1f;
        h.padding = new RectOffset(0, 0, 0, 0);
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return rt;
    }

    private static void BuildAdBar(Transform canvas)
    {
        RectTransform bar = Node("AdBar", canvas);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(0f, 0f);
        bar.offsetMax = new Vector2(0f, 147f);
        Img(bar, null, Color.white, false, true);      // blocks taps so the fish is not dropped through the ad area

        TMP_Text t = Txt(bar, "ADS", 64f, Color.black, bodyFont, null);
        t.name = "AdsLabel";
    }

    // ================================================================ pause / game over

    private static GameObject BuildPausePanel(Transform canvas, out Button resume, out Button menu)
    {
        RectTransform root = Node("PausePanel", canvas);
        Stretch(root);
        Img(root, null, Dim, false, true);

        RectTransform panel = Node("Panel", root);
        Center(panel, 800f, 640f);
        Img(panel, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(panel, 28f, Pad(56, 56, 60, 56), TextAnchor.UpperCenter, true, false);

        TMP_Text title = Txt(panel, "Paused", 90f, BlueText, titleFont, outlineCream);
        LE(title, h: 130f);

        Spacer(panel, 20f);
        resume = PlainButton(panel, "ResumeButton", "Resume", true, 420f, 130f);
        menu = PlainButton(panel, "MenuButton", "Menu", false, 420f, 130f);
        return root.gameObject;
    }

    private static GameObject BuildGameOverPanel(Transform canvas, out TMP_Text finalScore, out Button restart, out Button menu)
    {
        RectTransform root = Node("GameOverPanel", canvas);
        Stretch(root);
        Img(root, null, Dim, false, true);

        RectTransform panel = Node("Panel", root);
        Center(panel, 880f, 920f);
        Img(panel, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(panel, 24f, Pad(56, 56, 60, 56), TextAnchor.UpperCenter, true, false);

        TMP_Text title = Txt(panel, "Game Over", 96f, BlueText, titleFont, outlineCream);
        LE(title, h: 140f);

        finalScore = Txt(panel, "Score: 0", 50f, Brown, titleFont, null);
        finalScore.name = "FinalScoreText";
        finalScore.textWrappingMode = TextWrappingModes.Normal;
        finalScore.alignment = TextAlignmentOptions.Top;
        finalScore.lineSpacing = 10f;
        LE(finalScore, fh: 1f);

        restart = PlainButton(panel, "RestartButton", "Restart", true, 420f, 130f);
        menu = PlainButton(panel, "MenuButton", "Menu", false, 420f, 130f);
        return root.gameObject;
    }

    // ================================================================ environment

    private static void ConfigureScaler(GameObject canvasObject)
    {
        CanvasScaler cs = canvasObject.GetComponent<CanvasScaler>();
        if (cs == null) cs = canvasObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1080f, 1920f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0f;     // width: 1080 px always = 9 world units, so the tank frame keeps its Figma size
        EditorUtility.SetDirty(cs);
    }

    private static void FixEventSystem()
    {
        EventSystem es = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (es == null) es = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

        StandaloneInputModule old = es.GetComponent<StandaloneInputModule>();
        if (old != null) Object.DestroyImmediate(old);

        InputSystemUIInputModule module = es.GetComponent<InputSystemUIInputModule>();
        if (module == null)
        {
            module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
        EditorUtility.SetDirty(es.gameObject);
    }

    // ================================================================ helpers

    private static RectTransform Node(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        if (parent != null) go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Center(RectTransform rt, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = Vector2.zero;
    }

    /// Figma placement: x / y from the top-left corner of the 1080-wide screen
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -y);
    }

    private static Image Img(RectTransform rt, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
    {
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sliced) img.type = Image.Type.Sliced;
        return img;
    }

    private static TMP_Text Txt(Component parent, string text, float size, Color color, TMP_FontAsset font,
        Material outline = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rt = Node("Text", parent.transform);
        Stretch(rt);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font != null ? font : bodyFont;
        if (outline != null && font == titleFont) t.fontSharedMaterial = outline;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static void Spacer(RectTransform parent, float h)
    {
        RectTransform s = Node("Spacer", parent);
        LE(s, h: h);
    }

    private static Button PlainButton(RectTransform parent, string name, string label, bool teal, float w, float h)
    {
        RectTransform rt = Node(name, parent);
        LE(rt, w, h);
        Sprite s = GhotiAssets.Load(teal ? "btn_plain_teal" : "btn_plain_pink");
        Image img = Img(rt, s, s != null ? Color.white : (teal ? new Color32(0x04, 0xDE, 0xD7, 0xFF) : new Color32(0xFD, 0x92, 0x9A, 0xFF)), true, true);

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        StyleButton(b);
        rt.gameObject.AddComponent<ButtonBounce>();

        Material outline = GhotiAssets.OutlineMaterial(titleFont,
            teal ? "Cherry Outline Teal" : "Cherry Outline Pink",
            teal ? new Color32(0x0A, 0x6B, 0x73, 0xFF) : new Color32(0xC2, 0x3A, 0x5A, 0xFF), 0.3f);
        TMP_Text t = Txt(rt, label, Mathf.Min(h * 0.42f, 56f), Color.white, titleFont, outline);
        t.enableAutoSizing = true;
        t.fontSizeMin = 18f;
        t.fontSizeMax = Mathf.Min(h * 0.42f, 56f);
        return b;
    }

    private static void StyleButton(Button b)
    {
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        cb.disabledColor = new Color(0.62f, 0.62f, 0.66f, 0.9f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        Navigation n = b.navigation;
        n.mode = Navigation.Mode.None;
        b.navigation = n;
    }

    private static RectOffset Pad(int l, int r, int t, int b) => new RectOffset(l, r, t, b);

    private static VerticalLayoutGroup VLG(Component c, float spacing, RectOffset pad, TextAnchor align, bool expandW, bool expandH)
    {
        VerticalLayoutGroup v = c.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = pad;
        v.childAlignment = align;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = expandW;
        v.childForceExpandHeight = expandH;
        return v;
    }

    private static LayoutElement LE(Component c, float w = -1f, float h = -1f, float fw = -1f, float fh = -1f)
    {
        LayoutElement le = c.gameObject.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        if (w >= 0f) le.preferredWidth = w;
        if (h >= 0f) le.preferredHeight = h;
        if (fw >= 0f) le.flexibleWidth = fw;
        if (fh >= 0f) le.flexibleHeight = fh;
        return le;
    }

    // ================================================================ serialized wiring

    private static SerializedProperty Prop(SerializedObject so, Object target, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) Debug.LogError($"[GameUIBuilder] {target.GetType().Name} has no field {field}");
        return p;
    }

    private static void Wire(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = Prop(so, target, field);
        if (p == null) return;
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireFloat(Object target, string field, float value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = Prop(so, target, field);
        if (p == null) return;
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireVector2(Object target, string field, Vector2 value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = Prop(so, target, field);
        if (p == null) return;
        p.vector2Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireVector4(Object target, string field, Vector4 value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = Prop(so, target, field);
        if (p == null) return;
        p.vector4Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
