using UnityEngine;

/// ตั้งค่าหน้าจอมือถือตอนเริ่มเกม (ไม่ต้องวางใน Scene) — ล็อกแนวตั้ง, 60 FPS, ไม่ให้จอดับระหว่างเล่น
public static class MobileBootstrap
{
    public const int TargetFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Application.targetFrameRate = TargetFrameRate;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

#if UNITY_ANDROID || UNITY_IOS
        Screen.autorotateToPortrait = true;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;
        Screen.orientation = ScreenOrientation.Portrait;
#endif
    }
}
