using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// ปุ่มเปิด/ปิดการสั่นใน Settings — วางบนปุ่มที่มีข้อความลูกอยู่ ไม่ต้องผูกอะไรเพิ่ม
/// ค่าเก็บใน Haptics.Enabled (PlayerPrefs) จึงจำค่าข้ามการเปิดเกมใหม่
[RequireComponent(typeof(Button))]
public class VibrationToggle : MonoBehaviour
{
    private TMP_Text label;

    private void Awake()
    {
        label = GetComponentInChildren<TMP_Text>(true);
        GetComponent<Button>().onClick.AddListener(Toggle);
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Toggle()
    {
        Haptics.Enabled = !Haptics.Enabled;
        Refresh();
        if (Haptics.Enabled) Haptics.Strong();   // ให้ลองสัมผัสทันทีที่เปิด
    }

    private void Refresh()
    {
        if (label != null) label.text = Haptics.Enabled ? "Vibration: ON" : "Vibration: OFF";
    }
}
