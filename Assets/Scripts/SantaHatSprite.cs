using UnityEngine;

/// สร้างสไปรต์หมวกซานต้าด้วยโค้ด (ไม่ต้องมีไฟล์รูป) — ใช้โชว์ตอนกิจกรรมคริสต์มาส
/// วาดชั้นเดียวแล้วขอบสีกรมท่าเหมือนสไตล์ปลาในเกม
public static class SantaHatSprite
{
    private const int Size = 128;
    private static Sprite cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        fromFiles = null;
    }

    private static Sprite[] fromFiles;

    /// เลือกหมวกจากรูปใน Resources/Hats (Hat_Santa, Hat_Elf, ...) ตาม index — ไม่มีรูปก็ใช้หมวกที่วาดด้วยโค้ดแทน
    public static Sprite Pick(int index)
    {
        if (fromFiles == null)
        {
            Sprite[] all = Resources.LoadAll<Sprite>("Hats");
            System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
            fromFiles = all;
        }
        if (fromFiles.Length == 0) return Get();
        return fromFiles[Mathf.Abs(index) % fromFiles.Length];
    }

    private static Sprite Get()
    {
        if (cached != null) return cached;

        Color outline = new Color(0.10f, 0.12f, 0.35f, 1f);
        Color red = new Color(0.88f, 0.14f, 0.18f, 1f);
        Color redShade = new Color(0.70f, 0.08f, 0.14f, 1f);
        Color white = new Color(0.98f, 0.98f, 1f, 1f);

        Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "SantaHat"
        };

        Color[] px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                px[y * Size + x] = Shade(p, outline, red, redShade, white);
            }
        }

        tex.SetPixels(px);
        tex.Apply();

        // pivot กลางรูป (เหมือนรูปใน Resources/Hats) — 128px = 1 หน่วย
        cached = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        cached.name = "SantaHat";
        return cached;
    }

    // ------------------------------------------------------------ shape math

    // ตัวหมวก: ปลายโค้งตกไปทางขวา — ความกว้างลดลงตามความสูง
    private static float HatBody(Vector2 p, float grow)
    {
        float t = Mathf.InverseLerp(26f, 100f, p.y);          // 0 ที่ฐาน → 1 ที่ปลาย
        float bend = t * t * 34f;                              // ปลายเอนไปทางขวา
        float center = 60f + bend;
        float half = Mathf.Lerp(38f, 4f, Mathf.Pow(t, 0.85f)) + grow;
        float d = Mathf.Abs(p.x - center) - half;              // <0 = ข้างใน
        float cut = Mathf.Max(p.y - (102f + grow), (26f - grow) - p.y);
        return Mathf.Max(d, cut);
    }

    // ขอบสีขาว (แถบขนสัตว์) เป็นแคปซูลแนวนอนที่ฐาน
    private static float Brim(Vector2 p, float grow)
    {
        Vector2 a = new Vector2(30f, 28f), b = new Vector2(90f, 28f);
        float r = 13f + grow;
        Vector2 ab = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * h)).magnitude - r;
    }

    private static float Pom(Vector2 p, float grow)
    {
        Vector2 c = new Vector2(60f + 34f + 2f, 104f);
        return (p - c).magnitude - (12f + grow);
    }

    private static Color Shade(Vector2 p, Color outline, Color red, Color redShade, Color white)
    {
        const float o = 5f;   // ความหนาขอบ
        float aa = 1.2f;

        float dFill = Mathf.Min(HatBody(p, 0f), Mathf.Min(Brim(p, 0f), Pom(p, 0f)));
        float dOut = Mathf.Min(HatBody(p, o), Mathf.Min(Brim(p, o), Pom(p, o)));

        float outA = Mathf.Clamp01(0.5f - dOut / aa);
        if (outA <= 0f) return Color.clear;

        Color c = outline;
        float fillA = Mathf.Clamp01(0.5f - dFill / aa);
        if (fillA > 0f)
        {
            Color inside;
            if (Brim(p, 0f) < 0f || Pom(p, 0f) < 0f) inside = white;
            else inside = Color.Lerp(red, redShade, Mathf.Clamp01((p.x - 60f) / 60f)); // เงาด้านขวา
            c = Color.Lerp(outline, inside, fillA);
        }
        c.a = outA;
        return c;
    }
}
