using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// หน้าจัด Deck: ช่องที่ N ของ Deck = merging layer N และปลาแต่ละตัวใส่ได้เฉพาะ layer ของตัวเอง
/// แถวเครื่องมือเหนือรายการปลา: [ ค้นหา........ ] [ Layer ▼ ]  (เลือกได้หลาย layer เช่น 1, 3, 4)
public class DeckBuilderUI : MonoBehaviour
{
    [SerializeField] private FishCardUI cardPrefab;
    [Tooltip("ช่อง Deck แบบวงกลม (ว่าง = ใช้ cardPrefab) — ขนาดโตตาม layer ผ่าน LayoutElement")]
    [SerializeField] private FishCardUI slotPrefab;
    [SerializeField] private Vector2 slotSizeRange = new Vector2(104f, 196f);
    [SerializeField] private Transform deckContainer;
    [SerializeField] private Transform collectionContainer;

    [SerializeField] private TMP_Text deckCountText;
    [SerializeField] private TMP_Text infoText;

    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text toggleButtonLabel;
    [SerializeField] private Button leftButton;    // ไม่ใช้แล้ว (layer ล็อกตายตัว) — ถูกซ่อน
    [SerializeField] private Button rightButton;

    [Header("ป๊อปอัปรายละเอียดปลา (ว่างได้ = ใช้ infoText ที่อยู่ในหน้าเลย)")]
    [SerializeField] private GameObject detailPopup;
    [SerializeField] private Image detailIcon;
    [SerializeField] private Button detailCloseButton;

    [Header("แถวค้นหา/กรอง (สร้างอัตโนมัติ)")]
    [Tooltip("ที่วางแถว [ค้นหา][Layer] — ว่าง = แทรกเหนือรายการปลาใน Layout Group ของหน้านี้")]
    [SerializeField] private RectTransform toolbarParent;
    [SerializeField] private float toolbarHeight = 64f;
    [SerializeField] private float layerButtonWidth = 220f;
    [Header("หน้าตาแท็บ/ปุ่มเล็ก (ว่าง = แบบเดิม)")]
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private Color labelColor = new Color32(0x38, 0x21, 0x00, 0xFF);
    [SerializeField] private Sprite tabSprite;
    [SerializeField] private Color chipOnColor = new Color(0.22f, 0.56f, 0.95f);
    [SerializeField] private Color chipOffColor = new Color32(0xD6, 0xD6, 0xD6, 0xFF);
    [Header("ปุ่ม Gradient + Stroke + Halftone (สร้างด้วยโค้ด)")]
    [Tooltip("สีปุ่มบนแถบค้นหา (Filter / Clear / Reset Deck)")]
    [SerializeField] private Color buttonColor = new Color32(0x04, 0xE0, 0xD6, 0xFF);
    [Tooltip("สีปุ่มตอนยังไม่ได้เลือก (เลข Layer / ความแรร์ ในป๊อปอัป)")]
    [SerializeField] private Color buttonOffColor = new Color32(0xCF, 0xF5, 0xF3, 0xFF);

    private FishData selected;     // ปลาที่แตะเลือกไว้ (ไฮไลต์) — แตะช่อง Deck เพื่อใส่
    private FishData detailFish;   // ปลาที่เปิดป๊อปอัปรายละเอียดอยู่
    private string query = "";
    private readonly SortedSet<int> layerFilter = new SortedSet<int>();   // ว่าง = ทุก layer
    private readonly HashSet<FishRarity> rarityFilter = new HashSet<FishRarity>();   // ว่าง = ทุกความแรร์

    private readonly List<FishCardUI> deckCards = new List<FishCardUI>();
    private readonly List<FishCardUI> collectionCards = new List<FishCardUI>();

    private TMP_InputField searchInput;
    private TMP_Text layerButtonLabel;
    private RectTransform layerButtonRect;
    private GameObject popupRoot;
    private RectTransform popupPanel;
    private readonly List<(int layer, Image bg, TMP_Text label)> chips = new List<(int, Image, TMP_Text)>();
    private readonly List<(FishRarity rarity, Image bg, TMP_Text label)> rarityChips = new List<(FishRarity, Image, TMP_Text)>();
    private TMP_FontAsset font;

    private CanvasGroup toast;
    private TMP_Text toastText;
    private Coroutine toastRoutine;

    private TMP_Text resetLabel;
    private float resetConfirmUntil;
    private const float ResetConfirmWindow = 3f;

