using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YouHaveToLeaf.Gameplay.UI
{
    /// <summary>
    /// Manages the end-of-run celebration, name entry, leaderboard display, and navigation buttons.
    /// </summary>
    public sealed class EndRunController
    {
        private readonly MonoBehaviour coroutineRunner;
        private readonly float endRunPanelDelay;
        private readonly GameObject celebrationPanel;
        private readonly ParticleSystem confettiSystem;
        private readonly GameObject endRunPanel;
        private readonly GameObject nameEntrySection;
        private readonly GameObject leaderboardSection;
        private readonly TMP_InputField nameInputField;
        private readonly TMP_Text runTimeDisplayText;
        private readonly TMP_Text rankDisplayText;
        private readonly LeaderboardUIManager leaderboardUIManager;
        private readonly Action onEndRunPanelShown;

        private float completionTime;
        private LeaderboardEntry currentRunEntry;

        public EndRunController(
            MonoBehaviour coroutineRunner,
            float endRunPanelDelay,
            GameObject celebrationPanel,
            ParticleSystem confettiSystem,
            GameObject endRunPanel,
            GameObject nameEntrySection,
            GameObject leaderboardSection,
            TMP_InputField nameInputField,
            TMP_Text runTimeDisplayText,
            TMP_Text rankDisplayText,
            LeaderboardUIManager leaderboardUIManager,
            Action onEndRunPanelShown)
        {
            this.coroutineRunner = coroutineRunner;
            this.endRunPanelDelay = endRunPanelDelay;
            this.celebrationPanel = celebrationPanel;
            this.confettiSystem = confettiSystem;
            this.endRunPanel = endRunPanel;
            this.nameEntrySection = nameEntrySection;
            this.leaderboardSection = leaderboardSection;
            this.nameInputField = nameInputField;
            this.runTimeDisplayText = runTimeDisplayText;
            this.rankDisplayText = rankDisplayText;
            this.leaderboardUIManager = leaderboardUIManager;
            this.onEndRunPanelShown = onEndRunPanelShown;
        }

        public void BeginEndRunSequence(float runCompletionTime)
        {
            completionTime = runCompletionTime;
            coroutineRunner.StartCoroutine(ShowEndRunPanelDelayed());
        }

        public void OnConfirmName()
        {
            string playerName = nameInputField != null ? nameInputField.text : string.Empty;
            currentRunEntry = LeaderboardManager.AddEntry(playerName, completionTime);

            if (nameEntrySection != null) nameEntrySection.SetActive(false);
            if (leaderboardSection != null) leaderboardSection.SetActive(true);

            if (rankDisplayText != null)
            {
                int rank = LeaderboardManager.GetRank(currentRunEntry);
                rankDisplayText.text = string.Format("#{0} — {1}", rank, currentRunEntry.playerName);
            }

            if (leaderboardUIManager != null)
            {
                leaderboardUIManager.Refresh(currentRunEntry);
            }
        }

        public void OnReplay()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void OnBackToMenu()
        {
            SceneManager.LoadScene("MainMenu");
        }

        public void OnQuitGame()
        {
            Application.Quit();
        }

        private IEnumerator ShowEndRunPanelDelayed()
        {
            if (celebrationPanel != null) celebrationPanel.SetActive(true);
            if (confettiSystem != null)
            {
                confettiSystem.Clear();
                confettiSystem.Play();
            }

            if (endRunPanelDelay > 0f)
            {
                yield return new WaitForSeconds(endRunPanelDelay);
            }

            if (celebrationPanel != null) celebrationPanel.SetActive(false);
            if (confettiSystem != null)
            {
                confettiSystem.Stop();
                confettiSystem.Clear();
            }

            if (endRunPanel == null)
            {
                yield break;
            }

            endRunPanel.SetActive(true);
            onEndRunPanelShown?.Invoke();

            if (nameEntrySection != null) nameEntrySection.SetActive(true);
            if (leaderboardSection != null) leaderboardSection.SetActive(false);

            if (runTimeDisplayText != null)
            {
                runTimeDisplayText.text = string.Format("Temps : {0:F2}s", completionTime);
            }

            if (nameInputField != null)
            {
                nameInputField.text = string.Empty;
            }
        }
    }
}
