using System.Collections.Generic;

/// <summary>
/// Data class representing one completed run entry.
/// </summary>
public class LeaderboardEntry
{
    public string playerName;
    public float completionTime;
    public int sessionId;

    public LeaderboardEntry(string name, float time, int id)
    {
        playerName = name;
        completionTime = time;
        sessionId = id;
    }
}

/// <summary>
/// Static session-scoped leaderboard. Data lives in memory for the duration of the app process.
/// No MonoBehaviour needed — static fields survive scene loads automatically.
/// </summary>
public static class LeaderboardManager
{
    private static readonly List<LeaderboardEntry> _entries = new List<LeaderboardEntry>();
    private static int _unknownCounter = 0;

    /// <summary>Returns the next fallback name, e.g. "Unknown1", "Unknown2".</summary>
    public static string GetNextUnknownName()
    {
        _unknownCounter++;
        return "Unknown" + _unknownCounter;
    }

    /// <summary>Adds a run entry. Pass an empty/null name to use Unknown+id.</summary>
    public static LeaderboardEntry AddEntry(string playerName, float completionTime)
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = GetNextUnknownName();
        }

        var entry = new LeaderboardEntry(playerName.Trim(), completionTime, _entries.Count + 1);
        _entries.Add(entry);
        return entry;
    }

    /// <summary>Returns all entries sorted by time ascending (best first).</summary>
    public static List<LeaderboardEntry> GetEntriesSorted()
    {
        var sorted = new List<LeaderboardEntry>(_entries);
        sorted.Sort((a, b) => a.completionTime.CompareTo(b.completionTime));
        return sorted;
    }

    /// <summary>Returns the 1-based rank for a given entry, or -1 if not found.</summary>
    public static int GetRank(LeaderboardEntry entry)
    {
        List<LeaderboardEntry> sorted = GetEntriesSorted();
        int index = sorted.IndexOf(entry);
        return index >= 0 ? index + 1 : -1;
    }

    public static bool HasEntries() => _entries.Count > 0;

    /// <summary>Clears all entries (useful for testing).</summary>
    public static void Clear()
    {
        _entries.Clear();
        _unknownCounter = 0;
    }
}
