using System;
using UnityEngine;

/// ตัวกลางเรียกโฆษณา (Rewarded) — ตอนนี้เป็นของจำลอง
/// เมื่อต่อ Unity LevelPlay / Unity Ads แล้ว ให้แทนที่ในฟังก์ชัน ShowRewarded โดย callback(true) = ดูจบได้รางวัล
public static class AdService
{
    public static void ShowRewarded(Action<bool> onFinished)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[AdService] (จำลอง) ดูโฆษณาจบแล้ว");
        onFinished?.Invoke(true);
#else
        Debug.LogWarning("[AdService] ยังไม่ได้ต่อโฆษณาจริง");
        onFinished?.Invoke(false);
#endif
    }
}
