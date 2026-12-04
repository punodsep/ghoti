using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// หน้า Shop: รับเหรียญฟรีจากโฆษณา (วันละ 1 ครั้ง) + ซื้อเหรียญผ่าน IAP
public class ShopUI : MonoBehaviour
{
    [Serializable]
    public class CoinPack
    {
        public string productId;
        public int coins;
        public Button buyButton;
    }

    public static int AdRewardCoins => GameConfig.AdRewardCoins;   // ปรับผ่าน Remote Config ได้

    [Header("โฆษณารายวัน")]
    [SerializeField] private Button adButton;
    [SerializeField] private TMP_Text adButtonLabel;
    [SerializeField] private TMP_Text adDescription;

    [Header("แพ็กเหรียญ")]
    [SerializeField] private CoinPack[] packs;

    [Header("Remove Ads (สร้างแถวอัตโนมัติจากแถวแพ็กสุดท้าย)")]
    [SerializeField] private string removeAdsTitle = "Remove Ads";
    [SerializeField] private string removeAdsDescription = "No more banner ads";

    [SerializeField] private TMP_Text statusText;

    private Button removeAdsButton;
    private TMP_Text removeAdsPriceLabel;

    private void Awake()
    {
        if (adButton != null) adButton.onClick.AddListener(OnAdPressed);

        if (packs == null) return;
        foreach (CoinPack pack in packs)
        {
            CoinPack p = pack;
            if (p.buyButton != null) p.buyButton.onClick.AddListener(() => OnBuyPressed(p));
        }

        BuildRemoveAdsRow();
    }

    /// คัดลอกแถวแพ็กเหรียญสุดท้ายมาเป็นแถว "Remove Ads" (หน้าตาเหมือนแถวอื่น)
    private void BuildRemoveAdsRow()
    {
        Button last = packs.Length > 0 ? packs[packs.Length - 1].buyButton : null;
        if (last == null || last.transform.parent == null) return;

        Transform row = last.transform.parent;
        GameObject clone = Instantiate(row.gameObject, row.parent);
        clone.name = "RemoveAdsRow";
        clone.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);

        removeAdsButton = clone.GetComponentInChildren<Button>(true);
        removeAdsButton.onClick.RemoveAllListeners();
        removeAdsButton.onClick.AddListener(OnRemoveAdsPressed);

        TMP_Text[] texts = clone.GetComponentsInChildren<TMP_Text>(true);   // ลำดับ: ชื่อ, คำอธิบาย, ราคา
        if (texts.Length >= 3)
        {
            texts[0].text = removeAdsTitle;
            texts[1].text = removeAdsDescription;
            removeAdsPriceLabel = texts[2];
        }

        // ไอคอนเหรียญ → ป้าย AD ขีดฆ่า
        Transform coin = clone.transform.Find("Icon/Coin");
        if (coin != null && texts.Length >= 1)
        {
            coin.gameObject.SetActive(false);
            TMP_Text mark = Instantiate(texts[0], coin.parent);
            mark.name = "NoAdsMark";
            mark.text = "<s>AD</s>";
            mark.alignment = TextAlignmentOptions.Center;
            mark.enableAutoSizing = true;
            mark.fontSizeMin = 14f;
            mark.fontSizeMax = 40f;
            mark.raycastTarget = false;
            RectTransform mrt = (RectTransform)mark.transform;
            mrt.anchorMin = Vector2.zero;
            mrt.anchorMax = Vector2.one;
            mrt.offsetMin = mrt.offsetMax = Vector2.zero;
        }
    }

    private void RefreshRemoveAds()
    {
        if (removeAdsButton == null) return;
        bool owned = IAPService.AdsRemoved;
        removeAdsButton.interactable = !owned;
        if (removeAdsPriceLabel != null)
            removeAdsPriceLabel.text = owned ? "Owned" : (IAPService.RemoveAdsPrice ?? "Buy");
    }

    private void OnRemoveAdsPressed()
    {
        IAPService.BuyRemoveAds((ok, message) =>
        {
            SetStatus(message);
            RefreshRemoveAds();
        });
    }

    private void OnEnable()
    {
        SetStatus("");
        RefreshAd();
        RefreshRemoveAds();
        GameConfig.Changed += RefreshAd;
        IAPService.AdsRemovedChanged += RefreshRemoveAds;
    }

    private void OnDisable()
    {
        GameConfig.Changed -= RefreshAd;
        IAPService.AdsRemovedChanged -= RefreshRemoveAds;
    }

    private void RefreshAd()
    {
        bool can = SaveSystem.Profile.CanClaimDailyAd;
        if (adButton != null) adButton.interactable = can;
        if (adButtonLabel != null) adButtonLabel.text = can ? "Free" : "Claimed";
        if (adDescription != null)
        {
            adDescription.text = can
                ? $"Watch an ad for {AdRewardCoins} Coins (once a day)"
                : "Claimed today, come back tomorrow";
        }
    }

    private void OnAdPressed()
    {
        PlayerProfile profile = SaveSystem.Profile;
        if (!profile.CanClaimDailyAd) return;

        adButton.interactable = false;
        AdService.ShowRewarded(finished =>
        {
            if (finished)
            {
                profile.MarkDailyAdClaimed();
                IAPService.GrantCoins(AdRewardCoins);
                SetStatus($"Received {AdRewardCoins} Coins");
            }
            else
            {
                SetStatus("Ad not ready, try again later");
            }
            RefreshAd();
        });
    }

    private void OnBuyPressed(CoinPack pack)
    {
        IAPService.Buy(pack.productId, pack.coins, (ok, message) => SetStatus(message));
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
