using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// แถว Leaderboard 1 แถว: #อันดับ · avatar (วงกลมสี + ตัวอักษรแรก — mockup) · ชื่อ · คะแนน
public class LeaderboardRowUI : MonoBehaviour
{
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private Image avatar;
    [SerializeField] private TMP_Text avatarInitial;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private Image background;
    [SerializeField] private Color playerTint = new Color(1f, 0.93f, 0.6f, 1f);

    public void Set(int rank, string playerName, int score, bool isPlayer)
    {
        rankText.text = "#" + rank;
        nameText.text = playerName;
        scoreText.text = score.ToString("N0");

        if (avatar != null) avatar.color = Color.white;   // ตาม Figma: วงกลมขาว
        if (avatarInitial != null)
        {
            avatarInitial.text = string.IsNullOrEmpty(playerName) ? "?" : playerName.Substring(0, 1).ToUpperInvariant();
        }
        if (background != null && isPlayer) background.color = playerTint;
    }

    /// สีจากชื่อ (ไม่ใช้ GetHashCode เพราะค่าไม่คงที่ระหว่างแพลตฟอร์ม)
    private static Color AvatarColor(string s)
    {
        int h = 17;
        if (!string.IsNullOrEmpty(s)) foreach (char c in s) h = h * 31 + c;
        float hue = Mathf.Abs(h % 360) / 360f;
        return Color.HSVToRGB(hue, 0.4f, 1f);
    }
}