    private void Awake()
    {
        font = infoText != null ? infoText.font : null;
        if (labelFont != null) font = labelFont;

        toggleButton.onClick.AddListener(OnPutDetailFish);
        if (detailCloseButton != null) detailCloseButton.onClick.AddListener(CloseDetail);
        if (leftButton != null) leftButton.gameObject.SetActive(false);
        if (rightButton != null) rightButton.gameObject.SetActive(false);

        BuildToolbar();
        BuildLayerPopup();
        BuildToast();
        BuildResetButton();
    }

    private void Update()
    {
        // หมดเวลายืนยัน → คืนข้อความปุ่ม
        if (resetLabel != null && resetConfirmUntil > 0f && Time.unscaledTime > resetConfirmUntil)
        {
            resetConfirmUntil = 0f;
            resetLabel.text = "Reset Deck";
        }
    }

    private void OnEnable()
    {
        selected = null;
        detailFish = null;
        query = "";
        layerFilter.Clear();
        rarityFilter.Clear();
        if (searchInput != null) searchInput.SetTextWithoutNotify("");
        ClosePopup();
        if (toast != null) toast.alpha = 0f;
        RefreshAll();
    }

    // ---------------------------------------------------------------- refresh

    private void RefreshAll()
    {
        RefreshDeck();
        RefreshCollection();
        RefreshFilterUI();
        UpdateInfo();
    }

    private void RefreshDeck()
    {
        PlayerProfile profile = SaveSystem.Profile;
        FishDatabase db = FishDatabase.Instance;

        Clear(deckContainer);
        deckCards.Clear();

        // แถว Deck: ช่อง 1 (เล็กสุด) → 7 (ใหญ่สุด) ช่องว่างแสดงเป็น "ว่าง"
        int filled = 0;
        for (int layer = 1; layer <= GameSession.MaxDeck; layer++)
        {
            string id = layer - 1 < profile.deckFishIds.Count ? profile.deckFishIds[layer - 1] : "";
            FishData f = db.Get(id);

            FishCardUI card = Instantiate(slotPrefab != null ? slotPrefab : cardPrefab, deckContainer);
            ApplySlotSize(card, layer);
            if (f != null)
            {
                card.Setup(f, true, false, false, null, layer);
                card.WithInfo(OpenDetail);
                filled++;
            }
            else
            {
                card.SetupEmptySlot(layer);
            }
            card.AsSlot(layer, PutInLayer, OnSlotClicked, OnSlotDoubleClicked);
            deckCards.Add(card);
        }

        if (deckCountText != null) deckCountText.text = $"Deck {filled}/{GameSession.MaxDeck}   (layer 1 > 7)";
        UpdateSelectionVisuals();
    }

    /// ช่อง Deck แบบวงกลม: layer 1 เล็กสุด → layer 7 ใหญ่สุด (ให้ VerticalLayoutGroup จัดเรียงให้)
    private void ApplySlotSize(FishCardUI card, int layer)
    {
        if (slotPrefab == null) return;

        float t = GameSession.MaxDeck <= 1 ? 0f : (layer - 1) / (float)(GameSession.MaxDeck - 1);
        float size = Mathf.Lerp(slotSizeRange.x, slotSizeRange.y, t);

        LayoutElement le = card.GetComponent<LayoutElement>();
        if (le == null) le = card.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size;
        le.preferredHeight = size;
    }

    private void RefreshCollection()
    {
        PlayerProfile profile = SaveSystem.Profile;
        FishDatabase db = FishDatabase.Instance;

        Clear(collectionContainer);
        collectionCards.Clear();

        foreach (FishData f in FishSearch.Filter(db.allFish, query))
        {
            if (layerFilter.Count > 0 && !layerFilter.Contains(f.layer)) continue;
            if (rarityFilter.Count > 0 && !rarityFilter.Contains(f.rarity)) continue;

            bool unlocked = profile.IsUnlocked(f.id);
            bool inDeck = profile.deckFishIds.Contains(f.id);

            FishCardUI card = Instantiate(cardPrefab, collectionContainer);
            card.Setup(f, unlocked, inDeck, false, OnCollectionCardClicked, f.layer);
            card.WithInfo(OpenDetail);
            if (unlocked && !inDeck) card.AsDraggable(OnDragStarted);
            collectionCards.Add(card);
        }

        UpdateSelectionVisuals();
    }

