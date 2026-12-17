using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YouHaveToLeaf.Gameplay.UI;

public class MenuManager : MonoBehaviour
{

    public GameObject settingsPanel;
    public GameObject infoPanel;
    public GameObject rulesPanel;
    public GameObject tipsPanel;
    public GameObject AlmanachPanel;
    [SerializeField] private Button buttonRules;
    [SerializeField] private Button buttonTips;

    public GameObject leaderboardPanel;

    private LeaderboardUIManager _leaderboardUIManager;

    private void Awake()
    {
        if (leaderboardPanel != null)
        {
            _leaderboardUIManager = leaderboardPanel.GetComponent<LeaderboardUIManager>();
            leaderboardPanel.SetActive(false);
        }

        RunInsectSelectorUI selector = GetComponent<RunInsectSelectorUI>();
        if (selector == null)
        {
            selector = gameObject.AddComponent<RunInsectSelectorUI>();
        }
        selector.BuildIfNeeded();
    }


    public void PlayGame()
    {
        SceneManager.LoadScene("MainScene"); 
    }


    public void OpenSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    public void OpenInfos()
    {
        infoPanel.SetActive(!infoPanel.activeSelf);
        rulesPanel.SetActive(true);
    }

    public void OpenAlmanach()
    {
        AlmanachPanel.SetActive(!AlmanachPanel.activeSelf);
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

    public void ShowRules()
    {
        rulesPanel.SetActive(true);
        tipsPanel.SetActive(false);
        changeOpacityButton(buttonRules,1f);
        changeOpacityButton(buttonTips,0.4f);
    }
    
    public void ShowTips()
    {
        rulesPanel.SetActive(false);
        tipsPanel.SetActive(true);
        changeOpacityButton(buttonRules,0.4f);
        changeOpacityButton(buttonTips,1f);
    }

    
    private void changeOpacityButton(Button b,float opacity)
    {
        Color couleur = b.targetGraphic.color;
        couleur.a = opacity;
        b.targetGraphic.color = couleur;
    }

}