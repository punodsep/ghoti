using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-10)]
public class GameHUD : MonoBehaviour
{
    [SerializeField] private FishDropper dropper;

    [Header("Score / next fish")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private Image nextFishImage;

    [Header("Extra next-fish previews (Angelfish) - cloned from NextFishImage")]
    [SerializeField] private float extraPreviewScale = 0.65f;
    [SerializeField] private float extraPreviewSpacing = 6f;

    [Header("Temporary score multiplier (Betta) - optional")]
    [SerializeField] private TMP_Text multiplierText;

    [Header("Deck evolution chain")]
    [SerializeField] private Transform chainContainer;
    [SerializeField] private Image chainIconPrefab;
    [Tooltip("Ring behind each fish (slot_fish). Empty = no ring")]
    [SerializeField] private Sprite chainRingSprite;
    [SerializeField] private Vector2 chainSizeRange = new Vector2(72f, 130f);

    [Header("Highscore / Pause (optional)")]
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private Button pauseButton;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button pauseMenuButton;

    [Header("Game Over")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button menuButton;

    private void Start()
    {
        GameManager gm = GameManager.Instance;

        gm.ScoreChanged += OnScoreChanged;
        gm.GameEnded += OnGameEnded;
        gm.UpcomingChanged += RefreshUpcoming;

        restartButton.onClick.AddListener(gm.Restart);
        menuButton.onClick.AddListener(gm.GoToMenu);
        gameOverPanel.SetActive(false);

        if (pauseButton != null) pauseButton.onClick.AddListener(() => SetPaused(true));
        if (resumeButton != null) resumeButton.onClick.AddListener(() => SetPaused(false));
        if (pauseMenuButton != null)
        {
            pauseMenuButton.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                gm.GoToMenu();
            });
        }
        if (pausePanel != null) pausePanel.SetActive(false);

        // New Input System: Escape / ปุ่ม Back ของ Android = เปิด-ปิดหน้า Pause
        pauseAction = new InputAction("Pause", InputActionType.Button);
        pauseAction.AddBinding("<Keyboard>/escape");
        pauseAction.AddBinding("<Gamepad>/start");
        pauseAction.performed += OnPauseAction;
        pauseAction.Enable();

        BuildChain();
        OnScoreChanged(gm.Score);
        RefreshUpcoming();
    }

    private InputAction pauseAction;

    private void OnPauseAction(InputAction.CallbackContext ctx)
    {
        if (pausePanel == null || GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
        SetPaused(!pausePanel.activeSelf);
    }

    private void SetPaused(bool paused)
    {
        if (pausePanel == null) return;
        pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    private void OnDestroy()
    {
        if (pauseAction != null)
        {
            pauseAction.performed -= OnPauseAction;
            pauseAction.Disable();
            pauseAction.Dispose();
            pauseAction = null;
        }
        Time.timeScale = 1f;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ScoreChanged -= OnScoreChanged;
            GameManager.Instance.GameEnded -= OnGameEnded;
            GameManager.Instance.UpcomingChanged -= RefreshUpcoming;
        }
    }

    private void BuildChain()
    {
        int count = GameManager.Instance.Deck.Count;
        for (int i = 0; i < count; i++)
        {
            FishData data = GameManager.Instance.Deck[i];
            float t = count <= 1 ? 0f : i / (float)(count - 1);
            // geometric growth (each circle ~11% bigger than the previous one) like the Figma row
            float size = chainSizeRange.x * Mathf.Pow(chainSizeRange.y / chainSizeRange.x, t);

            Transform parent = chainContainer;
            if (chainRingSprite != null)
            {
                // วงกลมรอง + ปลาอยู่ข้างใน (ลูกวาดทับพ่อ จึงต้องห่อด้วยกล่องที่มีวงกลมเป็นรูปของตัวเอง)
                GameObject ring = new GameObject($"Chain{i + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                ring.layer = chainContainer.gameObject.layer;
                ring.transform.SetParent(chainContainer, false);
                Image ringImg = ring.GetComponent<Image>();
                ringImg.sprite = chainRingSprite;
                ringImg.preserveAspect = true;
                ringImg.raycastTarget = false;
                LayoutElement ringLe = ring.GetComponent<LayoutElement>();
                ringLe.preferredWidth = size;
                ringLe.preferredHeight = size;
                parent = ring.transform;
            }

            Image icon = Instantiate(chainIconPrefab, parent);
            icon.sprite = data.sprite;
            icon.preserveAspect = true;

            if (chainRingSprite != null)
            {
                RectTransform rt = icon.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(size * 0.16f, size * 0.16f);
                rt.offsetMax = new Vector2(-size * 0.16f, -size * 0.16f);
                LayoutElement le = icon.GetComponent<LayoutElement>();
                if (le != null) le.ignoreLayout = true;
            }
            else
            {
                LayoutElement le = icon.GetComponent<LayoutElement>();
                if (le == null) le = icon.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = size;
                le.preferredHeight = size;
            }
        }
    }

    private void OnScoreChanged(int score)
    {
        scoreText.text = score.ToString("N0");
        if (highScoreText != null) highScoreText.text = Mathf.Max(SaveSystem.Profile.bestScore, score).ToString("N0");
    }

    private readonly List<Image> extraPreviews = new List<Image>();
    private int shownPreviewCount = -1;

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (gm.UpcomingPreviewCount != shownPreviewCount)
        {
            RefreshUpcoming();
        }

        if (multiplierText != null)
        {
            float m = gm.ActiveTimedMultiplier();
            bool active = m > 1.001f && !gm.IsGameOver;
            multiplierText.gameObject.SetActive(active);
            if (active) multiplierText.text = $"x{m:0.##}";
        }
    }

    private void RefreshUpcoming()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || nextFishImage == null) return;

