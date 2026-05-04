using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuManager : MonoBehaviour
{

    public GameObject settingsPanel;
    public GameObject leaderboardPanel;

    private LeaderboardUIManager _leaderboardUIManager;

    private void Awake()
    {
        if (leaderboardPanel != null)
        {
            _leaderboardUIManager = leaderboardPanel.GetComponent<LeaderboardUIManager>();
            leaderboardPanel.SetActive(false);
        }
    }


    public void PlayGame()
    {
        SceneManager.LoadScene("MainScene"); 
    }


    public void OpenSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    public void OpenLeaderboard()
    {
        if (leaderboardPanel == null) return;
        leaderboardPanel.SetActive(true);
        _leaderboardUIManager?.Refresh();
    }

    public void CloseLeaderboard()
    {
        if (leaderboardPanel != null)
            leaderboardPanel.SetActive(false);
    }

    public void ExitGame()
    {
        UnityEngine.Application.Quit();
    }
}