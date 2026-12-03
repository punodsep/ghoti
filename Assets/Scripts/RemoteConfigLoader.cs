using System;
using System.Threading.Tasks;
using Unity.Services.RemoteConfig;
using UnityEngine;

/// ดึงค่าจาก Unity Remote Config (Dashboard) มาใส่ GameConfig
/// - ดึงตอนเปิดเกม และดึงใหม่ทุกครั้งที่กลับเข้าแอป (สลับแอปไปมา) เพื่อให้เห็นค่าเปลี่ยนโดยไม่ต้อง build ใหม่
/// - ออฟไลน์/ดึงไม่สำเร็จ → ใช้ค่าตั้งต้นใน GameConfig ต่อไป เกมเล่นได้ปกติ
/// - Game Overrides (กฎ/ช่วงวันเวลา) ทำงานบนเซิร์ฟเวอร์ — ที่เกมแค่ดึงค่าตามปกติ ค่าที่ได้จะเปลี่ยนเองตามกฎ
public class RemoteConfigLoader : MonoBehaviour
{
    // ชื่อ key ต้องตรงกับที่ตั้งใน Dashboard
    private const string KeyAdReward = "ad_reward_coins";
    private const string KeyPullCost = "pull_cost";
    private const string KeyFreePulls = "free_ad_pulls_per_day";
    private const string KeyPity = "pity_limit";
    private const string KeyBanner = "event_banner";
    private const string KeyHats = "christmas_hats";

    private struct UserAttributes { }
    private struct AppAttributes { }

    private static RemoteConfigLoader instance;
    private bool fetching;
    private float lastFetch = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("RemoteConfigLoader");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RemoteConfigLoader>();
    }

    private void Start()
    {
        _ = Fetch();
    }

    private void OnApplicationFocus(bool focus)
    {
        // กลับเข้าแอป: ดึงใหม่ (เว้นอย่างน้อย 5 วินาทีกันยิงถี่)
        if (focus && Time.unscaledTime - lastFetch > 5f) _ = Fetch();
    }

    private async Task Fetch()
    {
        if (fetching) return;
        fetching = true;
        lastFetch = Time.unscaledTime;
        try
        {
            await UgsLeaderboard.EnsureSignedIn();   // เริ่ม UGS + ล็อกอินแบบ anonymous (ใช้ตัวเดียวกับ Leaderboard)

            await RemoteConfigService.Instance.FetchConfigsAsync(new UserAttributes(), new AppAttributes());

            RuntimeConfig cfg = RemoteConfigService.Instance.appConfig;
            int ad = cfg.GetInt(KeyAdReward, GameConfig.DefaultAdRewardCoins);
            int cost = cfg.GetInt(KeyPullCost, GameConfig.DefaultPullCost);
            int free = cfg.GetInt(KeyFreePulls, GameConfig.DefaultFreeAdPullsPerDay);
            int pity = cfg.GetInt(KeyPity, GameConfig.DefaultPityLimit);
            string banner = cfg.GetString(KeyBanner, "");

            bool hats = cfg.GetBool(KeyHats, false);

            GameConfig.Apply(ad, cost, free, pity, banner, hats);
            Debug.Log($"[RemoteConfig] ad_reward={ad}, pull_cost={cost}, free_pulls={free}, pity={pity}, banner='{banner}', christmas_hats={hats}");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RemoteConfig] ดึงค่าไม่สำเร็จ ใช้ค่าตั้งต้นต่อ: " + e.Message);
        }
        finally
        {
            fetching = false;
        }
    }
}
