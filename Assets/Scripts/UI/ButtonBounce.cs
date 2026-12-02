using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// ปุ่มยุบตอนกด แล้วเด้งกลับแบบสปริง (จากไกด์ไลน์ Bubble Tapper)
/// ทำงานผ่าน IPointer handler ของ EventSystem จึงใช้ได้กับ New Input System (InputSystemUIInputModule)
/// ห้ามใส่คู่กับ UIIdleMotion.pulse บน object เดียวกัน (ทั้งคู่ขยับ scale) — ให้ pulse อยู่ที่กล่องพ่อ
public class ButtonBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float pressedScale = 0.88f;
    public float stiffness = 420f;
    public float damping = 16f;

    private Vector3 baseScale = Vector3.one;
    private float current = 1f;
    private float target = 1f;
    private float velocity;
    private Selectable selectable;

    private void Awake()
    {
        baseScale = transform.localScale;
        selectable = GetComponent<Selectable>();
    }

    private void OnEnable()
    {
        current = 1f;
        target = 1f;
        velocity = 0f;
        transform.localScale = baseScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        target = pressedScale;
    }

    public void OnPointerUp(PointerEventData eventData) { target = 1f; }

    public void OnPointerExit(PointerEventData eventData) { target = 1f; }

    private void Update()
    {
        if (Mathf.Approximately(current, 1f) && Mathf.Approximately(target, 1f) && Mathf.Abs(velocity) < 0.001f) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        velocity += (target - current) * stiffness * dt;
        velocity *= Mathf.Exp(-damping * dt);
        current += velocity * dt;
        transform.localScale = baseScale * current;
    }
}