    /// ไฮไลต์ปลาที่เลือก + ช่อง Deck ที่มันใส่ได้ (ไม่สร้างการ์ดใหม่ จึงลากต่อได้)
    private void UpdateSelectionVisuals()
    {
        foreach (FishCardUI c in collectionCards)
        {
            if (c != null) c.SetSelected(c.Fish == selected);
        }
        foreach (FishCardUI c in deckCards)
        {
            if (c != null) c.SetSelected(selected != null && c.SlotLayer == selected.layer);
        }
    }

    private void RefreshFilterUI()
    {
        if (layerButtonLabel != null)
        {
            int active = layerFilter.Count + rarityFilter.Count;
            layerButtonLabel.text = active == 0 ? "Filter" : $"Filter ({active})";
        }

        foreach (var chip in chips)
        {
            bool on = layerFilter.Contains(chip.layer);
            chip.bg.color = on ? chipOnColor : buttonOffColor;
            chip.label.color = on ? Color.white : labelColor;
        }

        foreach (var chip in rarityChips)
        {
            bool on = rarityFilter.Contains(chip.rarity);
            chip.bg.color = on ? FishCardUI.RarityColor(chip.rarity) : buttonOffColor;
            chip.label.color = on ? Color.white : labelColor;
        }
    }

    private void Clear(Transform container)
    {
        foreach (Transform child in container)
        {
            child.gameObject.SetActive(false);   // ให้ Layout ไม่นับทันที
            Destroy(child.gameObject);
        }
    }

    // ---------------------------------------------------------------- input

    private void OnSearchChanged(string text)
    {
        query = text ?? "";
        RefreshCollection();
    }

    private void ToggleLayer(int layer)
    {
        if (!layerFilter.Remove(layer)) layerFilter.Add(layer);
        RefreshCollection();
        RefreshFilterUI();
    }

    private void ToggleRarity(FishRarity rarity)
    {
        if (!rarityFilter.Remove(rarity)) rarityFilter.Add(rarity);
        RefreshCollection();
        RefreshFilterUI();
    }

    /// ปุ่ม "ล้างตัวกรอง" ในป๊อปอัป: ล้างทั้ง layer และความแรร์
    private void ClearLayers()
    {
        layerFilter.Clear();
        rarityFilter.Clear();
        RefreshCollection();
        RefreshFilterUI();
    }

    /// ปุ่ม Clear: ล้างทั้งคำค้นหาและตัวกรอง layer
    private void ClearAllFilters()
    {
        query = "";
        if (searchInput != null) searchInput.SetTextWithoutNotify("");
        layerFilter.Clear();
        rarityFilter.Clear();
        RefreshCollection();
        RefreshFilterUI();
    }

    /// แตะรูปปลาในคอลเลกชัน = เลือก/ยกเลิกเลือก (ไฮไลต์เท่านั้น)
    private void OnCollectionCardClicked(FishData fish)
    {
        selected = selected == fish ? null : fish;
        UpdateSelectionVisuals();
    }

    private void OnDragStarted(FishData fish)
    {
        selected = fish;
        UpdateSelectionVisuals();
    }

    /// แตะช่อง Deck 1 ครั้ง = ใส่ปลาที่เลือกไว้ลงช่องนี้
    private void OnSlotClicked(int layer)
    {
        if (selected == null) return;
        PutInLayer(selected, layer);
    }

    /// แตะช่อง Deck 2 ครั้ง = กรองคอลเลกชันให้เหลือ layer นี้
    private void OnSlotDoubleClicked(int layer)
    {
        query = "";
        if (searchInput != null) searchInput.SetTextWithoutNotify("");
        layerFilter.Clear();
        rarityFilter.Clear();
        layerFilter.Add(layer);
        RefreshCollection();
        RefreshFilterUI();
    }

    /// ใส่ปลาลงช่อง layer (จากการแตะช่อง, ลากมาวาง หรือปุ่มในป๊อปอัป)
    private void PutInLayer(FishData fish, int slotLayer)
    {
        PlayerProfile profile = SaveSystem.Profile;

        if (!profile.IsUnlocked(fish.id))
        {
            ShowToast($"{fish.displayName} is locked");
            return;
        }
        if (fish.layer != slotLayer)
        {
            ShowToast($"{fish.displayName} fits Layer {fish.layer} only");
            return;
        }
        if (profile.deckFishIds.Contains(fish.id))
        {
            ShowToast($"{fish.displayName} is already in the Deck");
            return;
        }

        int slot = slotLayer - 1;
        if (slot < 0 || slot >= GameSession.MaxDeck) return;
        while (profile.deckFishIds.Count < GameSession.MaxDeck) profile.deckFishIds.Add("");

        profile.deckFishIds[slot] = fish.id;
        SaveSystem.Save();

        selected = null;
        RefreshAll();
        ShowToast($"{fish.displayName} added to Layer {slotLayer}");
    }

