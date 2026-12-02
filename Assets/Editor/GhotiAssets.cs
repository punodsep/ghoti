using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// ตัวช่วยฝั่ง Editor: โหลดรูป UI จาก Assets/Art/UI/Ghoti (ตั้งเป็น Sprite + 9-slice ให้อัตโนมัติ),
/// สร้าง TMP Font Asset ของ Cherry Bomb One (มี Sarabun เป็น fallback สำหรับภาษาไทย) และ material ตัวหนังสือมีขอบ
public static class GhotiAssets
{
    public const string Dir = "Assets/Art/UI/Ghoti";
    private const string CherryTtf = "Assets/Fonts/CherryBombOne-Regular.ttf";
    private const string CherryAsset = "Assets/Fonts/CherryBombOne SDF.asset";
    private const string SarabunAsset = "Assets/Fonts/Sarabun-Regular SDF.asset";

    // ขอบ 9-slice (ซ้าย, ล่าง, ขวา, บน) หน่วยพิกเซลของรูป — ไม่อยู่ในรายการ = ไม่ slice
    private static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "panel_shop", new Vector4(90, 90, 90, 90) },
        { "row_white", new Vector4(50, 50, 50, 50) },
        { "btn_plain_teal", new Vector4(50, 50, 50, 50) },
        { "btn_plain_pink", new Vector4(50, 50, 50, 50) },
        { "row_leaderboard", new Vector4(56, 56, 56, 56) },
        { "panel_leaderboard", new Vector4(70, 70, 70, 70) },
        { "panel_collection", new Vector4(8, 70, 60, 240) },   // ขอบบน 240 ครอบรูป My Collection ไม่ให้ยืดเพี้ยน
        { "tab_white", new Vector4(36, 36, 36, 36) },
        { "frame_game_tank", new Vector4(30, 60, 30, 0) },    // ขอบบนเปิด
    };

    private static readonly HashSet<string> Warned = new HashSet<string>();

    /// รีอิมพอร์ตรูปทุกไฟล์ในโฟลเดอร์ให้เป็น Sprite (เรียกก่อนสร้าง UI)
    public static void EnsureAll()
    {
        if (!Directory.Exists(Dir))
        {
            Debug.LogWarning($"[Ghoti] ไม่พบโฟลเดอร์ {Dir} — วางรูป UI ที่ export จาก Figma ไว้ที่นี่");
            return;
        }

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string file in Directory.GetFiles(Dir, "*.png"))
            {
                ConfigureSprite(file.Replace('\\', '/'));
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();
    }

    private static void ConfigureSprite(string path)
    {
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;

        string key = Path.GetFileNameWithoutExtension(path);
        Vector4 border = Borders.TryGetValue(key, out Vector4 b) ? b : Vector4.zero;

        bool ok = imp.textureType == TextureImporterType.Sprite &&
                  imp.spriteImportMode == SpriteImportMode.Single &&
                  imp.spriteBorder == border &&
                  !imp.mipmapEnabled &&
                  imp.alphaIsTransparency;
        if (ok) return;

        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.spritePixelsPerUnit = 100f;
        imp.spriteBorder = border;
        imp.SaveAndReimport();
    }

    /// โหลดรูปตามชื่อไฟล์ (ไม่ต้องมี .png) — ไม่มีไฟล์ = null (ผู้เรียกใช้สีสำรองแทน)
    public static Sprite Load(string name)
    {
        string path = $"{Dir}/{name}.png";
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null && Warned.Add(name))
        {
            Debug.LogWarning($"[Ghoti] ยังไม่มีรูป {path} — ใช้สีสำรองไปก่อน");
        }
        return s;
    }

    public static TMP_FontAsset BodyFont()
    {
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SarabunAsset) ?? TMP_Settings.defaultFontAsset;
    }

    /// Cherry Bomb One (หัวข้อ/ปุ่ม) — สร้างครั้งแรกอัตโนมัติจากไฟล์ .ttf และใส่ Sarabun เป็น fallback ให้ตัวอักษรไทย
    public static TMP_FontAsset TitleFont()
    {
        TMP_FontAsset fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CherryAsset);
        if (fa != null) return fa;

        Font ttf = AssetDatabase.LoadAssetAtPath<Font>(CherryTtf);
        if (ttf == null)
        {
            Debug.LogWarning($"[Ghoti] ไม่พบ {CherryTtf} — ใช้ Sarabun แทน");
            return null;
        }

        fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        fa.name = "CherryBombOne SDF";
        AssetDatabase.CreateAsset(fa, CherryAsset);

        if (fa.material != null)
        {
            fa.material.name = "CherryBombOne SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }
        if (fa.atlasTextures != null)
        {
            for (int i = 0; i < fa.atlasTextures.Length; i++)
            {
                fa.atlasTextures[i].name = "CherryBombOne SDF Atlas " + i;
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
            }
        }

        TMP_FontAsset sarabun = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SarabunAsset);
        if (sarabun != null) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { sarabun };

        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        Debug.Log("[Ghoti] สร้าง TMP Font Asset: " + CherryAsset);
        return fa;
    }

    /// Material ตัวหนังสือมีขอบ (ทำจาก material ของฟอนต์) — ใช้กับหัวข้อ/ตัวเลขบนพื้นสว่าง
    public static Material OutlineMaterial(TMP_FontAsset font, string name, Color outline, float width)
    {
        if (font == null || font.material == null) return null;

        string path = $"Assets/Fonts/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        m = new Material(font.material) { name = name };
        m.EnableKeyword(ShaderUtilities.Keyword_Outline);
        m.SetColor(ShaderUtilities.ID_OutlineColor, outline);
        m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
