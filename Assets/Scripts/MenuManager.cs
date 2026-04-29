using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;

public class MenuManager : MonoBehaviour
{

    public GameObject settingsPanel;


    public void PlayGame()
    {
        SceneManager.LoadScene("MainScene"); 
    }


    public void OpenSettings()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }


    public void ExitGame()
    {
        UnityEngine.Debug.Log("Game exited");
        UnityEngine.Application.Quit();
    }
}