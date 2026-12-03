using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using UnityEngine;

/// Leaderboard ออนไลน์ (Unity Gaming Services) — Anonymous sign-in + Leaderboard "ghoti_best_score"
/// (Sort Descending, Update type = Keep best score, ไม่รีเซ็ต = All-time)
public class UgsLeaderboard : ILeaderboardSource
{
    public const string LeaderboardId = "ghoti_best_score";

    private static Task signInTask;

    /// โปรเจกต์ปิด Domain Reload ตอนกด Play → static ค้างข้ามรอบ แต่ Unity Services ถูกรีเซ็ต ต้องล้างสถานะ sign-in ทุกครั้ง
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        signInTask = null;
    }

    /// เริ่ม Unity Services + ล็อกอินแบบไม่ระบุตัวตน (ทำครั้งเดียว ถ้าพังจะลองใหม่ครั้งหน้า)
    private static Task EnsureSignedIn()
    {
        if (signInTask == null || signInTask.IsFaulted || signInTask.IsCanceled)
            signInTask = SignIn();
        return signInTask;
    }

    private static async Task SignIn()
    {
        // แพ็กเกจอื่น (เช่น IAP) อาจเริ่ม Unity Services ไปก่อนแล้ว — ถ้ากำลังเริ่มอยู่ให้รอ อย่าข้าม
        if (UnityServices.State == ServicesInitializationState.Uninitialized)
            await UnityServices.InitializeAsync();

        float waited = 0f;
        while (UnityServices.State == ServicesInitializationState.Initializing && waited < 20f)
        {
            await Task.Yield();
            waited += Time.unscaledDeltaTime;
        }

        if (UnityServices.State != ServicesInitializationState.Initialized)
            throw new Exception("Unity Services not ready (state: " + UnityServices.State + ")");

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    /// ส่งคะแนนดีที่สุด (Leaderboard ตั้งเป็น Keep best score จึงส่งซ้ำได้ ไม่ทับของที่สูงกว่า)
    public static async void Submit(int score)
    {
        if (score <= 0) return;
        try
        {
            await EnsureSignedIn();
            await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, score);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Leaderboard] ส่งคะแนนไม่สำเร็จ: " + e.Message);
        }
    }

    public async void GetTop(int count, Action<List<LeaderboardEntry>, string> callback)
    {
        try
        {
            await EnsureSignedIn();

            // เผื่อคะแนนที่ทำไว้ก่อนมีออนไลน์/ตอนออฟไลน์ — ส่งซ้ำได้ปลอดภัย
            int best = SaveSystem.Profile.bestScore;
            if (best > 0) await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, best);

            var page = await LeaderboardsService.Instance.GetScoresAsync(
                LeaderboardId, new GetScoresOptions { Offset = 0, Limit = count });

            string myId = AuthenticationService.Instance.PlayerId;
            List<LeaderboardEntry> list = new List<LeaderboardEntry>();
            foreach (var e in page.Results)
            {
                string name = e.PlayerName ?? "Player";
                int hash = name.IndexOf('#');                 // ชื่อจาก UGS เป็นแบบ "Name#1234"
                if (hash > 0) name = name.Substring(0, hash);
                list.Add(new LeaderboardEntry { name = name, score = (int)e.Score, isPlayer = e.PlayerId == myId });
            }
            callback?.Invoke(list, null);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Leaderboard] โหลดไม่สำเร็จ: " + e.Message);
            callback?.Invoke(null, "Can't load leaderboard.\nCheck your internet.");
        }
    }
}
