using System.Collections.Generic;
using UnityEngine;

public struct LeaderboardEntry
{
    public string name;
    public int score;
    public bool isPlayer;
}

/// แหล่งข้อมูล Leaderboard — ตอนนี้เป็นข้อมูลจำลองในเครื่อง
/// เมื่อทำ Unity Gaming Services Leaderboards แล้ว ให้เขียนคลาสใหม่ที่ implement interface นี้แล้วสลับใน LeaderboardUI
public interface ILeaderboardSource
{
    List<LeaderboardEntry> GetTop(int count);
}

public class LocalMockLeaderboard : ILeaderboardSource
{
    private static readonly string[] Names =
    {
        "Coral", "Pearl", "Marina", "Kai", "Nami", "Reef", "Tide", "Splash", "Bubbles", "Finn", "Shelly", "Wave"
    };

    public List<LeaderboardEntry> GetTop(int count)
    {
        List<LeaderboardEntry> list = new List<LeaderboardEntry>();
        for (int i = 0; i < Names.Length; i++)
        {
            list.Add(new LeaderboardEntry { name = Names[i], score = 180000 - i * 13500 });
        }

        list.Add(new LeaderboardEntry { name = "You", score = SaveSystem.Profile.bestScore, isPlayer = true });
        list.Sort((a, b) => b.score.CompareTo(a.score));
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        return list;
    }
}

/// หน้า Leaderboard: สร้างแถวตามจำนวนที่ตั้ง (10) ใต้ VerticalLayoutGroup
public class LeaderboardUI : MonoBehaviour
{
    [SerializeField] private Transform rowContainer;
    [SerializeField] private LeaderboardRowUI rowPrefab;
    [SerializeField] private int rowCount = 10;

    private ILeaderboardSource source = new LocalMockLeaderboard();

    public void SetSource(ILeaderboardSource newSource)
    {
        source = newSource;
        if (isActiveAndEnabled) Refresh();
    }

    private void OnEnable() { Refresh(); }

    private void Refresh()
    {
        if (rowContainer == null || rowPrefab == null) return;

        foreach (Transform child in rowContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        List<LeaderboardEntry> entries = source.GetTop(rowCount);
        for (int i = 0; i < entries.Count; i++)
        {
            LeaderboardRowUI row = Instantiate(rowPrefab, rowContainer);
            row.Set(i + 1, entries[i].name, entries[i].score, entries[i].isPlayer);
        }
    }
}
