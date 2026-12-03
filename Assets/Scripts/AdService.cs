using System;
using System.Collections.Concurrent;
using GoogleMobileAds.Api;
using UnityEngine;

/// ตัวกลางเรียกโฆษณา Rewarded — ใช้ Google Mobile Ads (AdMob) + "รหัสทดสอบสาธารณะของ Google"
/// จึงเป็นโฆษณาทดสอบ (ฟรี ไม่ต้องมีบัญชี ไม่มีรายได้จริง) ใน Editor จะขึ้นโฆษณาจำลองของปลั๊กอิน
///
/// ต้องการโฆษณาจริง: สมัคร AdMob → เปลี่ยน RewardedUnitId ด้านล่าง + App ID ใน
/// Assets > Google Mobile Ads > Settings (ห้ามกดโฆษณาจริงของตัวเองตอนทดสอบ)
///
/// ShopUI เรียกแค่ ShowRewarded(callback): callback(true) = ดูจบได้รางวัล, false = ยังไม่พร้อม/ปิดก่อนจบ
public static class AdService
{
    // รหัสทดสอบที่ Google เผยแพร่ให้ทุกคนใช้ได้ (Android Rewarded)
    private const string RewardedUnitId = "ca-app-pub-3940256099942544/5224354917";

    private static RewardedAd rewarded;
    private static bool initialized;
    private static bool loading;
    private static bool earned;
    private static Action<bool> pending;

    // ปิด Domain Reload ตอนกด Play → ล้าง static ที่ค้างจากรอบก่อน
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        rewarded = null;
        initialized = false;
        loading = false;
        earned = false;
        pending = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        MainThread.Ensure();
        try
        {
            MobileAds.Initialize(_ =>
            {
                MainThread.Post(() =>
                {
                    initialized = true;
                    Load();
                });
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning("[AdService] เริ่ม Google Mobile Ads ไม่สำเร็จ: " + e.Message);
        }
    }

    private static void Load()
    {
        if (!initialized || loading || rewarded != null) return;
        loading = true;

        RewardedAd.Load(RewardedUnitId, new AdRequest(), (ad, error) =>
        {
            MainThread.Post(() =>
            {
                loading = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[AdService] โหลดโฆษณาไม่สำเร็จ: " + error);
                    return;
                }
                rewarded = ad;
            });
        });
    }

    public static void ShowRewarded(Action<bool> onFinished)
    {
        if (pending != null) { onFinished?.Invoke(false); return; }   // กำลังโชว์อยู่

        if (rewarded == null || !rewarded.CanShowAd())
        {
            Load();                       // ยังไม่พร้อม: เริ่มโหลดไว้ให้ครั้งหน้า
            onFinished?.Invoke(false);
            return;
        }

        RewardedAd ad = rewarded;
        pending = onFinished;
        earned = false;

        ad.OnAdFullScreenContentClosed += () => MainThread.Post(() => Finish(ad));
        ad.OnAdFullScreenContentFailed += error =>
        {
            Debug.LogWarning("[AdService] แสดงโฆษณาไม่สำเร็จ: " + error);
            MainThread.Post(() => { earned = false; Finish(ad); });
        };

        ad.Show(_ => earned = true);
    }

    private static void Finish(RewardedAd ad)
    {
        Action<bool> cb = pending;
        pending = null;
        bool ok = earned;
        earned = false;

        ad.Destroy();
        if (rewarded == ad) rewarded = null;
        Load();                           // เตรียมโฆษณาถัดไป

        cb?.Invoke(ok);
    }

    /// callback ของปลั๊กอินอาจมาจากเธรดอื่น — ส่งกลับมารันบนเธรดหลักของ Unity เสมอ
    private class MainThread : MonoBehaviour
    {
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();
        private static MainThread instance;

        public static void Ensure()
        {
            if (instance != null) return;
            GameObject go = new GameObject("AdServiceMainThread") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MainThread>();
        }

        public static void Post(Action a)
        {
            Queue.Enqueue(a);
        }

        private void Update()
        {
            while (Queue.TryDequeue(out Action a)) a();
        }
    }
}
