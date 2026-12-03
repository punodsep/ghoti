using System;
using UnityEngine;

/// ค่าที่ปรับจากหน้า Remote Config ได้ (ไม่ต้อง build ใหม่)
/// ค่าตั้งต้นด้านล่าง = ค่าที่ใช้ตอนออฟไลน์/ยังโหลดไม่เสร็จ
/// RemoteConfigLoader จะเรียก Apply... เมื่อดึงค่าจากคลาวด์สำเร็จ
public static class GameConfig
{
    public const int DefaultAdRewardCoins = 50;
    public const int DefaultPullCost = 100;
    public const int DefaultFreeAdPullsPerDay = 3;
    public const int DefaultPityLimit = 30;

    public static int AdRewardCoins { get; private set; } = DefaultAdRewardCoins;
    public static int PullCost { get; private set; } = DefaultPullCost;
    public static int FreeAdPullsPerDay { get; private set; } = DefaultFreeAdPullsPerDay;
    public static int PityLimit { get; private set; } = DefaultPityLimit;
    public static string EventBanner { get; private set; } = "";
    public static bool ChristmasHats { get; private set; }   // กิจกรรมคริสต์มาส: ปลาใส่หมวกซานต้า (ภาพเท่านั้น)

    /// ยิงเมื่อค่าเปลี่ยน — UI ที่โชว์ตัวเลขควร Refresh ใหม่
    public static event Action Changed;

    // ปิด Domain Reload → ล้างค่าที่ค้างจากรอบ Play ก่อนหน้า
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AdRewardCoins = DefaultAdRewardCoins;
        PullCost = DefaultPullCost;
        FreeAdPullsPerDay = DefaultFreeAdPullsPerDay;
        PityLimit = DefaultPityLimit;
        EventBanner = "";
        ChristmasHats = false;
        Changed = null;
    }

    public static void Apply(int adRewardCoins, int pullCost, int freeAdPullsPerDay, int pityLimit, string eventBanner, bool christmasHats)
    {
        ChristmasHats = christmasHats;
        AdRewardCoins = Mathf.Max(0, adRewardCoins);
        PullCost = Mathf.Max(1, pullCost);
        FreeAdPullsPerDay = Mathf.Max(0, freeAdPullsPerDay);
        PityLimit = Mathf.Max(1, pityLimit);
        EventBanner = eventBanner ?? "";
        Changed?.Invoke();
    }
}
