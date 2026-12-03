using UnityEditor;
using UnityEngine;

/// ตั้งค่ารูปใน Assets/Resources/Hats ให้เป็น Sprite อัตโนมัติ (512px = 1 หน่วย, pivot กลางรูป)
/// วางรูปหมวกใหม่ชื่อ Hat_*.png ในโฟลเดอร์นี้ได้เลย เกมจะสุ่มใช้ให้เอง
public class HatTextureImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Hats/")) return;

        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 512f;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;

        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Center;
        ti.SetTextureSettings(s);
    }
}
