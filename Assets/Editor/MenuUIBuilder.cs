using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// สร้าง UI เมนูตามดีไซน์ Figma (Final Draft) — Tools/Ghoti/Build Menu UI
/// หน้า: Title / Deck / Gacha / Leaderboard / Shop + แถบล่าง + ป๊อปอัปต่าง ๆ
/// จัดวางด้วย Layout Group / LayoutElement / ContentSizeFitter / AspectRatioFitter (ไม่ใช้ตำแหน่งตัวเลข)
/// ลบของเดิมใต้ SafePanel แล้วสร้างใหม่ทั้งหมด (Undo ได้) แล้วเซฟฉาก
/// รูปทั้งหมดโหลดจาก Assets/Art/UI/Ghoti — ถ้าไฟล์ไหนไม่มีจะใช้สีสำรอง (bg_ocean และ logo_ghoti ยังต้องเพิ่ม)
public static class MenuUIBuilder
{
    private const string ScenePath = "Assets/Scenes/Menu.unity";
    private const string CardPrefabPath = "Assets/Prefabs/FishCardV2.prefab";
    private const string SlotPrefabPath = "Assets/Prefabs/FishSlot.prefab";
    private const string RowPrefabPath = "Assets/Prefabs/LeaderboardRow.prefab";
    private const string CirclePath = "Assets/Art/UI/Circle.png";

