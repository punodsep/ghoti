using UnityEngine;

/// วางไว้ที่ช่อง AdBar (สี่เหลี่ยมสีขาวด้านล่างหน้าเกม): ขึ้นแบนเนอร์โฆษณาตอนเปิดหน้านี้
/// ถ้าผู้เล่นซื้อ Remove Ads แล้ว จะซ่อนทั้งช่องและไม่ขึ้นโฆษณา
public class BannerAdSlot : MonoBehaviour
{
    private void OnEnable()
    {
        IAPService.AdsRemovedChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        IAPService.AdsRemovedChanged -= Apply;
        AdService.HideBanner();
    }

    private void Apply()
    {
        if (SaveSystem.Profile.adsRemoved)
        {
            AdService.HideBanner();
            gameObject.SetActive(false);
            return;
        }
        AdService.ShowBanner();
    }
}