        nextFishImage.sprite = gm.Deck[gm.PeekUpcoming(0)].sprite;
        nextFishImage.preserveAspect = true;

        shownPreviewCount = gm.UpcomingPreviewCount;
        int extra = shownPreviewCount - 1;

        while (extraPreviews.Count < extra)
        {
            extraPreviews.Add(CreateExtraPreview(extraPreviews.Count));
        }

        for (int i = 0; i < extraPreviews.Count; i++)
        {
            bool show = i < extra;
            extraPreviews[i].gameObject.SetActive(show);
            if (show)
            {
                extraPreviews[i].sprite = gm.Deck[gm.PeekUpcoming(i + 1)].sprite;
            }
        }
    }

    /// สร้างรูปเล็กเรียงลงใต้ NextFishImage (ใช้ anchor/pivot เดียวกับต้นฉบับ)
    private Image CreateExtraPreview(int index)
    {
        RectTransform src = nextFishImage.rectTransform;
        Image img = Instantiate(nextFishImage, src.parent);
        img.name = $"NextFishImage_Extra{index + 1}";
        img.preserveAspect = true;
        img.raycastTarget = false;

        RectTransform rt = img.rectTransform;
        Vector2 pivot = src.pivot;
        Vector2 size = src.sizeDelta;
        Vector2 small = size * extraPreviewScale;
        rt.sizeDelta = small;

        // ต่อลงไปด้านล่างของรูปหลัก จัดกึ่งกลางแนวนอนให้ตรงกัน
        float srcBottom = src.anchoredPosition.y - size.y * pivot.y;
        float top = srcBottom - extraPreviewSpacing - index * (small.y + extraPreviewSpacing);
        float y = top - small.y * (1f - pivot.y);
        float centerX = src.anchoredPosition.x + size.x * (0.5f - pivot.x);
        float x = centerX - small.x * (0.5f - pivot.x);
        rt.anchoredPosition = new Vector2(x, y);
        return img;
    }

    private void OnGameEnded()
    {
        GameManager gm = GameManager.Instance;
        GameResult r = gm.Result;

        string text = $"Score: {gm.Score:N0}";
        if (r.newBest) text += "\nNew best!";
        text += $"\n+{r.coinsEarned} Coins";
        if (gm.BonusCoins > 0) text += $" (Golden Scales +{gm.BonusCoins})";
        foreach (FishData fish in r.newlyUnlocked)
        {
            text += $"\nUnlocked: {fish.displayName}";
        }

        finalScoreText.text = text;
        gameOverPanel.SetActive(true);
    }
}