    private static readonly Color Ink = new Color32(0x5A, 0x3E, 0x1B, 0xFF);
    private static readonly Color BlueText = new Color32(0x3E, 0x9B, 0xE8, 0xFF);
    private static readonly Color Dim = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color Yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);

    private static TMP_FontAsset titleFont;
    private static TMP_FontAsset bodyFont;
    private static Material outlineCream;
    private static Material outlineDark;
    private static Material outlinePink;
    private static Material outlineTeal;
    private static Material outlineGreen;
    private static readonly Color Brown = new Color32(0x38, 0x21, 0x00, 0xFF);
    private static Sprite circle;

    private static readonly List<TMP_Text> coinTexts = new List<TMP_Text>();
    private static readonly List<Button> plusButtons = new List<Button>();
    private static readonly List<Button> settingsButtons = new List<Button>();
    private static readonly List<Button> closeButtons = new List<Button>();

    [MenuItem("Tools/Ghoti/Build Menu UI")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MenuUIBuilder] ออกจาก Play mode ก่อน");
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
            if (c.isRootCanvas) { canvas = c; break; }
        }
        if (canvas == null)
        {
            Debug.LogError("[MenuUIBuilder] ไม่พบ Canvas ในฉาก Menu");
            return;
        }

        Transform safe = canvas.transform.Find("SafePanel");
        if (safe == null)
        {
            Debug.LogError("[MenuUIBuilder] ไม่พบ Canvas/SafePanel");
            return;
        }

        // ---- ทรัพยากร
        AssetDatabase.Refresh();
        GhotiAssets.EnsureAll();
        bodyFont = GhotiAssets.BodyFont();
        titleFont = GhotiAssets.TitleFont() ?? bodyFont;
        outlineCream = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Cream", new Color32(0xFF, 0xF4, 0xE0, 0xFF), 0.25f);
        outlineDark = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Dark", new Color32(0x2A, 0x4D, 0x6B, 0xFF), 0.3f);
        outlinePink = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Pink", new Color32(0xC2, 0x3A, 0x5A, 0xFF), 0.3f);
        outlineTeal = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Teal", new Color32(0x0A, 0x6B, 0x73, 0xFF), 0.3f);
        outlineGreen = GhotiAssets.OutlineMaterial(titleFont, "Cherry Outline Green", new Color32(0x1E, 0x7F, 0x3C, 0xFF), 0.3f);
        circle = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);

        coinTexts.Clear();
        plusButtons.Clear();
        settingsButtons.Clear();
        closeButtons.Clear();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Menu UI");

        ConfigureCanvas(canvas);
        FixEventSystem();

        for (int i = safe.childCount - 1; i >= 0; i--)
        {
            Undo.DestroyObjectImmediate(safe.GetChild(i).gameObject);
        }
        Transform oldBg = canvas.transform.Find("Background");
        if (oldBg != null) Undo.DestroyObjectImmediate(oldBg.gameObject);

        BuildBackground(canvas.transform);

        FishCardUI cardPrefab = BuildCardPrefab();
        FishCardUI slotPrefab = BuildSlotPrefab();
        LeaderboardRowUI rowPrefab = BuildRowPrefab();

        MenuController mc = Object.FindAnyObjectByType<MenuController>(FindObjectsInactive.Include);
        if (mc == null)
        {
            mc = new GameObject("MenuController").AddComponent<MenuController>();
            Undo.RegisterCreatedObjectUndo(mc.gameObject, "Build Menu UI");
        }

        GameObject title = BuildTitle(safe, out Button start, out Button howTo);
        GameObject deck = BuildDeck(safe, cardPrefab, slotPrefab);
        GameObject gacha = BuildGacha(safe);
        GameObject leaderboard = BuildLeaderboard(safe, rowPrefab);
        GameObject shop = BuildShop(safe);
        GameObject nav = BuildNav(safe, out Button nGacha, out Button nDeck, out Button nGo, out Button nBoard, out Button nShop);

        GameObject howToPopup = BuildPopup(safe, "HowToPlayPopup", "How to Play",
            "• Drag left/right to aim, release to drop a fish\n" +
            "• Two fish of the same layer merge into the next layer\n" +
            "• Two layer-7 fish merging = Top Merge, score x2\n" +
            "• A fish stuck above the red line for 2 seconds = game over\n" +
            "• Build a 7-slot Deck (layers 1–7); every fish has its own ability");
        GameObject settingsPopup = BuildPopup(safe, "SettingsPopup", "Settings",
            "Coming soon: sound, music, language");

        // ปุ่มเปิด/ปิดการสั่น (อยู่เหนือปุ่ม Close) — VibrationToggle จัดการข้อความและค่าเอง
        RectTransform settingsPanel = (RectTransform)settingsPopup.transform.Find("Panel");
        Button vibration = PlainButton(settingsPanel, "VibrationButton", "Vibration: ON", true, 620f, 120f);
        vibration.gameObject.AddComponent<VibrationToggle>();
        vibration.transform.SetSiblingIndex(settingsPanel.Find("CloseButton").GetSiblingIndex());

        Wire(mc, "titleScreen", title);
        Wire(mc, "deckScreen", deck);
        Wire(mc, "gachaScreen", gacha);
        Wire(mc, "leaderboardScreen", leaderboard);
        Wire(mc, "shopScreen", shop);
        Wire(mc, "startButton", start);
        Wire(mc, "howToPlayButton", howTo);
        Wire(mc, "bottomNav", nav);
        Wire(mc, "navGacha", nGacha);
        Wire(mc, "navDeck", nDeck);
        Wire(mc, "navGo", nGo);
        Wire(mc, "navLeaderboard", nBoard);
        Wire(mc, "navShop", nShop);
        Wire(mc, "howToPlayPopup", howToPopup);
        Wire(mc, "settingsPopup", settingsPopup);
        WireArray(mc, "settingsButtons", settingsButtons.ToArray());
        WireArray(mc, "popupCloseButtons", closeButtons.ToArray());
        WireArray(mc, "coinsTexts", coinTexts.ToArray());
        WireArray(mc, "coinPlusButtons", plusButtons.ToArray());
        Wire(mc, "bestScoreText", null);

        for (int i = 0; i < safe.childCount; i++)
        {
            Undo.RegisterCreatedObjectUndo(safe.GetChild(i).gameObject, "Build Menu UI");
        }

        // เริ่มที่หน้าแรก
        deck.SetActive(false);
        gacha.SetActive(false);
        leaderboard.SetActive(false);
        shop.SetActive(false);
        nav.SetActive(false);
        howToPopup.SetActive(false);
        settingsPopup.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MenuUIBuilder] สร้าง UI เมนูใหม่เรียบร้อย (Undo ได้ด้วย Ctrl+Z)");
    }

    // ================================================================ canvas / input

    /// 1080x1920 (ขนาดในดีไซน์ Figma) — Match Width เพื่อให้ Layout ยืดตามความสูงของจอยาว ๆ ได้
    private static void ConfigureCanvas(Canvas canvas)
    {
        CanvasScaler cs = canvas.GetComponent<CanvasScaler>();
        if (cs == null) cs = canvas.gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1080f, 1920f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0f;
        EditorUtility.SetDirty(cs);
    }

    /// โปรเจคตั้ง Active Input Handling = Input System เท่านั้น → EventSystem ต้องใช้ InputSystemUIInputModule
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

    private static void BuildBackground(Transform canvas)
    {
        RectTransform bg = Node("Background", canvas);
        Stretch(bg);
        bg.SetAsFirstSibling();

        Sprite s = GhotiAssets.Load("bg_ocean");
        if (s != null)
        {
            // เต็มจอโดยคงสัดส่วนรูป (ตัดส่วนเกิน) — จอยาวกว่า 9:16 ก็ไม่ยืดเพี้ยน
            RectTransform img = Node("Image", bg);
            Stretch(img);
            Image i = Img(img, s, Color.white);
            i.preserveAspect = false;
            AspectRatioFitter fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = s.rect.width / s.rect.height;
        }
        else
        {
            Image i = Img(bg, null, Color.white);
            UIGradient g = bg.gameObject.AddComponent<UIGradient>();
            g.top = new Color32(0xC2, 0xF0, 0xFA, 0xFF);
            g.bottom = new Color32(0x5F, 0xC9, 0xE6, 0xFF);
        }
        Undo.RegisterCreatedObjectUndo(bg.gameObject, "Build Menu UI");
    }

    // ================================================================ screens

    private static GameObject BuildTitle(Transform safe, out Button start, out Button howTo)
    {
        RectTransform root = ScreenRoot("TitleScreen", safe, Pad(40, 40, 200, 260), 40f, false);

        // พื้นหลังหน้าแรกโดยเฉพาะ (bg_start มีผิวน้ำด้านบน) — ไม่ให้ Layout คุม, วาดเป็นลูกตัวแรก
        Sprite startBg = GhotiAssets.Load("bg_start");
        if (startBg != null)
        {
            RectTransform sb = Node("StartBackground", root);
            sb.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch(sb);
            sb.SetAsFirstSibling();
            Img(sb, startBg, Color.white);
            AspectRatioFitter sbFit = sb.gameObject.AddComponent<AspectRatioFitter>();
            sbFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            sbFit.aspectRatio = startBg.rect.width / startBg.rect.height;
        }

        // ปุ่มตั้งค่าลอยมุมขวาบน (ไม่ให้ Layout คุม)
        Button set = SettingsButton(root);
        set.GetComponent<LayoutElement>().ignoreLayout = true;
        RectTransform sr = (RectTransform)set.transform;
        sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1f, 1f);
        sr.sizeDelta = new Vector2(120f, 120f);
        sr.anchoredPosition = new Vector2(-10f, 40f - 200f + 160f - 160f);

        RectTransform logoBox = Node("LogoBox", root);
        LE(logoBox, 976f, 392f);
        RectTransform logo = Node("Logo", logoBox);
        Stretch(logo);
        // เลื่อนโลโก้ลง 200 px (20 + 180 ตามที่ขอ)
        logo.offsetMin = new Vector2(0f, -200f);
        logo.offsetMax = new Vector2(0f, -200f);
        Sprite ls = GhotiAssets.Load("logo_ghoti");
        if (ls != null) Img(logo, ls, Color.white).preserveAspect = true;
        else Txt(logo, "GHOTI", 260f, Color.white, titleFont, outlineDark);
        UIIdleMotion bob = logo.gameObject.AddComponent<UIIdleMotion>();
        bob.bobAmount = 10f;
        bob.bobSpeed = 1.6f;
        bob.tiltAmount = 1.5f;
        bob.tiltSpeed = 1.5f;

        RectTransform spacer = Node("Spacer", root);
        LE(spacer, fh: 1f);

        // กล่องพ่อ pulse / ลูกเป็นปุ่ม bounce (ห้ามให้ scale ซ้อนกันบน object เดียว)
        RectTransform startBox = Node("StartBox", root);
        LE(startBox, 828f, 246f);
        UIIdleMotion pulse = startBox.gameObject.AddComponent<UIIdleMotion>();
        pulse.pulseAmount = 0.025f;
        pulse.pulseSpeed = 3f;
        start = MakeButton(startBox, "StartButton", "btn_start", 828f, 246f, "START", "btn_plain_pink");
        Stretch((RectTransform)start.transform);
        // ตำแหน่งที่ปรับมือใน Unity แล้วนำมาเก็บไว้ (กด Build แล้วไม่ย้อนกลับ): ปุ่ม START เลื่อนขวา 25 px
        ((RectTransform)start.transform).offsetMin = new Vector2(25f, 0f);
        ((RectTransform)start.transform).offsetMax = new Vector2(25f, 0f);
        Transform startText = start.transform.Find("Text");
        if (startText != null)
        {
            // ข้อความ START: ขยับซ้าย 12 px ลง ~20 px ตามที่ปรับ
            RectTransform st = (RectTransform)startText;
            st.offsetMin = new Vector2(70.8f, 0f);
            st.offsetMax = new Vector2(-94.8f, -39.36f);
        }

        howTo = MakeButton(root, "HowToPlayButton", "btn_howto", 471f, 105f, "How to Play", "btn_plain_teal");

        return root.gameObject;
    }

    private static GameObject BuildDeck(Transform safe, FishCardUI cardPrefab, FishCardUI slotPrefab)
    {
        RectTransform root = ScreenRoot("DeckScreen", safe, Pad(0, 0, 80, 360), 16f, true);   // ซ้าย/ขวา 0 → แผงคอลเลกชันชิดขอบจอ
        TopBar(root, 24);

        // แถว [ค้นหา][Filter][Reset] — DeckBuilderUI สร้างของข้างในตอนรัน
        RectTransform toolbarWrap = Node("ToolbarWrap", root);
        LE(toolbarWrap, h: 80f).minHeight = 80f;   // สูงเท่าแคปซูลเหรียญ
        HLG(toolbarWrap, 0f, Pad(24, 24, 0, 0), TextAnchor.MiddleLeft, true, true);
        RectTransform toolbar = Node("SearchToolbar", toolbarWrap);
        LE(toolbar, fw: 1f);

        RectTransform body = Node("Body", root);
        LE(body, fh: 1f);   // preferred 0 + flexible → ไม่ดันเกินขอบล่าง (ไม่งั้นเนื้อหาล้นทับ margin)
        HorizontalLayoutGroup hl = HLG(body, 14f, Pad(0, 24, 0, 0), TextAnchor.UpperLeft, false, true);
        hl.childControlWidth = true;

        // คอลเลกชัน (ซ้าย)
        RectTransform panel = Node("CollectionPanel", body);
        LE(panel, 808f);   // ความกว้างเท่ารูป panel_collection (รูปมีหัวข้อ "MY COLLECTION" อยู่ในตัวแล้ว)
        Img(panel, GhotiAssets.Load("panel_collection"), Color.white, true);   // ห้ามย้อมสี ไม่งั้นข้อความ MY COLLECTION ในรูปเพี้ยนเป็นส้ม
        VLG(panel, 12f, Pad(50, 86, 262, 70), TextAnchor.UpperLeft, true, false);

        RectTransform content = ScrollArea(panel, "ScrollView");
        GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(210f, 250f);
        grid.spacing = new Vector2(18f, 38f);
        grid.padding = Pad(0, 0, 0, 30);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperCenter;
        ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Deck 7 ช่อง (ขวา) — layer 1 บนสุด (เล็กสุด) → 7 ล่างสุด (ใหญ่สุด)
        RectTransform deckCol = Node("DeckColumn", body);
        LE(deckCol, 210f);
        VLG(deckCol, 8f, Pad(0, 0, 8, 8), TextAnchor.MiddleCenter, false, false);

        // ป๊อปอัปรายละเอียดปลา
        RectTransform popup = Node("FishDetailPopup", root);
        popup.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(popup);
        Img(popup, null, Dim, false, true);

        RectTransform box = Node("Panel", popup);
        Center(box, 900f, 1100f);
        Img(box, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(box, 16f, Pad(50, 50, 60, 50), TextAnchor.UpperCenter, true, false);

        RectTransform iconBox = Node("IconFrame", box);
        LE(iconBox, h: 380f);
        Image ring = Img(iconBox, GhotiAssets.Load("slot_fish"), Color.white);
        ring.preserveAspect = true;
        if (ring.sprite == null) { ring.sprite = circle; ring.color = new Color(1f, 1f, 1f, 0.8f); }
        RectTransform iconRt = Node("Icon", iconBox);
        Stretch(iconRt, 60f);
        Image icon = Img(iconRt, null, Color.white);
        icon.preserveAspect = true;

        TMP_Text info = Txt(box, "", 38f, Ink, bodyFont, null, TextAlignmentOptions.TopLeft);
        info.textWrappingMode = TextWrappingModes.Normal;
        LE(info, fh: 1f);

        Button put = PlainButton(box, "PutInDeckButton", "Add to Deck", true, 780f, 120f);
        TMP_Text putLabel = put.GetComponentInChildren<TMP_Text>();
        putLabel.enableAutoSizing = true;
        putLabel.fontSizeMin = 24f;
        putLabel.fontSizeMax = 44f;

        Button close = PlainButton(box, "CloseButton", "X", false, 100f, 100f);
        close.GetComponent<LayoutElement>().ignoreLayout = true;
        RectTransform crt = (RectTransform)close.transform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
        crt.sizeDelta = new Vector2(100f, 100f);
        crt.anchoredPosition = new Vector2(-20f, -20f);

        popup.gameObject.SetActive(false);

        DeckBuilderUI ui = root.gameObject.AddComponent<DeckBuilderUI>();
        Wire(ui, "cardPrefab", cardPrefab);
        Wire(ui, "slotPrefab", slotPrefab);
        Wire(ui, "deckContainer", deckCol);
        Wire(ui, "collectionContainer", content);
        Wire(ui, "deckCountText", null);
        Wire(ui, "infoText", info);
        Wire(ui, "toggleButton", put);
        Wire(ui, "toggleButtonLabel", putLabel);
        Wire(ui, "detailPopup", popup.gameObject);
        Wire(ui, "detailIcon", icon);
        Wire(ui, "detailCloseButton", close);
        Wire(ui, "toolbarParent", toolbar);
        WireFloat(ui, "toolbarHeight", 80f);
        WireFloat(ui, "layerButtonWidth", 200f);
        Wire(ui, "labelFont", titleFont);
        Wire(ui, "tabSprite", GhotiAssets.Load("tab_white"));
        WireColor(ui, "labelColor", Brown);
        WireColor(ui, "chipOnColor", new Color32(0x04, 0xDE, 0xD7, 0xFF));
        WireColor(ui, "chipOffColor", Color.white);

        return root.gameObject;
    }

    private static GameObject BuildGacha(Transform safe)
    {
        RectTransform root = ScreenRoot("GachaScreen", safe, Pad(30, 30, 80, 360), 12f, true);
        TopBar(root);

        RectTransform box = Node("GachaBox", root);
        LE(box, h: 800f);
        RectTransform machine = Node("Machine", box);
        Stretch(machine);
        machine.offsetMin = new Vector2(0f, -300f);   // Bottom = -300
        machine.offsetMax = new Vector2(0f, -175f);   // Top = 175 (ค่าตามช่อง Top ใน Inspector)
        Sprite ms = GhotiAssets.Load("gacha_machine");
        Image mi = Img(machine, ms, ms != null ? Color.white : new Color32(0xA9, 0x6B, 0xE0, 0xFF));
        mi.preserveAspect = true;
        if (ms == null) mi.sprite = circle;

        RectTransform spacer = Node("Spacer", root);
        LE(spacer, fh: 1f);

        // ซ่อนข้อความการันตี Epic+ ไว้ก่อน (GachaUI ยังรองรับ ถ้า pityText = null จะข้าม)
        TMP_Text pity = null;

        // ปุ่มสุ่มฟรีด้วยการดูโฆษณา (อยู่เหนือปุ่ม PULL)
        RectTransform adRow = Node("AdPullRow", root);
        LE(adRow, h: 120f);
        HLG(adRow, 0f, Pad(0, 0, 0, 0), TextAnchor.MiddleCenter, false, false);
        Button adPull = PlainButton(adRow, "AdPullButton", "Watch Ad: Free Pull", true, 880f, 110f);
        TMP_Text adPullLabel = adPull.GetComponentInChildren<TMP_Text>();

        RectTransform buttons = Node("PullButtons", root);
        LE(buttons, h: 160f);
        HLG(buttons, 30f, Pad(0, 0, 0, 0), TextAnchor.MiddleCenter, false, false);

        // รูปปุ่มจาก Figma มีข้อความ "1 PULL / 100 COINS" ในรูปแล้ว → ไม่ใส่ข้อความทับ
        Button one = MakeButton(buttons, "Pull1Button", "btn_pull1_text", 425f, 150f, "", "btn_plain_teal");
        Button ten = MakeButton(buttons, "Pull10Button", "btn_pull10_text", 425f, 150f, "", "btn_plain_pink");
        TMP_Text oneLabel = null, tenLabel = null;

        // ป๊อปอัปผลสุ่ม
        RectTransform popup = Node("ResultPopup", root);
        popup.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(popup);
        Img(popup, null, Dim, false, true);

        RectTransform panel = Node("Panel", popup);
        Center(panel, 900f, 1040f);
        Img(panel, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(panel, 16f, Pad(40, 40, 56, 44), TextAnchor.UpperCenter, true, false);

        RectTransform area = Node("ResultArea", panel);
        LE(area, h: 480f);
        RectTransform resultRt = Node("ResultImage", area);
        Stretch(resultRt, 20f);
        Image result = Img(resultRt, null, Color.white);
        result.preserveAspect = true;

        RectTransform gridRt = Node("MultiResultGrid", area);
        Stretch(gridRt);
        GridLayoutGroup grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(150f, 150f);
        grid.spacing = new Vector2(12f, 12f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.childAlignment = TextAnchor.MiddleCenter;

        TMP_Text resultText = Txt(panel, "", 44f, Ink, bodyFont);
        resultText.textWrappingMode = TextWrappingModes.Normal;
        LE(resultText, h: 190f);

        Button ok = PlainButton(panel, "ResultCloseButton", "OK", true, 360f, 120f);
        popup.gameObject.SetActive(false);

        GachaUI ui = root.gameObject.AddComponent<GachaUI>();
        Wire(ui, "pullButton", one);
        Wire(ui, "pullButtonLabel", oneLabel);
        Wire(ui, "pityText", pity);
        Wire(ui, "resultImage", result);
        Wire(ui, "resultText", resultText);
        Wire(ui, "pullTenButton", ten);
        Wire(ui, "pullTenButtonLabel", tenLabel);
        Wire(ui, "adPullButton", adPull);
        Wire(ui, "adPullLabel", adPullLabel);
        Wire(ui, "multiResultGrid", gridRt);
        Wire(ui, "resultPopup", popup.gameObject);
        Wire(ui, "resultCloseButton", ok);
        Wire(ui, "revealFont", titleFont);
        Wire(ui, "revealButtonSprite", GhotiAssets.Load("btn_plain_pink"));

        return root.gameObject;
    }

    /// ปุ่ม PULL ตามเรฟ Figma: ชื่อปุ่มตัวใหญ่ + ราคาตัวเล็กอยู่ในปุ่ม (ซ้ายฟ้าเขียว / ขวาชมพู)
    private static Button PullButton(RectTransform parent, string name, bool teal, string title, out TMP_Text costLabel)
    {
        const float w = 425f, h = 150f;
        Button b = PlainButton(parent, name, title, teal, w, h);
        RectTransform rt = (RectTransform)b.transform;
        TMP_Text main = rt.GetComponentInChildren<TMP_Text>();
        main.fontSizeMax = 72f;
        RectTransform mr = (RectTransform)main.transform;
        mr.offsetMin = new Vector2(16f, h * 0.30f);
        mr.offsetMax = new Vector2(-16f, -8f);

        costLabel = Txt(rt, "", 30f, Color.white, titleFont, teal ? outlineTeal : outlinePink);
        costLabel.enableAutoSizing = true;
        costLabel.fontSizeMin = 16f;
        costLabel.fontSizeMax = 30f;
        RectTransform cr = (RectTransform)costLabel.transform;
        cr.offsetMin = new Vector2(16f, 8f);
        cr.offsetMax = new Vector2(-16f, -h * 0.70f);
        return b;
    }

    private static GameObject BuildLeaderboard(Transform safe, LeaderboardRowUI rowPrefab)
    {
        RectTransform root = ScreenRoot("LeaderboardScreen", safe, Pad(30, 30, 80, 360), 12f, true);
        TopBar(root);

        Sprite headerSprite = GhotiAssets.Load("title_leaderboard");
        if (headerSprite != null)
        {
            RectTransform header = Node("Title", root);
            LE(header, h: 170f);
            Img(header, headerSprite, Color.white).preserveAspect = true;   // หัวข้อเป็นรูปจาก Figma
        }
        else
        {
            TMP_Text title = Txt(root, "Leaderboard", 130f, new Color32(0xF2, 0x6D, 0x6D, 0xFF), titleFont, outlineCream);
            LE(title, h: 170f);
        }

        RectTransform panelBox = Node("PanelBox", root);
        LE(panelBox, fh: 1f);
        HLG(panelBox, 0f, Pad(0, 0, 0, 0), TextAnchor.UpperCenter, false, true);

        RectTransform panel = Node("Panel", panelBox);
        LE(panel, 815f);
        Img(panel, GhotiAssets.Load("panel_leaderboard"), Color.white, true);   // ไม่ย้อมสี — รูปมีสีครบแล้ว
        VLG(panel, 8f, Pad(61, 61, 60, 60), TextAnchor.UpperCenter, true, true);

        LeaderboardUI ui = root.gameObject.AddComponent<LeaderboardUI>();
        Wire(ui, "rowContainer", panel);
        Wire(ui, "rowPrefab", rowPrefab);

        // สถานะการโหลด (Loading... / error) + ปุ่ม Retry — วางทับกลาง Panel ไม่รบกวน layout ของแถว
        RectTransform status = Node("StatusOverlay", panel);
        status.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(status);
        TMP_Text statusTxt = Txt(status, "", 44f, new Color32(0x2B, 0x5C, 0x8A, 0xFF), bodyFont, null);
        ((RectTransform)statusTxt.transform).anchorMin = new Vector2(0f, 0.45f);
        ((RectTransform)statusTxt.transform).anchorMax = new Vector2(1f, 0.65f);
        ((RectTransform)statusTxt.transform).offsetMin = ((RectTransform)statusTxt.transform).offsetMax = Vector2.zero;
        RectTransform retry = Node("RetryButton", status);
        Center(retry, 320f, 100f);
        retry.anchoredPosition = new Vector2(0f, -40f);
        Img(retry, null, new Color32(0xF2, 0x6D, 0x6D, 0xFF), false, true);
        Button retryBtn = retry.gameObject.AddComponent<Button>();
        TMP_Text retryLabel = Txt(retry, "Retry", 44f, Color.white, titleFont, outlineCream);
        retry.gameObject.SetActive(false);
        Wire(ui, "statusText", statusTxt);
        Wire(ui, "retryButton", retryBtn);
        return root.gameObject;
    }

    private static GameObject BuildShop(Transform safe)
    {
        RectTransform root = ScreenRoot("ShopScreen", safe, Pad(30, 30, 80, 360), 12f, true);
        TopBar(root);

        TMP_Text title = Txt(root, "Shop", 120f, BlueText, titleFont, outlineCream);
        LE(title, h: 150f);

        RectTransform panel = Node("Panel", root);
        LE(panel, fh: 1f);
        Img(panel, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(panel, 16f, Pad(40, 40, 44, 40), TextAnchor.UpperCenter, true, false);

        TMP_Text freeLabel = Txt(panel, "Free Coins", 38f, new Color32(0x2B, 0x5C, 0x8A, 0xFF), bodyFont, null, TextAlignmentOptions.MidlineLeft);
        LE(freeLabel, h: 50f);

        ShopRow(panel, "AdRow", 110f, "Watch Ad", "", "Free", false, out Button adBtn, out TMP_Text adBtnLabel, out TMP_Text adDesc);

        TMP_Text buyLabel = Txt(panel, "Buy Coins", 38f, new Color32(0x2B, 0x5C, 0x8A, 0xFF), bodyFont, null, TextAlignmentOptions.MidlineLeft);
        LE(buyLabel, h: 50f);

        int[] coins = { 100, 550, 1200 };
        string[] ids = { IAPService.Coins100, IAPService.Coins550, IAPService.Coins1200 };
        string[] prices = { "THB 35", "THB 179", "THB 359" };
        string[] notes = { "1 fish pull", "About 5 fish pulls", "About 12 fish pulls" };
        float[] iconSizes = { 92f, 110f, 128f };
        Button[] packButtons = new Button[3];
        for (int i = 0; i < 3; i++)
        {
            ShopRow(panel, "PackRow" + (i + 1), iconSizes[i], coins[i].ToString("N0") + " Coins", notes[i], prices[i], true,
                out packButtons[i], out _, out _);
        }

        TMP_Text status = Txt(panel, "", 34f, Ink, bodyFont);
        LE(status, h: 56f);

        ShopUI ui = root.gameObject.AddComponent<ShopUI>();
        Wire(ui, "adButton", adBtn);
        Wire(ui, "adButtonLabel", adBtnLabel);
        Wire(ui, "adDescription", adDesc);
        Wire(ui, "statusText", status);

        SerializedObject so = new SerializedObject(ui);
        SerializedProperty arr = so.FindProperty("packs");
        arr.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            SerializedProperty e = arr.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("productId").stringValue = ids[i];
            e.FindPropertyRelative("coins").intValue = coins[i];
            e.FindPropertyRelative("buyButton").objectReferenceValue = packButtons[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        return root.gameObject;
    }

    /// แถวสินค้า: [ไอคอนเหรียญ] [ชื่อ / คำอธิบาย] [ปุ่ม]
    private static void ShopRow(RectTransform parent, string name, float iconSize, string title, string desc, string buttonText,
        bool teal, out Button button, out TMP_Text buttonLabel, out TMP_Text descText)
    {
        RectTransform row = Node(name, parent);
        LE(row, h: 168f);
        Img(row, GhotiAssets.Load("row_white"), new Color(1f, 1f, 1f, 0.95f), true);
        HLG(row, 20f, Pad(24, 24, 12, 12), TextAnchor.MiddleLeft, false, false);

        RectTransform iconBox = Node("Icon", row);
        LE(iconBox, 130f, 130f);
        RectTransform coin = Node("Coin", iconBox);
        Center(coin, iconSize, iconSize);
        Sprite cs = GhotiAssets.Load("icon_coin");
        Image ci = Img(coin, cs != null ? cs : circle, cs != null ? Color.white : new Color32(0xFF, 0xC2, 0x1A, 0xFF));
        ci.preserveAspect = true;

        RectTransform texts = Node("Texts", row);
        LE(texts, fw: 1f);
        VLG(texts, 2f, Pad(0, 0, 0, 0), TextAnchor.MiddleLeft, true, false);
        TMP_Text t = Txt(texts, title, 42f, Ink, titleFont, null, TextAlignmentOptions.MidlineLeft);
        LE(t, h: 60f);
        descText = Txt(texts, desc, 30f, new Color32(0x6B, 0x5A, 0x44, 0xFF), bodyFont, null, TextAlignmentOptions.TopLeft);
        descText.textWrappingMode = TextWrappingModes.Normal;
        LE(descText, h: 80f);

        button = PlainButton(row, name + "Button", buttonText, teal, 250f, 110f);
        buttonLabel = button.GetComponentInChildren<TMP_Text>();
    }

    // ================================================================ shared parts

    private static void TopBar(RectTransform parent, int sidePad = 0)
    {
        RectTransform bar = Node("TopBar", parent);
        LE(bar, h: 150f);
        HLG(bar, 16f, Pad(sidePad, sidePad, 0, 0), TextAnchor.MiddleLeft, false, false);

        RectTransform logo = Node("Logo", bar);
        LE(logo, 300f, 120f);
        Sprite ls = GhotiAssets.Load("logo_ghoti");
        if (ls != null) Img(logo, ls, Color.white).preserveAspect = true;
        else Txt(logo, "GHOTI", 90f, Color.white, titleFont, outlineDark, TextAlignmentOptions.MidlineLeft);

        RectTransform spacer = Node("Spacer", bar);
        LE(spacer, fw: 1f);

        CoinPill(bar);
        SettingsButton(bar);
    }

    /// แถบเหรียญ: [เหรียญ] ตัวเลข [+]  (รูปมีเหรียญซ้าย/ปุ่ม + ขวา ตรงกลางว่างให้ใส่ตัวเลข)
    private static void CoinPill(RectTransform parent)
    {
        RectTransform pill = Node("CoinPill", parent);
        LE(pill, 380f, 98f);
        Sprite s = GhotiAssets.Load("pill_coin");
        Image img = Img(pill, s, s != null ? Color.white : new Color(1f, 1f, 1f, 0.55f), false, true);
        img.preserveAspect = true;

        TMP_Text amount = Txt(pill, "0", 46f, Brown, titleFont, null);
        RectTransform art = (RectTransform)amount.transform;
        art.offsetMin = new Vector2(104f, 6f);
        art.offsetMax = new Vector2(-104f, -6f);
        amount.enableAutoSizing = true;
        amount.fontSizeMin = 22f;
        amount.fontSizeMax = 46f;
        coinTexts.Add(amount);

        RectTransform plus = Node("PlusButton", pill);
        plus.anchorMin = plus.anchorMax = plus.pivot = new Vector2(1f, 0.5f);
        plus.sizeDelta = new Vector2(100f, 98f);
        plus.anchoredPosition = Vector2.zero;
        Image hit = Img(plus, null, new Color(1f, 1f, 1f, 0f), false, true);
        Button pb = plus.gameObject.AddComponent<Button>();
        pb.targetGraphic = hit;
        pb.transition = Selectable.Transition.None;
        NoNav(pb);
        plusButtons.Add(pb);
    }

    private static Button SettingsButton(RectTransform parent)
    {
        Button b = MakeButton(parent, "SettingsButton", "btn_settings", 120f, 120f, "", "btn_plain_pink");
        settingsButtons.Add(b);
        return b;
    }

    private static GameObject BuildNav(Transform safe, out Button gacha, out Button deck, out Button go, out Button board, out Button shop)
    {
        RectTransform nav = Node("BottomNav", safe);
        nav.anchorMin = new Vector2(0f, 0f);
        nav.anchorMax = new Vector2(1f, 0f);
        nav.pivot = new Vector2(0.5f, 0f);
        nav.sizeDelta = new Vector2(0f, 250f);
        nav.anchoredPosition = new Vector2(0f, 35f);
        // ความกว้างช่องวัดจากตำแหน่งกึ่งกลางไอคอนในดีไซน์ Figma (ช่องกว้างกว่าไอคอนปกติ ไอคอนตอนเลือกใหญ่กว่าช่องได้)
        HLG(nav, 12f, Pad(0, 0, 0, 0), TextAnchor.MiddleCenter, false, false);   // 5 ช่องกว้างเท่ากัน → GO อยู่กลางจอพอดี ช่องไอคอนเว้นเท่ากัน

        // ไอคอนย่อเหลือ 85% และเว้นช่องกว้างขึ้นกว่า Figma เล็กน้อย (ตามที่ขอ)
        gacha = NavItem(nav, "NavGacha", "nav_gacha", 200f);
        deck = NavItem(nav, "NavDeck", "nav_deck", 200f);

        RectTransform goBox = Node("GoBox", nav);
        LE(goBox, 200f, 220f);
        UIIdleMotion pulse = goBox.gameObject.AddComponent<UIIdleMotion>();
        pulse.pulseAmount = 0.03f;
        pulse.pulseSpeed = 3f;
        go = MakeButton(goBox, "NavGo", "btn_go", 210f, 210f, "", "btn_plain_pink");
        Stretch((RectTransform)go.transform);
        // ยกขึ้น 7 px ให้กึ่งกลางแนวตั้งตรงกับวงกลมของปุ่มที่เลือก (ไอคอนที่เลือกมีป้ายชื่อห้อยลงล่าง จึงดูสูงกว่า)
        ((RectTransform)go.transform).offsetMin = new Vector2(-5f, 7f);
        ((RectTransform)go.transform).offsetMax = new Vector2(5f, 7f);

        board = NavItem(nav, "NavLeaderboard", "nav_board", 200f);
        shop = NavItem(nav, "NavShop", "nav_shop", 200f);
        return nav.gameObject;
    }

    /// ปุ่มแถบล่าง: ช่องคงที่ + รูปไอคอนติดขอบล่าง (รูปตอนเลือกใหญ่กว่า จึงสลับรูปโดยไม่ดัน Layout)
    private static Button NavItem(RectTransform nav, string name, string baseName, float width)
    {
        RectTransform cell = Node(name, nav);
        LE(cell, width, 250f);

        Image hit = Img(cell, null, new Color(1f, 1f, 1f, 0f), false, true);
        Button b = cell.gameObject.AddComponent<Button>();
        b.targetGraphic = hit;
        b.transition = Selectable.Transition.None;
        NoNav(b);
        cell.gameObject.AddComponent<ButtonBounce>();

        Sprite normal = GhotiAssets.Load(baseName);
        Sprite active = GhotiAssets.Load(baseName + "_active");

        RectTransform icon = Node("Icon", cell);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.pivot = new Vector2(0.5f, 0.5f);
        icon.anchoredPosition = Vector2.zero;
        icon.localScale = new Vector3(0.85f, 0.85f, 1f);
        Image ii = Img(icon, normal, normal != null ? Color.white : new Color(1f, 1f, 1f, 0.7f));
        ii.preserveAspect = true;
        if (normal != null) ii.SetNativeSize();
        else icon.sizeDelta = new Vector2(120f, 120f);

        NavButtonView view = cell.gameObject.AddComponent<NavButtonView>();
        Wire(view, "icon", ii);
        Wire(view, "normal", normal);
        Wire(view, "active", active);
        return b;
    }

    private static GameObject BuildPopup(Transform safe, string name, string title, string body)
    {
        RectTransform root = Node(name, safe);
        Stretch(root);
        Img(root, null, Dim, false, true);

        RectTransform panel = Node("Panel", root);
        Center(panel, 900f, 1000f);
        Img(panel, GhotiAssets.Load("panel_shop"), new Color32(0xD9, 0xEF, 0xFF, 0xFF), true);
        VLG(panel, 20f, Pad(56, 56, 60, 50), TextAnchor.UpperCenter, true, false);

        TMP_Text t = Txt(panel, title, 76f, BlueText, titleFont, outlineCream);
        LE(t, h: 120f);

        TMP_Text b = Txt(panel, body, 40f, Ink, bodyFont, null, TextAlignmentOptions.TopLeft);
        b.textWrappingMode = TextWrappingModes.Normal;
        LE(b, fh: 1f);

        Button close = PlainButton(panel, "CloseButton", "Close", false, 380f, 120f);
        closeButtons.Add(close);
        return root.gameObject;
    }

    // ================================================================ prefabs

    private static FishCardUI BuildCardPrefab()
    {
        RectTransform root = Node("FishCardV2", null);
        root.sizeDelta = new Vector2(210f, 250f);
        LE(root, 210f, 250f);
        root.gameObject.AddComponent<ButtonBounce>().pressedScale = 0.94f;

        // กรอบเลือก (อยู่หลังการ์ด) — ลูกตัวแรกวาดก่อน
        RectTransform sel = Node("SelectedFrame", root);
        Stretch(sel, -10f);
        Image selImg = Img(sel, GhotiAssets.Load("row_white"), Yellow, true);
        selImg.raycastTarget = false;

        RectTransform frameRt = Node("Frame", root);
        Stretch(frameRt);
        Sprite common = GhotiAssets.Load("card_common");
        Image frame = Img(frameRt, common, common != null ? Color.white : new Color32(0xCF, 0xCF, 0xCF, 0xFF), false, true);
        Button button = frameRt.gameObject.AddComponent<Button>();
        button.targetGraphic = frame;
        button.transition = Selectable.Transition.None;
        NoNav(button);

        RectTransform iconRt = Node("Icon", root);
        iconRt.anchorMin = new Vector2(0.14f, 0.34f);
        iconRt.anchorMax = new Vector2(0.86f, 0.90f);
        iconRt.offsetMin = iconRt.offsetMax = Vector2.zero;
        Image icon = Img(iconRt, null, Color.white);
        icon.preserveAspect = true;

        TMP_Text locked = Txt(root, "?", 110f, Color.white, titleFont, outlineDark);
        locked.name = "LockedOverlay";
        RectTransform lrt = (RectTransform)locked.transform;
        lrt.anchorMin = new Vector2(0.14f, 0.34f);
        lrt.anchorMax = new Vector2(0.86f, 0.90f);
        lrt.offsetMin = lrt.offsetMax = Vector2.zero;

        // กล่องเขียวทับแถบชื่อปลาเมื่ออยู่ใน Deck (ชั่วคราว จนกว่าจะมีรูปปุ่มจริง)
        RectTransform inDeck = Node("InDeckBadge", root);
        inDeck.anchorMin = new Vector2(0.14f, 0.148f);
        inDeck.anchorMax = new Vector2(0.86f, 0.278f);
        inDeck.offsetMin = inDeck.offsetMax = Vector2.zero;
        Img(inDeck, GhotiAssets.Load("row_white"), new Color32(0x3F, 0xCB, 0x6B, 0xFF), true).raycastTarget = false;
        // ข้อความ "In deck" แสดงผ่านแถบชื่อ (FishCardUI เปลี่ยนข้อความให้) กล่องนี้เป็นแค่พื้นสีเขียว

        RectTransform nameRt = Node("NameBar", root);
        nameRt.anchorMin = new Vector2(0.14f, 0.148f);   // ขึ้น 10 px แล้วลง 3 px (รวม +7 px จากเดิม)
        nameRt.anchorMax = new Vector2(0.86f, 0.278f);
        nameRt.offsetMin = nameRt.offsetMax = Vector2.zero;
        TMP_Text nameText = Txt(nameRt, "NAME", 28f, new Color32(0x5C, 0x43, 0x00, 0xFF), titleFont);
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 12f;
        nameText.fontSizeMax = 28f;

        TMP_Text order = LayerBadge(root, 64f, 34f);

        FishCardUI ui = root.gameObject.AddComponent<FishCardUI>();
        Wire(ui, "button", button);
        Wire(ui, "icon", icon);
        Wire(ui, "nameText", nameText);
        Wire(ui, "orderText", order);
        Wire(ui, "lockedOverlay", locked.gameObject);
        Wire(ui, "inDeckBadge", inDeck.gameObject);
        Wire(ui, "selectedFrame", sel.gameObject);
        Wire(ui, "frame", frame);
        Wire(ui, "rarityText", null);

        // รูปการ์ดตามความแรร์: Common, Rare, Epic, Legendary + รูปล็อก
        Sprite[] sprites =
        {
            GhotiAssets.Load("card_common"), GhotiAssets.Load("card_rare"),
            GhotiAssets.Load("card_epic"), GhotiAssets.Load("card_gold")
        };
        Sprite lockedSprite = GhotiAssets.Load("card_locked");
        bool all = lockedSprite != null;
        foreach (Sprite sp in sprites) if (sp == null) all = false;
        if (all)
        {
            WireArray(ui, "raritySprites", sprites);
            Wire(ui, "lockedSprite", lockedSprite);
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, CardPrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab.GetComponent<FishCardUI>();
    }

    /// ช่อง Deck แบบวงกลม (slot_fish) — ขนาดจริงถูกตั้งตาม layer โดย DeckBuilderUI
    private static FishCardUI BuildSlotPrefab()
    {
        RectTransform root = Node("FishSlot", null);
        root.sizeDelta = new Vector2(150f, 150f);
        LE(root, 150f, 150f);
        root.gameObject.AddComponent<ButtonBounce>().pressedScale = 0.94f;

        RectTransform sel = Node("SelectedFrame", root);
        Stretch(sel, -12f);
        Image selImg = Img(sel, circle, new Color(Yellow.r, Yellow.g, Yellow.b, 0.9f));
        selImg.raycastTarget = false;

        RectTransform ringRt = Node("Ring", root);
        Stretch(ringRt);
        Sprite rs = GhotiAssets.Load("slot_fish");
        Image ring = Img(ringRt, rs != null ? rs : circle, rs != null ? Color.white : new Color(1f, 1f, 1f, 0.85f), false, true);
        ring.preserveAspect = true;

        RectTransform iconRt = Node("Icon", root);
        iconRt.anchorMin = new Vector2(0.16f, 0.16f);
        iconRt.anchorMax = new Vector2(0.84f, 0.84f);
        iconRt.offsetMin = iconRt.offsetMax = Vector2.zero;
        Image icon = Img(iconRt, null, Color.white);
        icon.preserveAspect = true;

        // ช่อง Deck ไม่แสดงเลข layer (ตามดีไซน์)

        // ฟิลด์ที่ FishCardUI บังคับมี แต่ช่องวงกลมไม่แสดง: ซ่อน + ขนาดศูนย์ (กันแตะโดนพื้นที่ชื่อ)
        RectTransform nameHolder = Node("NameHolder", root);
        nameHolder.anchorMin = nameHolder.anchorMax = new Vector2(0.5f, 0.5f);
        nameHolder.sizeDelta = Vector2.zero;
        TMP_Text nameText = Txt(nameHolder, "", 20f, Ink, bodyFont);
        nameHolder.gameObject.SetActive(false);

        RectTransform locked = Node("LockedOverlay", root);
        locked.gameObject.SetActive(false);
        RectTransform inDeck = Node("InDeckBadge", root);
        inDeck.gameObject.SetActive(false);

        FishCardUI ui = root.gameObject.AddComponent<FishCardUI>();
        Wire(ui, "button", null);
        Wire(ui, "icon", icon);
        Wire(ui, "nameText", nameText);
        Wire(ui, "orderText", null);
        Wire(ui, "lockedOverlay", locked.gameObject);
        Wire(ui, "inDeckBadge", inDeck.gameObject);
        Wire(ui, "selectedFrame", sel.gameObject);
        Wire(ui, "frame", null);
        Wire(ui, "rarityText", null);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, SlotPrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab.GetComponent<FishCardUI>();
    }

    private static LeaderboardRowUI BuildRowPrefab()
    {
        RectTransform root = Node("LeaderboardRow", null);
        root.sizeDelta = new Vector2(700f, 100f);
        LE(root, h: 100f, fh: 1f);
        Image bg = Img(root, GhotiAssets.Load("row_leaderboard"), Color.white, true);   // ไม่ย้อมสี (ย้อมซ้ำทำให้เข้มเกิน)
        HLG(root, 14f, Pad(34, 34, 0, 0), TextAnchor.MiddleLeft, false, false);

        Color rowInk = new Color32(0x38, 0x21, 0x00, 0xFF);

        TMP_Text rank = Txt(root, "#1", 44f, rowInk, titleFont, null, TextAlignmentOptions.MidlineLeft);
        LE(rank, 120f, 84f);

        RectTransform avatarRt = Node("Avatar", root);
        LE(avatarRt, 76f, 76f);
        Image avatar = Img(avatarRt, circle, Color.white);
        TMP_Text initial = Txt(avatarRt, "?", 44f, rowInk, titleFont);

        TMP_Text nameText = Txt(root, "Username", 40f, rowInk, titleFont, null, TextAlignmentOptions.MidlineLeft);
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 20f;
        nameText.fontSizeMax = 40f;
        LE(nameText, h: 84f, fw: 1f);

        TMP_Text score = Txt(root, "0", 38f, rowInk, titleFont, null, TextAlignmentOptions.MidlineRight);
        LE(score, 200f, 84f);

        LeaderboardRowUI ui = root.gameObject.AddComponent<LeaderboardRowUI>();
        Wire(ui, "rankText", rank);
        Wire(ui, "avatar", avatar);
        Wire(ui, "avatarInitial", initial);
        Wire(ui, "nameText", nameText);
        Wire(ui, "scoreText", score);
        Wire(ui, "background", bg);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, RowPrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab.GetComponent<LeaderboardRowUI>();
    }

    /// วงกลมเลข layer มุมซ้ายบนของการ์ด/ช่อง
    private static TMP_Text LayerBadge(RectTransform parent, float size, float fontSize)
    {
        RectTransform badge = Node("LayerBadge", parent);
        badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0f, 1f);
        badge.sizeDelta = new Vector2(size, size);
        badge.anchoredPosition = new Vector2(-4f, 4f);
        Img(badge, circle, new Color32(0x04, 0xDE, 0xD7, 0xFF)).raycastTarget = false;
        return Txt(badge, "1", fontSize, Color.white, titleFont, outlineDark);
    }

    // ================================================================ layout / widget helpers

    private static RectOffset Pad(int l, int r, int t, int b) => new RectOffset(l, r, t, b);

    /// หน้าจอเต็ม SafePanel จัดเรียงลูกแนวตั้งด้วย VerticalLayoutGroup
    private static RectTransform ScreenRoot(string name, Transform safe, RectOffset pad, float spacing, bool expandWidth)
    {
        RectTransform rt = Node(name, safe);
        Stretch(rt);
        VLG(rt, spacing, pad, TextAnchor.UpperCenter, expandWidth, false);
        return rt;
    }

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

    private static HorizontalLayoutGroup HLG(Component c, float spacing, RectOffset pad, TextAnchor align, bool expandW, bool expandH)
    {
        HorizontalLayoutGroup h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = pad;
        h.childAlignment = align;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = expandW;
        h.childForceExpandHeight = expandH;
        return h;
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

    private static RectTransform Node(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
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
        TMP_FontAsset use = font != null ? font : bodyFont;
        bool thai = HasThai(text);
        if (outline != null && font == titleFont)
        {
            if (thai && bodyFont != null)
            {
                // Cherry Bomb ไม่มีตัวอักษรไทย → ใช้ Sarabun (หนา) พร้อมขอบสีเดียวกัน ไม่งั้นข้อความไทยจะไม่มีขอบ
                use = bodyFont;
                t.fontSharedMaterial = GhotiAssets.OutlineMaterial(bodyFont, outline.name + " Thai",
                    outline.GetColor(ShaderUtilities.ID_OutlineColor), outline.GetFloat(ShaderUtilities.ID_OutlineWidth));
                t.fontStyle = FontStyles.Bold;
            }
            else
            {
                t.fontSharedMaterial = outline;
            }
        }
        t.font = use;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static bool HasThai(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s) if (c >= 0x0E00 && c <= 0x0E7F) return true;
        return false;
    }

    private static void NoNav(Selectable s)
    {
        Navigation n = s.navigation;
        n.mode = Navigation.Mode.None;
        s.navigation = n;
    }

    /// ปุ่มรูป: ใช้รูปจาก Figma (ข้อความอยู่ในรูปแล้ว) — ถ้าไม่มีรูปใช้ปุ่มสำรอง + ข้อความ
    private static Button MakeButton(RectTransform parent, string name, string sprite, float w, float h, string fallbackLabel, string fallbackSprite)
    {
        Sprite s = GhotiAssets.Load(sprite);
        bool has = s != null;

        RectTransform rt = Node(name, parent);
        LE(rt, w, h);
        Image img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = true;
        if (has)
        {
            img.sprite = s;
            img.preserveAspect = true;
        }
        else
        {
            Sprite fb = GhotiAssets.Load(fallbackSprite);
            img.sprite = fb;
            if (fb != null) img.type = Image.Type.Sliced;
        }

        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        StyleButton(b);
        rt.gameObject.AddComponent<ButtonBounce>();

        // รูปปุ่มจาก Figma ไม่มีข้อความ → ใส่ข้อความทับเสมอ (ว่าง = ปุ่มไอคอนล้วน เช่น เฟือง)
        if (!string.IsNullOrEmpty(fallbackLabel))
        {
            float max = Mathf.Min(h * 0.42f, 100f);
            TMP_Text t = Txt(rt, fallbackLabel, max, Color.white, titleFont, fallbackSprite == "btn_plain_teal" ? outlineTeal : outlinePink);
            t.enableAutoSizing = true;
            t.fontSizeMin = 20f;
            t.fontSizeMax = max;
            RectTransform tr = (RectTransform)t.transform;
            tr.offsetMin = new Vector2(w * 0.1f, h * 0.08f);
            tr.offsetMax = new Vector2(-w * 0.1f, -h * 0.08f);
        }
        return b;
    }

    /// ปุ่มพื้นเรียบ (ฟ้าเขียว/ชมพู) + ข้อความ — ใช้กับปุ่มทั่วไปที่ดีไซน์ไม่มีรูปเฉพาะ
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

        TMP_Text t = Txt(rt, label, Mathf.Min(h * 0.42f, 56f), Color.white, titleFont, teal ? outlineTeal : outlinePink);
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
        NoNav(b);
    }

    /// ScrollView แนวตั้ง — คืน Content (ใส่ Layout Group + ContentSizeFitter เอง) ตัว ScrollView ยืดตามที่เหลือใน Layout ของพ่อ
    private static RectTransform ScrollArea(RectTransform parent, string name)
    {
        RectTransform sv = Node(name, parent);
        LE(sv, fw: 1f, fh: 1f);
        ScrollRect scroll = sv.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        RectTransform viewport = Node("Viewport", sv);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        Img(viewport, null, new Color(1f, 1f, 1f, 0f), false, true);   // รับการลากในช่องว่าง

        RectTransform content = Node("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    // ================================================================ serialized wiring

    private static void Wire(Object target, string field, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            Debug.LogError($"[MenuUIBuilder] {target.GetType().Name} ไม่มีฟิลด์ {field}");
            return;
        }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireArray(Object target, string field, Object[] values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            Debug.LogError($"[MenuUIBuilder] {target.GetType().Name} ไม่มีฟิลด์ {field}");
            return;
        }
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireFloat(Object target, string field, float value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) return;
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireColor(Object target, string field, Color value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) return;
        p.colorValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
