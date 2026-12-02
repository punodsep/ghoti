using UnityEngine;
using UnityEngine.UI;

/// ปุ่มแถบล่าง: สลับรูปปกติ ↔ รูปตอนเลือก (รูป active ใหญ่กว่าและมีป้ายชื่อในรูป)
public class NavButtonView : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Sprite normal;
    [SerializeField] private Sprite active;

    public void SetActive(bool on)
    {
        if (icon == null) return;
        Sprite s = on ? active : normal;
        if (s == null) return;
        icon.sprite = s;
        icon.SetNativeSize();
    }
}
