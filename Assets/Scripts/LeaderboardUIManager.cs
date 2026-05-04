using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

/// <summary>
/// Populates a scroll-view with leaderboard entries.
/// Attach to the LeaderboardPanel (or EndRunPanel's leaderboard section).
/// Wire entriesContainer → Content transform, leaderboardRowPrefab → LeaderboardRow prefab,
/// scrollRect → the ScrollRect component.
/// </summary>
public class LeaderboardUIManager : MonoBehaviour
{
    [SerializeField] private Transform entriesContainer;
    [SerializeField] private GameObject leaderboardRowPrefab;
    [SerializeField] private ScrollRect scrollRect;

    /// <summary>
    /// Clears the list and rebuilds it from the current session data.
    /// Pass highlightedEntry to visually mark the current player's row.
    /// </summary>
    public void Refresh(LeaderboardEntry highlightedEntry = null)
    {
        if (entriesContainer == null || leaderboardRowPrefab == null)
        {
            return;
        }

        // Destroy existing rows
        for (int i = entriesContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(entriesContainer.GetChild(i).gameObject);
        }

        List<LeaderboardEntry> sorted = LeaderboardManager.GetEntriesSorted();
        int highlightIndex = -1;

        for (int i = 0; i < sorted.Count; i++)
        {
            LeaderboardEntry entry = sorted[i];
            bool isHighlighted = entry == highlightedEntry;

            GameObject row = Instantiate(leaderboardRowPrefab, entriesContainer);

            TMP_Text rankText = row.transform.Find("RankText")?.GetComponent<TMP_Text>();
            TMP_Text nameText = row.transform.Find("NameText")?.GetComponent<TMP_Text>();
            TMP_Text timeText = row.transform.Find("TimeText")?.GetComponent<TMP_Text>();
            Image rowBg = row.GetComponent<Image>();

            if (rankText != null) rankText.text = "#" + (i + 1);
            if (nameText != null) nameText.text = entry.playerName;
            if (timeText != null) timeText.text = entry.completionTime.ToString("F2") + "s";

            if (isHighlighted)
            {
                highlightIndex = i;
                if (rowBg != null)
                    rowBg.color = new Color(1f, 0.84f, 0.1f, 0.4f);

                FontStyles bold = FontStyles.Bold;
                if (rankText != null) rankText.fontStyle = bold;
                if (nameText != null) nameText.fontStyle = bold;
                if (timeText != null) timeText.fontStyle = bold;
            }
        }

        // Auto-scroll to the highlighted row
        if (highlightIndex >= 0 && scrollRect != null && sorted.Count > 1)
        {
            Canvas.ForceUpdateCanvases();
            float normalizedPos = 1f - (float)highlightIndex / (sorted.Count - 1);
            scrollRect.verticalNormalizedPosition = Mathf.Clamp01(normalizedPos);
        }
    }
}
