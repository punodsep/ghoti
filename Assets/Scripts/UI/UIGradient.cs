using UnityEngine;
using UnityEngine.UI;

/// ไล่สีแนวตั้ง (บน → ล่าง) ให้ Image/Text — ใช้เป็นพื้นหลังสำรองตอนที่ยังไม่มี bg_ocean.png
[RequireComponent(typeof(Graphic))]
public class UIGradient : BaseMeshEffect
{
    public Color top = Color.white;
    public Color bottom = Color.white;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;

        Rect rect = graphic.rectTransform.rect;
        UIVertex v = default;
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            float t = Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y);
            v.color = (Color32)((Color)v.color * Color.Lerp(bottom, top, t));
            vh.SetUIVertex(v, i);
        }
    }
}
