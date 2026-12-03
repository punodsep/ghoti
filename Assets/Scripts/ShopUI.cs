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

    [SerializeField] private TMP_Text statusText;

    private void Awake()
    {
        if (adButton != null) adButton.onClick.AddListener(OnAdPressed);

        if (packs == null) return;
        foreach (CoinPack pack in packs)
        {
            CoinPack p = pack;
            if (p.buyButton != null) p.buyButton.onClick.AddListener(() => OnBuyPressed(p));
        }
    }

    private void OnEnable()
    {
        SetStatus("");
        RefreshAd();
        GameConfig.Changed += RefreshAd;
    }

    private void OnDisable()
    {
        GameConfig.Changed -= RefreshAd;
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
