using UnityEngine;

/// สั่นเบา ๆ ตอน merge (Android เท่านั้น — ใน Editor ไม่ทำอะไร)
/// Tap = ปลาธรรมดารวมกัน (สั้นมาก), Strong = Top Merge (ยาวกว่า)
public static class Haptics
{
    private const string PrefKey = "ghoti_haptics";
    private const float MinInterval = 0.06f;   // กัน chain merge รัว ๆ จนเครื่องสั่นไม่หยุด

    private static float lastTime = -10f;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static AndroidJavaClass effectClass;
    private static int apiLevel;
    private static bool inited;
#endif

    // ปิด Domain Reload → ล้าง static ตอนเริ่ม Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lastTime = -10f;
#if UNITY_ANDROID && !UNITY_EDITOR
        vibrator = null;
        effectClass = null;
        inited = false;
#endif
    }

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(PrefKey, 1) == 1;
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static void Tap() => Vibrate(20, 80);
    public static void Strong() => Vibrate(60, 255);

    private static void Vibrate(long ms, int amplitude)
    {
        if (!Enabled) return;
        if (Time.unscaledTime - lastTime < MinInterval) return;
        lastTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (!inited) Init();
            if (vibrator == null) return;

            if (apiLevel >= 26 && effectClass != null)
            {
                using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    vibrator.Call("vibrate", effect);
            }
            else
            {
                vibrator.Call("vibrate", ms);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Haptics] " + e.Message);
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void Init()
    {
        inited = true;
        using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");

        using (AndroidJavaClass version = new AndroidJavaClass("android.os.Build$VERSION"))
            apiLevel = version.GetStatic<int>("SDK_INT");

        if (apiLevel >= 26) effectClass = new AndroidJavaClass("android.os.VibrationEffect");
    }
#endif

    // Unity จะใส่สิทธิ์ VIBRATE ใน AndroidManifest ให้เองเมื่อโค้ดอ้างถึง Handheld.Vibrate
    // (ฟังก์ชันนี้ไม่ถูกเรียก — มีไว้ให้ตัวสแกนเห็นเท่านั้น)
    private static void KeepVibratePermission()
    {
        if (false) Handheld.Vibrate();
    }
}