    // ---------------------------------------------------------------- detail popup (แตะชื่อปลา)

    private void OpenDetail(FishData fish)
    {
        detailFish = fish;
        UpdateInfo();
    }

    private void CloseDetail()
    {
        detailFish = null;
        UpdateInfo();
    }

    private void OnPutDetailFish()
    {
        if (detailFish == null) return;
        FishData fish = detailFish;
        detailFish = null;
        PutInLayer(fish, fish.layer);
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        PlayerProfile profile = SaveSystem.Profile;
        FishData f = detailFish;

        if (detailPopup != null) detailPopup.SetActive(f != null);
        if (detailIcon != null && f != null)
        {
            detailIcon.sprite = f.sprite;
            detailIcon.preserveAspect = true;
            detailIcon.color = profile.IsUnlocked(f.id) ? Color.white : new Color(0f, 0f, 0f, 0.85f);
        }

        if (f == null)
        {
            infoText.text = "Tap a fish to see its ability";
            toggleButton.interactable = false;
            toggleButtonLabel.text = "Add to Deck";
            return;
        }

        bool unlocked = profile.IsUnlocked(f.id);
        bool inDeck = profile.deckFishIds.Contains(f.id);

        string ability = f.ability != null
            ? $"<b>{f.ability.abilityName}</b>\n{f.ability.description}"
            : "No special ability";

        string title = unlocked ? f.displayName : "Locked fish";
        string body = unlocked ? ability : ProgressService.UnlockInfo(f);
        infoText.text = $"<size=120%><b>{title}</b></size>\n{f.rarity}  ·  Layer {f.layer}\n\n{body}";

        int slot = f.layer - 1;
        FishData current = slot >= 0 && slot < profile.deckFishIds.Count
            ? FishDatabase.Instance.Get(profile.deckFishIds[slot])
            : null;

        toggleButton.interactable = unlocked && !inDeck;
        if (inDeck)
        {
            toggleButtonLabel.text = $"In Deck (Layer {f.layer})";
        }
        else if (!unlocked)
        {
            toggleButtonLabel.text = "Locked";
        }
        else
        {
            string replaced = current != null ? $" replaces {current.displayName}" : "";
            toggleButtonLabel.text = $"Put in Layer {f.layer}{replaced}";
        }
    }

    // ---------------------------------------------------------------- reset deck (แตะ 2 ครั้งเพื่อยืนยัน)

