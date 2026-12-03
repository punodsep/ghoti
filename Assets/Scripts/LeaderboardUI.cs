using System;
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
    /// โหลดแบบ async: สำเร็จ → callback(entries, null), ล้มเหลว/ออฟไลน์ → callback(null, ข้อความ error)
    void GetTop(int count, Action<List<LeaderboardEntry>, string> callback);
}

public class LocalMockLeaderboard : ILeaderboardSource
{
    private static readonly string[] Names =
    {
        "Coral", "Pearl", "Marina", "Kai", "Nami", "Reef", "Tide", "Splash", "Bubbles", "Finn", "Shelly", "Wave"
    };

    public void GetTop(int count, Action<List<LeaderboardEntry>, string> callback)
    {
        List<LeaderboardEntry> list = new List<LeaderboardEntry>();
        for (int i = 0; i < Names.Length; i++)
        {
            list.Add(new LeaderboardEntry { name = Names[i], score = 180000 - i * 13500 });
        }

        list.Add(new LeaderboardEntry { name = "You", score = SaveSystem.Profile.bestScore, isPlayer = true });
        list.Sort((a, b) => b.score.CompareTo(a.score));
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        callback?.Invoke(list, null);
    }
}

/// หน้า Leaderboard: สร้างแถวตามจำนวนที่ตั้ง (10) ใต้ VerticalLayoutGroup
/// โหลดแบบ async — ระหว่างโหลดแสดง "Loading...", ถ้าล้มเหลวแสดงข้อความ + ปุ่ม Retry (ถ้าผูกไว้)
public class LeaderboardUI : MonoBehaviour
{
    [SerializeField] private Transform rowContainer;
    [SerializeField] private LeaderboardRowUI rowPrefab;
    [SerializeField] private int rowCount = 10;
    [SerializeField] private TMPro.TMP_Text statusText;       // ไม่ผูก = ไม่แสดงสถานะ
    [SerializeField] private UnityEngine.UI.Button retryButton; // ไม่ผูก = ไม่มีปุ่ม

    private ILeaderboardSource source = new UgsLeaderboard();   // ออฟไลน์/ยังไม่ตั้งค่า → จะแสดง Retry (สลับเป็น LocalMockLeaderboard ได้ถ้าต้องการข้อมูลจำลอง)
    private int requestId;   // กันผลของคำขอเก่าที่ตอบช้ากว่าคำขอใหม่

    public void SetSource(ILeaderboardSource newSource)
    {
        source = newSource;
        if (isActiveAndEnabled) Refresh();
    }

    private void Awake()
    {
        if (retryButton != null) retryButton.onClick.AddListener(Refresh);
    }

    private void OnEnable() { Refresh(); }

    private void OnDisable() { requestId++; }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message ?? "";
            statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }
        if (retryButton != null) retryButton.gameObject.SetActive(message != null && message != "Loading...");
    }

    private void ClearRows()
    {
        if (rowContainer == null) return;
        foreach (Transform child in rowContainer)
        {
            if (child.GetComponent<LeaderboardRowUI>() == null) continue;   // ข้ามข้อความสถานะ/ปุ่ม Retry
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    private void Refresh()
    {
        if (rowContainer == null || rowPrefab == null) return;

        int id = ++requestId;
        ClearRows();
        SetStatus("Loading...");

        source.GetTop(rowCount, (entries, error) =>
        {
            if (id != requestId || this == null) return;   // ถูกแทนที่/ปิดหน้าไปแล้ว

            if (entries == null)
            {
                SetStatus(string.IsNullOrEmpty(error) ? "Can't load leaderboard" : error);
                return;
            }

            SetStatus(null);
            for (int i = 0; i < entries.Count; i++)
            {
                LeaderboardRowUI row = Instantiate(rowPrefab, rowContainer);
                row.Set(i + 1, entries[i].name, entries[i].score, entries[i].isPlayer);
            }

            // เติมแถวว่างให้ครบ rowCount — ถ้ามีผู้เล่นน้อย แถวจะไม่ยืดเต็มกรอบ
            for (int i = entries.Count; i < rowCount; i++)
            {
                LeaderboardRowUI row = Instantiate(rowPrefab, rowContainer);
                row.SetEmpty(i + 1);
            }
        });
    }
}
