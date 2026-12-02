using UnityEngine;

/// วางกรอบ UI (frame_game_tank) ให้ตรงกับโหลในโลกฟิสิกส์ ไม่ว่าจอจะสัดส่วนไหน
/// คำนวณขอบด้านในจาก collider ผนังซ้าย/ขวา/พื้น แล้วแปลงเป็นตำแหน่งบน Canvas ทุกเฟรม
[RequireComponent(typeof(RectTransform))]
public class WorldRectFrame : MonoBehaviour
{
    [SerializeField] private Collider2D leftWall;
    [SerializeField] private Collider2D rightWall;
    [SerializeField] private Collider2D floor;
    [Tooltip("ความสูงของขอบบนกรอบ (พิกัดโลก Y) — ปกติใช้เส้น Game Over")]
    [SerializeField] private float topWorldY = 6f;
    [Tooltip("ความหนาของขอบรูป (พิกเซล Canvas) ที่ยื่นออกนอกพื้นที่เล่น: ซ้าย/ล่าง/ขวา/บน")]
    [SerializeField] private Vector4 borderPixels = new Vector4(22f, 22f, 22f, 0f);
    [SerializeField] private Camera worldCamera;

    private RectTransform rt;
    private RectTransform parentRt;
    private Canvas rootCanvas;

    private void Awake()
    {
        rt = (RectTransform)transform;
        parentRt = rt.parent as RectTransform;
        rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
        if (worldCamera == null) worldCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (leftWall == null || rightWall == null || floor == null || worldCamera == null || parentRt == null) return;

        float xMin = leftWall.bounds.max.x;
        float xMax = rightWall.bounds.min.x;
        float yMin = floor.bounds.max.y;

        if (!ToLocal(new Vector3(xMin, yMin, 0f), out Vector2 bl)) return;
        if (!ToLocal(new Vector3(xMax, topWorldY, 0f), out Vector2 tr)) return;

        bl -= new Vector2(borderPixels.x, borderPixels.y);
        tr += new Vector2(borderPixels.z, borderPixels.w);

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = tr - bl;
        rt.anchoredPosition = (bl + tr) * 0.5f;
    }

    /// พิกัดโลก → พิกัดเทียบจุดกึ่งกลางของ RectTransform พ่อ
    private bool ToLocal(Vector3 world, out Vector2 local)
    {
        Vector2 screen = worldCamera.WorldToScreenPoint(world);
        Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera : null;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, screen, uiCam, out local)) return false;
        local -= parentRt.rect.center;
        return true;
    }
}