    /// ปุ่ม "Reset Deck" เหนือคอลัมน์ Deck (หรือท้ายแถวค้นหา ถ้าเป็น layout เก่า)
    private void BuildResetButton()
    {
        RectTransform deckRt = deckContainer as RectTransform;
        bool aboveDeck = toolbarParent != null && deckRt != null && deckRt.parent == transform;

        Button b = NewButton(aboveDeck ? transform : searchInput.transform.parent, "ResetDeckButton", "Reset Deck", out resetLabel, buttonColor);
        resetLabel.enableAutoSizing = true;
        resetLabel.fontSizeMin = 16f;
        resetLabel.fontSizeMax = toolbarHeight * 0.48f;
        b.onClick.AddListener(OnResetDeckPressed);

        if (aboveDeck)
        {
            b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0f);
            float width = deckRt.offsetMax.x - deckRt.offsetMin.x;
            rt.sizeDelta = new Vector2(width, toolbarHeight);
            rt.anchoredPosition = new Vector2(deckRt.offsetMax.x, deckRt.offsetMax.y + 10f);
        }
        else
        {
            LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = toolbarHeight * 2.4f;
            le.minWidth = toolbarHeight * 2.4f;
        }
    }

    private void OnResetDeckPressed()
    {
        if (Time.unscaledTime > resetConfirmUntil)
        {
            resetConfirmUntil = Time.unscaledTime + ResetConfirmWindow;
            resetLabel.text = "Sure? Tap again";
            return;
        }

        resetConfirmUntil = 0f;
        resetLabel.text = "Reset Deck";
        SaveSystem.ClearDeck();
        selected = null;
        RefreshAll();
        ShowToast("Deck cleared — fill all 7 layers before playing");
    }

    // ---------------------------------------------------------------- toast

    private void BuildToast()
    {
        GameObject go = NewUI("Toast", transform);
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(900f, 96f);
        rt.anchoredPosition = new Vector2(0f, 420f);

        Image bg = go.AddComponent<Image>();
        bg.color = new Color(0.1f, 0.1f, 0.14f, 0.85f);
        bg.raycastTarget = false;

        toast = go.AddComponent<CanvasGroup>();
        toast.blocksRaycasts = false;
        toast.alpha = 0f;

        toastText = NewLabel(go.transform, "", 36f);
        toastText.color = Color.white;
        toastText.enableAutoSizing = true;
        toastText.fontSizeMin = 18f;
        toastText.fontSizeMax = 36f;
        Stretch((RectTransform)toastText.transform);
    }

    public void ShowToast(string message)
    {
        if (toast == null) return;
        toast.transform.SetAsLastSibling();
        toastText.text = message;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    private System.Collections.IEnumerator ToastRoutine()
    {
        toast.alpha = 1f;
        yield return new WaitForSeconds(1.6f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            toast.alpha = 1f - t / 0.3f;
            yield return null;
        }
        toast.alpha = 0f;
        toastRoutine = null;
    }

    // ---------------------------------------------------------------- toolbar: [search][Layer ▼]

    private void BuildToolbar()
    {
        GameObject row = NewUI("SearchRow", toolbarParent != null ? toolbarParent : transform);
        HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        if (toolbarParent != null)
        {
            Stretch((RectTransform)row.transform);

            // ล็อกความสูงของแถบค้นหา — ไม่ให้ Layout Group ของหน้าดันให้สูงเต็มพื้นที่ที่เหลือ
            Transform wrap = toolbarParent.parent;
            if (wrap != null)
            {
                LayoutElement wrapLe = wrap.GetComponent<LayoutElement>();
                if (wrapLe == null) wrapLe = wrap.gameObject.AddComponent<LayoutElement>();
                wrapLe.minHeight = toolbarHeight;
                wrapLe.preferredHeight = toolbarHeight;
                wrapLe.flexibleHeight = 0f;
            }
        }
        else
        {
            LayoutElement rowLe = row.AddComponent<LayoutElement>();
            rowLe.minHeight = toolbarHeight;
            rowLe.preferredHeight = toolbarHeight;

            // วางไว้เหนือรายการปลา (ลูกตรงของ panel ที่มี collectionContainer อยู่ข้างใน)
            Transform anchor = collectionContainer;
            while (anchor != null && anchor.parent != transform) anchor = anchor.parent;
            if (anchor != null) row.transform.SetSiblingIndex(anchor.GetSiblingIndex());
        }

        // ช่องค้นหา (ยืดเต็มที่เหลือ)
        GameObject searchGo = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
        searchGo.name = "SearchField";
        searchGo.transform.SetParent(row.transform, false);
        searchGo.AddComponent<LayoutElement>().flexibleWidth = 1f;
        StyleBackground(searchGo.GetComponent<Image>(), chipOffColor);

        searchInput = searchGo.GetComponent<TMP_InputField>();
        searchInput.lineType = TMP_InputField.LineType.SingleLine;
        searchInput.onFocusSelectAll = true;   // แตะแล้วพิมพ์ทับได้เลย
        // เคอร์เซอร์กะพริบตอนแตะช่องค้นหา (ค่าเริ่มต้นของ TMP มองไม่เห็นบนพื้นสว่าง)
        searchInput.customCaretColor = true;
        searchInput.caretColor = labelColor;
        searchInput.caretWidth = 3;
        searchInput.caretBlinkRate = 0.85f;
        searchInput.selectionColor = new Color(chipOnColor.r, chipOnColor.g, chipOnColor.b, 0.35f);
        searchInput.shouldHideMobileInput = true;   // พิมพ์ในช่องเลย เคอร์เซอร์จึงโผล่บนมือถือ
        foreach (TMP_Text t in searchGo.GetComponentsInChildren<TMP_Text>(true))
        {
            if (font != null) t.font = font;
            t.fontSize = toolbarHeight * 0.56f;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.color = labelColor;
        }
        if (searchInput.placeholder is TMP_Text ph)
        {
            ph.text = "Search fish...";
            ph.color = new Color(labelColor.r, labelColor.g, labelColor.b, 0.5f);
        }
        if (searchInput.textViewport != null)
        {
            searchInput.textViewport.offsetMin = new Vector2(18f, 4f);
            searchInput.textViewport.offsetMax = new Vector2(-18f, -4f);
        }
        searchInput.onValueChanged.AddListener(OnSearchChanged);

        // ปุ่ม Layer ▼
        Button layerButton = NewButton(row.transform, "FilterButton", "Filter", out layerButtonLabel, buttonColor);
        LayoutElement le = layerButton.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = layerButtonWidth;
        le.minWidth = layerButtonWidth;
        layerButtonRect = (RectTransform)layerButton.transform;
        layerButtonLabel.alignment = TextAlignmentOptions.MidlineLeft;
        layerButtonLabel.margin = new Vector4(18f, 0f, 46f, 0f);
        layerButtonLabel.enableAutoSizing = true;
        layerButtonLabel.fontSizeMax = toolbarHeight * 0.53f;
        layerButtonLabel.fontSizeMin = 16f;

        GameObject arrow = NewUI("Arrow", layerButton.transform);
        Image arrowImg = arrow.AddComponent<Image>();
        arrowImg.sprite = TriangleSprite();
        arrowImg.color = labelColor;
        arrowImg.raycastTarget = false;
        RectTransform art = (RectTransform)arrow.transform;
        art.anchorMin = art.anchorMax = new Vector2(1f, 0.5f);
        art.pivot = new Vector2(1f, 0.5f);
        art.sizeDelta = new Vector2(22f, 14f);
        art.anchoredPosition = new Vector2(-18f, 0f);

        layerButton.onClick.AddListener(TogglePopup);

        // ปุ่ม Clear: ล้างคำค้นหา + ตัวกรอง layer
        Button clear = NewButton(row.transform, "ClearButton", "Clear", out TMP_Text clearLabel, buttonColor);
        LayoutElement cle = clear.gameObject.AddComponent<LayoutElement>();
        cle.preferredWidth = toolbarHeight * 1.7f;
        cle.minWidth = toolbarHeight * 1.7f;
        clearLabel.fontSize = toolbarHeight * 0.5f;
        clear.onClick.AddListener(ClearAllFilters);
    }

    // ---------------------------------------------------------------- layer popup (multi-select)

    private void BuildLayerPopup()
    {
        // root ครอบทั้ง panel และวาดทับทุกอย่าง (Canvas แยก) — แตะพื้นที่ว่าง = ปิด
        popupRoot = NewUI("LayerFilterPopup", transform);
        popupRoot.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch((RectTransform)popupRoot.transform);

        Image blocker = popupRoot.AddComponent<Image>();
        blocker.color = new Color(0f, 0f, 0f, 0.25f);
        popupRoot.AddComponent<Button>().onClick.AddListener(ClosePopup);

        GameObject panel = NewUI("Panel", popupRoot.transform);
        popupPanel = (RectTransform)panel.transform;
        popupPanel.anchorMin = popupPanel.anchorMax = new Vector2(0.5f, 0.5f);
        popupPanel.pivot = new Vector2(1f, 1f);
        StyleBackground(panel.AddComponent<Image>(), new Color(0.97f, 0.98f, 1f));

        VerticalLayoutGroup v = panel.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(18, 18, 14, 18);
        v.spacing = 12f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        ContentSizeFitter fit = panel.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = NewLabel(panel.transform, "Layer", 26f);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        // ปุ่ม 1–7 (กดเพื่อเปิด/ปิดแต่ละ layer)
        const int columns = 4;
        const float cell = 72f, gap = 10f;
        GameObject grid = NewUI("Layers", panel.transform);
        GridLayoutGroup g = grid.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(cell, cell * 0.85f);
        g.spacing = new Vector2(gap, gap);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = columns;
        int rows = Mathf.CeilToInt(GameSession.MaxDeck / (float)columns);
        LayoutElement gle = grid.AddComponent<LayoutElement>();
        gle.preferredWidth = columns * cell + (columns - 1) * gap;
        gle.preferredHeight = rows * cell * 0.85f + (rows - 1) * gap;

        chips.Clear();
        for (int layer = 1; layer <= GameSession.MaxDeck; layer++)
        {
            int l = layer;
            Button b = NewButton(grid.transform, $"Layer{l}", l.ToString(), out TMP_Text label);
            label.fontSize = 30f;
            b.onClick.AddListener(() => ToggleLayer(l));
            chips.Add((l, b.image, label));
        }

        // ความแรร์ (เลือกได้หลายอัน) — สีปุ่มตอนเลือก = สีการ์ดของความแรร์นั้น
        TMP_Text rarityTitle = NewLabel(panel.transform, "Rarity", 26f);
        rarityTitle.alignment = TextAlignmentOptions.MidlineLeft;
        rarityTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        const int rarityColumns = 2;
        FishRarity[] rarities = (FishRarity[])System.Enum.GetValues(typeof(FishRarity));
        float gridWidth = columns * cell + (columns - 1) * gap;
        float rarityCellW = (gridWidth - (rarityColumns - 1) * gap) / rarityColumns;
        float rarityCellH = cell * 0.7f;
        GameObject rarityGrid = NewUI("Rarities", panel.transform);
        GridLayoutGroup rg = rarityGrid.AddComponent<GridLayoutGroup>();
        rg.cellSize = new Vector2(rarityCellW, rarityCellH);
        rg.spacing = new Vector2(gap, gap);
        rg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        rg.constraintCount = rarityColumns;
        int rarityRows = Mathf.CeilToInt(rarities.Length / (float)rarityColumns);
        LayoutElement rle = rarityGrid.AddComponent<LayoutElement>();
        rle.preferredWidth = gridWidth;
        rle.preferredHeight = rarityRows * rarityCellH + (rarityRows - 1) * gap;

        rarityChips.Clear();
        foreach (FishRarity r in rarities)
        {
            FishRarity rr = r;
            Button b = NewButton(rarityGrid.transform, $"Rarity{rr}", rr.ToString(), out TMP_Text label);
            label.fontSize = 24f;
            b.onClick.AddListener(() => ToggleRarity(rr));
            rarityChips.Add((rr, b.image, label));
        }

        // แถวล่าง: ล้าง / เสร็จ
        GameObject actions = NewUI("Actions", panel.transform);
        HorizontalLayoutGroup ah = actions.AddComponent<HorizontalLayoutGroup>();
        ah.spacing = gap;
        ah.childControlWidth = true;
        ah.childControlHeight = true;
        ah.childForceExpandWidth = true;
        actions.AddComponent<LayoutElement>().preferredHeight = 56f;

        NewButton(actions.transform, "Clear", "Clear filters", out TMP_Text clearLabel).onClick.AddListener(ClearLayers);
        clearLabel.fontSize = 22f;
        Button done = NewButton(actions.transform, "Done", "Done", out TMP_Text doneLabel);
        done.image.color = chipOnColor;
        doneLabel.color = Color.white;
        doneLabel.fontSize = 22f;
        done.onClick.AddListener(ClosePopup);

        popupRoot.SetActive(false);
    }

    private void TogglePopup()
    {
        if (popupRoot.activeSelf) ClosePopup();
        else OpenPopup();
    }

    private void OpenPopup()
    {
        popupRoot.SetActive(true);
        popupRoot.transform.SetAsLastSibling();

        // วาดทับรายการปลา (Canvas ซ้อน + รับการแตะได้)
        Canvas c = popupRoot.GetComponent<Canvas>();
        if (c == null)
        {
            c = popupRoot.AddComponent<Canvas>();
            popupRoot.AddComponent<GraphicRaycaster>();
        }
        c.overrideSorting = true;
        c.sortingOrder = 100;

        // วางมุมขวาบนของ popup ไว้ใต้ปุ่ม Layer
        Canvas.ForceUpdateCanvases();
        Vector3[] corners = new Vector3[4];
        layerButtonRect.GetWorldCorners(corners);   // 0=BL 1=TL 2=TR 3=BR
        Vector3 local = popupPanel.parent.InverseTransformPoint(corners[3]);
        popupPanel.localPosition = local + new Vector3(0f, -8f, 0f);

        RefreshFilterUI();
    }

    private void ClosePopup()
    {
        if (popupRoot != null) popupRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- tiny UI helpers

    private GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    private TMP_Text NewLabel(Transform parent, string text, float size)
    {
        GameObject go = NewUI("Label", parent);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = labelColor;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    private Button NewButton(Transform parent, string name, string text, out TMP_Text label, Color? fill = null)
    {
        GameObject go = NewUI(name, parent);
        Image img = go.AddComponent<Image>();
        StyleButtonBackground(img, fill ?? buttonOffColor);
        Button b = go.AddComponent<Button>();
        b.targetGraphic = img;
        AddHalftone(go.transform);

        label = NewLabel(go.transform, text, toolbarHeight * 0.53f);
        Stretch((RectTransform)label.transform);
        return b;
    }

    // ---------------------------------------------------------------- ปุ่ม Gradient + Stroke + Halftone

    /// พื้นปุ่ม: ไล่สีบน→ล่าง + ขอบ (Stroke) เข้มกว่า — สไปรต์เป็นโทนเทา คูณสีด้วย Image.color
    private static void StyleButtonBackground(Image img, Color color)
    {
        img.sprite = ButtonSprite();
        img.type = Image.Type.Sliced;
        img.color = color;
    }

    /// ลายจุด Halftone จางๆ ครึ่งล่างของปุ่ม (ไม่รับการแตะ)
    private static void AddHalftone(Transform button)
    {
        GameObject go = new GameObject("Halftone", typeof(RectTransform));
        go.layer = button.gameObject.layer;
        go.transform.SetParent(button, false);
        Image dots = go.AddComponent<Image>();
        dots.sprite = HalftoneSprite();
        dots.type = Image.Type.Tiled;
        dots.color = new Color(0f, 0f, 0f, 0.13f);
        dots.raycastTarget = false;
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(1f, 0.52f);
        rt.offsetMin = new Vector2(14f, 9f);
        rt.offsetMax = new Vector2(-14f, 0f);
    }

    private static Sprite buttonSprite;
    private static Sprite halftoneSprite;

    private static Sprite ButtonSprite()
    {
        if (buttonSprite != null) return buttonSprite;

        const int S = 96;
        const float radius = 34f, stroke = 6f;
        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[S * S];
        float half = S * 0.5f;
        for (int y = 0; y < S; y++)
        {
            float t = (y + 0.5f) / S;   // 0 = ล่าง, 1 = บน
            for (int x = 0; x < S; x++)
            {
                // ระยะถึงขอบสี่เหลี่ยมมน (ติดลบ = อยู่ข้างใน)
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                          + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - d);

                float grey = Mathf.Lerp(0.72f, 0.94f, t);                      // Gradient
                float band = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.62f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.86f, 0.92f, t)));
                float inner = Mathf.Clamp01(-(d + stroke + 3f));                // เว้นห่างขอบ
                grey = Mathf.Lerp(grey, 1f, band * inner * 0.7f);               // ประกายด้านบน
                grey = Mathf.Lerp(grey, 0.5f, Mathf.Clamp01(d + stroke + 0.5f)); // Stroke

                byte g = (byte)(Mathf.Clamp01(grey) * 255f);
                px[y * S + x] = new Color32(g, g, g, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        buttonSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(38f, 38f, 38f, 38f));
        return buttonSprite;
    }

    private static Sprite HalftoneSprite()
    {
        if (halftoneSprite != null) return halftoneSprite;

        const int S = 16;
        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                // จุดวางสลับแนวทแยง (2 จุดต่อ tile)
                float a = 0f;
                a = Mathf.Max(a, DotAlpha(x + 0.5f, y + 0.5f, 4f, 4f));
                a = Mathf.Max(a, DotAlpha(x + 0.5f, y + 0.5f, 12f, 12f));
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        halftoneSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return halftoneSprite;
    }

    private static float DotAlpha(float x, float y, float cx, float cy)
    {
        float d = new Vector2(x - cx, y - cy).magnitude;
        return Mathf.Clamp01(2.6f - d + 0.5f);
    }

    /// ใช้สไปรต์พื้นหลังเดียวกับปุ่มเดิมในฉาก ให้หน้าตาเข้าชุดกัน
    private void StyleBackground(Image img, Color color)
    {
        if (img == null) return;
        if (tabSprite != null)
        {
            img.sprite = tabSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return;
        }
        Image reference = toggleButton != null ? toggleButton.image : null;
        if (reference != null && reference.sprite != null)
        {
            img.sprite = reference.sprite;
            img.type = reference.type;
            img.pixelsPerUnitMultiplier = reference.pixelsPerUnitMultiplier;
        }
        img.color = color;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Sprite triangle;

    private static Sprite TriangleSprite()
    {
        if (triangle != null) return triangle;

        const int w = 32, h = 20;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            // จุดยอดชี้ลง: แถวบนกว้างสุด
            float half = (w * 0.5f) * (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - w * 0.5f);
                float a = Mathf.Clamp01(half - dx + 0.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        triangle = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return triangle;
    }
}
