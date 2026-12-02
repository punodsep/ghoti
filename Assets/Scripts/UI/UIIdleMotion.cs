using UnityEngine;

/// ขยับเบา ๆ ตลอดเวลา: ลอยขึ้นลง / หายใจ (ขยาย-หด) / โยก — ใช้ Time.unscaledTime จึงขยับตอน pause ได้
/// ข้อควรระวัง: bob แก้ anchoredPosition → อย่าใส่กับ object ที่ Layout Group คุมตำแหน่งอยู่
/// ให้ใส่กับลูกที่ยืดเต็มกล่อง (anchor stretch) ภายใต้กล่องที่ Layout คุมแทน
public class UIIdleMotion : MonoBehaviour
{
    [Header("ลอยขึ้นลง")] public float bobAmount;
    public float bobSpeed = 2f;
    [Header("ขยาย-หด")] public float pulseAmount;
    public float pulseSpeed = 3f;
    [Header("โยก (องศา)")] public float tiltAmount;
    public float tiltSpeed = 1.5f;
    public float phase;

    private RectTransform rect;
    private Vector2 basePosition;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        rect = transform as RectTransform;
        if (rect != null) basePosition = rect.anchoredPosition;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float t = Time.unscaledTime + phase;

        if (rect != null && bobAmount != 0f)
            rect.anchoredPosition = basePosition + new Vector2(0f, Mathf.Sin(t * bobSpeed) * bobAmount);

        if (pulseAmount != 0f)
            transform.localScale = baseScale * (1f + Mathf.Sin(t * pulseSpeed) * pulseAmount);

        if (tiltAmount != 0f)
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * tiltSpeed) * tiltAmount);
    }
}
