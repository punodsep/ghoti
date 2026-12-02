using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// เมนูหลัก: หน้าแรก (START) → หน้าใน (Deck / Gacha / Leaderboard / Shop) + แถบล่างพร้อมปุ่ม GO
/// UI สร้างจาก Tools/Ghoti/Build Menu UI
/// ปุ่ม Back (Escape / ปุ่ม Back ของ Android / Gamepad B) ใช้ New Input System ผ่าน InputAction
public class MenuController : MonoBehaviour
{
    [Header("Screens")]
    [SerializeField] private GameObject titleScreen;
    [SerializeField] private GameObject deckScreen;
    [SerializeField] private GameObject gachaScreen;
    [SerializeField] private GameObject leaderboardScreen;
    [SerializeField] private GameObject shopScreen;

    [Header("Title")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button howToPlayButton;

    [Header("Bottom nav")]
    [SerializeField] private GameObject bottomNav;
    [SerializeField] private Button navGacha;
    [SerializeField] private Button navDeck;
    [SerializeField] private Button navGo;
    [SerializeField] private Button navLeaderboard;
    [SerializeField] private Button navShop;
    [Tooltip("ใช้เมื่อปุ่ม nav ไม่มี NavButtonView (สลับรูป) — ย้อมสีแทน")]
    [SerializeField] private Color navNormalColor = new Color32(0xD6, 0xD6, 0xD6, 0xFF);
    [SerializeField] private Color navActiveColor = new Color32(0xFF, 0x9A, 0x9A, 0xFF);

    [Header("Popups")]
    [SerializeField] private GameObject howToPlayPopup;
    [SerializeField] private GameObject settingsPopup;
    [SerializeField] private Button[] settingsButtons;
    [SerializeField] private Button[] popupCloseButtons;

    [Header("Header (แต่ละหน้ามีแถบเหรียญของตัวเอง)")]
    [SerializeField] private TMP_Text[] coinsTexts;
    [Tooltip("ปุ่ม + ข้างแถบเหรียญ → ไปหน้า Shop")]
    [SerializeField] private Button[] coinPlusButtons;
    [SerializeField] private TMP_Text bestScoreText;

    /// กลับจากเกมแล้วข้ามหน้าแรก ไปหน้า Deck เลย
    private static bool returningFromGame;

    private GameObject currentScreen;
    private InputAction backAction;

    private void Start()
    {
        Hook(startButton, () => Show(deckScreen));
        Hook(howToPlayButton, () => SetPopup(howToPlayPopup, true));

        Hook(navGacha, () => Show(gachaScreen));
        Hook(navDeck, () => Show(deckScreen));
        Hook(navGo, Play);
        Hook(navLeaderboard, () => Show(leaderboardScreen));
        Hook(navShop, () => Show(shopScreen));

        if (settingsButtons != null)
        {
            foreach (Button b in settingsButtons) Hook(b, () => SetPopup(settingsPopup, true));
        }
        if (popupCloseButtons != null)
        {
            foreach (Button b in popupCloseButtons) Hook(b, CloseAllPopups);
        }
        if (coinPlusButtons != null)
        {
            foreach (Button b in coinPlusButtons) Hook(b, () => Show(shopScreen));
        }

        SaveSystem.Changed += RefreshHeader;
        RefreshHeader();
        CloseAllPopups();
        Show(returningFromGame ? deckScreen : titleScreen);
    }

    private void OnEnable()
    {
        backAction = new InputAction("Back", InputActionType.Button);
        backAction.AddBinding("<Keyboard>/escape");
        backAction.AddBinding("<Gamepad>/buttonEast");
        backAction.performed += OnBack;
        backAction.Enable();
    }

    private void OnDisable()
    {
        if (backAction == null) return;
        backAction.performed -= OnBack;
        backAction.Disable();
        backAction.Dispose();
        backAction = null;
    }

    private void OnDestroy()
    {
        SaveSystem.Changed -= RefreshHeader;
    }

    /// Back: ปิดป๊อปอัปก่อน → ถ้าไม่มีป๊อปอัปและไม่ได้อยู่หน้าแรก กลับไปหน้าแรก
    private void OnBack(InputAction.CallbackContext ctx)
    {
        if (IsOpen(howToPlayPopup) || IsOpen(settingsPopup))
        {
            CloseAllPopups();
            return;
        }
        if (currentScreen != null && currentScreen != titleScreen) Show(titleScreen);
    }

    private static bool IsOpen(GameObject go) => go != null && go.activeSelf;

    private static void Hook(Button b, UnityEngine.Events.UnityAction action)
    {
        if (b != null) b.onClick.AddListener(action);
    }

    private void Show(GameObject screen)
    {
        currentScreen = screen;

        Set(titleScreen, screen);
        Set(deckScreen, screen);
        Set(gachaScreen, screen);
        Set(leaderboardScreen, screen);
        Set(shopScreen, screen);

        if (bottomNav != null) bottomNav.SetActive(screen != titleScreen);

        Highlight(navGacha, screen == gachaScreen);
        Highlight(navDeck, screen == deckScreen);
        Highlight(navLeaderboard, screen == leaderboardScreen);
        Highlight(navShop, screen == shopScreen);
    }

    private static void Set(GameObject go, GameObject active)
    {
        if (go != null) go.SetActive(go == active);
    }

    private void Highlight(Button b, bool active)
    {
        if (b == null) return;

        NavButtonView view = b.GetComponent<NavButtonView>();
        if (view != null)
        {
            view.SetActive(active);
        }
        else if (b.image != null)
        {
            b.image.color = active ? navActiveColor : navNormalColor;
        }
    }

    private static void SetPopup(GameObject popup, bool open)
    {
        if (popup != null) popup.SetActive(open);
    }

    private void CloseAllPopups()
    {
        SetPopup(howToPlayPopup, false);
        SetPopup(settingsPopup, false);
    }

    private void RefreshHeader()
    {
        PlayerProfile p = SaveSystem.Profile;
        if (coinsTexts != null)
        {
            foreach (TMP_Text t in coinsTexts)
            {
                if (t != null) t.text = p.coins.ToString("N0");
            }
        }
        if (bestScoreText != null) bestScoreText.text = $"Best: {p.bestScore:N0}";
    }

    private void Play()
    {
        var deck = SaveSystem.Profile.GetDeck();
        if (deck.Count < GameSession.MinDeck || deck.Count > GameSession.MaxDeck)
        {
            // Deck ยังมีช่องว่าง → พาไปหน้า Deck แล้วบอก
            Show(deckScreen);
            DeckBuilderUI ui = deckScreen != null ? deckScreen.GetComponent<DeckBuilderUI>() : null;
            if (ui != null) ui.ShowToast($"Fill all {GameSession.MaxDeck} layers before playing ({deck.Count}/{GameSession.MaxDeck})");
            return;
        }

        GameSession.SelectedDeck = deck;
        returningFromGame = true;
        SceneManager.LoadScene("Game");
    }

    [ContextMenu("DEBUG: เพิ่ม 1000 เหรียญ")]
    private void DebugAddCoins()
    {
        SaveSystem.Profile.coins += 1000;
        SaveSystem.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        returningFromGame = false;
    }
}
