using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GachaUI : MonoBehaviour
{
    public const int MultiPullCount = 10;

    [SerializeField] private Button pullButton;
    [SerializeField] private TMP_Text pullButtonLabel;
    [SerializeField] private TMP_Text pityText;
    [SerializeField] private Image resultImage;
    [SerializeField] private TMP_Text resultText;

    [Header("สุ่ม 10 ครั้ง (ว่างได้)")]
    [SerializeField] private Button pullTenButton;
    [SerializeField] private TMP_Text pullTenButtonLabel;
    [Tooltip("ที่แสดงผล 10 ตัว (ควรมี GridLayoutGroup)")]
    [SerializeField] private Transform multiResultGrid;

    [Header("สุ่มฟรีด้วยการดูโฆษณา (ว่างได้)")]
    [SerializeField] private Button adPullButton;
    [SerializeField] private TMP_Text adPullLabel;

    [Header("ป๊อปอัปผลสุ่ม (ว่างได้ = แสดงผลในหน้าเลย)")]
    [SerializeField] private GameObject resultPopup;
    [SerializeField] private Button resultCloseButton;

    [Header("ฉากเปิดแคปซูล")]
    [SerializeField] private TMP_FontAsset revealFont;
    [SerializeField] private Sprite revealButtonSprite;

    private GachaRevealFX reveal;

    private GachaRevealFX Reveal()
    {
        if (reveal != null) return reveal;
        Canvas c = GetComponentInParent<Canvas>();
        if (c == null) return null;
        reveal = GachaRevealFX.Create(c.rootCanvas, revealFont != null ? revealFont : (resultText != null ? resultText.font : null), revealButtonSprite);
        return reveal;
    }

    private void Awake()
    {
        pullButton.onClick.AddListener(PullOne);
        if (pullTenButton != null) pullTenButton.onClick.AddListener(PullTen);
        if (adPullButton != null) adPullButton.onClick.AddListener(PullFree);
        if (resultCloseButton != null) resultCloseButton.onClick.AddListener(CloseResult);
    }

    private void OnEnable()
    {
        ShowSingle(null);
        ClearGrid();
        resultText.text = "";
        CloseResult();
        Refresh();
        GameConfig.Changed += Refresh;
    }

    private void OnDisable()
    {
        GameConfig.Changed -= Refresh;
    }

    private void OpenResult()
    {
        if (resultPopup != null) resultPopup.SetActive(true);
    }

    private void CloseResult()
    {
        if (resultPopup != null) resultPopup.SetActive(false);
    }

    private void Refresh()
    {
        int coins = SaveSystem.Profile.coins;
        bool hasPool = GachaSystem.GetPool().Count > 0;

        // ข้อความ "1 PULL" อยู่ในรูปปุ่มแล้ว → label ใต้ปุ่มแสดงเฉพาะราคา
        if (pullButtonLabel != null) pullButtonLabel.text = $"{GachaSystem.PullCost:N0} COINS";
        pullButton.interactable = GachaSystem.CanPull;

        if (pullTenButton != null)
        {
            int cost = GachaSystem.PullCost * MultiPullCount;
            if (pullTenButtonLabel != null) pullTenButtonLabel.text = $"{cost:N0} COINS";
            pullTenButton.interactable = hasPool && coins >= cost;
        }

        if (adPullButton != null)
        {
            int left = SaveSystem.Profile.AdPullsLeft(GachaSystem.FreeAdPullsPerDay);
            adPullButton.interactable = hasPool && left > 0;
            if (adPullLabel != null)
                adPullLabel.text = left > 0
                    ? $"Watch Ad: Free Pull ({left}/{GachaSystem.FreeAdPullsPerDay})"
                    : "Free pulls used today";
        }

        if (pityText != null) pityText.text = $"{GachaSystem.PullsUntilPity} more pulls to a guaranteed Epic+";
    }

    private void PullOne()
    {
        if (!GachaSystem.TryPull(out GachaResult r)) return;
        ShowPullResult(r);
    }

    /// สุ่มฟรี 1 ครั้งหลังดูโฆษณาจบ (ดูไม่จบ/ยังไม่พร้อม = ไม่ได้ ไม่ถูกนับโควตา)
    private void PullFree()
    {
        if (SaveSystem.Profile.AdPullsLeft(GachaSystem.FreeAdPullsPerDay) <= 0) return;
        if (adPullButton != null) adPullButton.interactable = false;

        AdService.ShowRewarded(finished =>
        {
            if (this == null) return;

            if (finished)
            {
                SaveSystem.Profile.UseAdPull();
                if (GachaSystem.TryPull(out GachaResult r, true))
                {
                    ShowPullResult(r);
                    return;
                }
            }

            Refresh();
            if (!finished && adPullLabel != null) adPullLabel.text = "Ad not ready, try again";
        });
    }

    private void ShowPullResult(GachaResult r)
    {
        ClearGrid();
        ShowSingle(r.fish);
        resultText.text = r.isNew
            ? $"New fish!\n{r.fish.displayName} [{r.fish.rarity}]"
            : $"{r.fish.displayName} [{r.fish.rarity}]\nDuplicate: +{r.refund} Coins";

        Refresh();

        GachaRevealFX fx = Reveal();
        if (fx != null)
        {
            string sub = r.isNew ? "[" + r.fish.rarity + "]" : "[" + r.fish.rarity + "]  Duplicate: +" + r.refund + " Coins";
            fx.Play(r.fish, "CONGRATULATIONS!", sub, r.isNew, null);
        }
        else OpenResult();
    }

    private void PullTen()
    {
        if (SaveSystem.Profile.coins < GachaSystem.PullCost * MultiPullCount) return;

        List<GachaResult> results = new List<GachaResult>();
        for (int i = 0; i < MultiPullCount; i++)
        {
            if (!GachaSystem.TryPull(out GachaResult r)) break;
            results.Add(r);
        }
        if (results.Count == 0) return;

        ShowSingle(null);
        ClearGrid();

        int newCount = 0, refund = 0;
        foreach (GachaResult r in results)
        {
            if (r.isNew) newCount++;
            refund += r.refund;
            AddGridIcon(r);
        }

        resultText.text = $"{newCount} new fish" + (refund > 0 ? $"  ·  Duplicates: +{refund} Coins" : "");
        Refresh();

        // เปิดแคปซูลของปลาที่แรร์ที่สุดก่อน แล้วค่อยโชว์ตารางผลทั้ง 10 ตัว
        GachaResult best = results[0];
        foreach (GachaResult r in results)
            if (r.fish.rarity > best.fish.rarity || (r.fish.rarity == best.fish.rarity && r.isNew && !best.isNew)) best = r;

        GachaRevealFX fx = Reveal();
        if (fx != null) fx.Play(best.fish, "", "BEST PULL  [" + best.fish.rarity + "]", best.isNew, OpenResult);
        else OpenResult();
    }

    private void ShowSingle(FishData fish)
    {
        resultImage.gameObject.SetActive(fish != null);
        if (fish == null) return;
        resultImage.sprite = fish.sprite;
        resultImage.preserveAspect = true;
    }

    private void ClearGrid()
    {
        if (multiResultGrid == null) return;
        foreach (Transform child in multiResultGrid)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    /// ไอคอนผลสุ่ม 1 ช่อง: กรอบสีตามความแรร์ + รูปปลา + ป้าย NEW
    private void AddGridIcon(GachaResult r)
    {
        if (multiResultGrid == null) return;

        GameObject cell = new GameObject(r.fish.displayName, typeof(RectTransform));
        cell.layer = multiResultGrid.gameObject.layer;
        cell.transform.SetParent(multiResultGrid, false);
        cell.AddComponent<Image>().color = FishCardUI.RarityColor(r.fish.rarity);

        GameObject pic = new GameObject("Icon", typeof(RectTransform));
        pic.layer = cell.layer;
        pic.transform.SetParent(cell.transform, false);
        Image img = pic.AddComponent<Image>();
        img.sprite = r.fish.sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        RectTransform rt = (RectTransform)pic.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(8f, 8f);
        rt.offsetMax = new Vector2(-8f, -8f);

        if (r.isNew)
        {
            GameObject tag = new GameObject("New", typeof(RectTransform));
            tag.layer = cell.layer;
            tag.transform.SetParent(cell.transform, false);
            TextMeshProUGUI t = tag.AddComponent<TextMeshProUGUI>();
            t.font = resultText.font;
            t.text = "NEW";
            t.fontSize = 26f;
            t.fontStyle = FontStyles.Bold;
            t.color = new Color(1f, 0.3f, 0.35f);
            t.alignment = TextAlignmentOptions.TopRight;
            t.raycastTarget = false;
            RectTransform trt = (RectTransform)tag.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(4f, 4f);
            trt.offsetMax = new Vector2(-6f, -2f);
        }
    }
}
