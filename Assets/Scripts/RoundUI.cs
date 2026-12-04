using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//shows the round timer, the master only end game button, and the end menu with the winner
public class RoundUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private Button endGameButton;
    [SerializeField] private int mainMenuSceneIndex = 0;

    [Header("End Menu")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitleText;
    [SerializeField] private TMP_Text resultText;
    [SerializeField] private Button mainMenuButton;

    private int lastShownSeconds = -1;
    private bool showingWaiting;

    private void Awake()
    {
        resultPanel.SetActive(false);
        endGameButton.gameObject.SetActive(false);
        timerText.text = string.Empty;

        endGameButton.onClick.AddListener(gameManager.EndGameByMaster);
        mainMenuButton.onClick.AddListener(BackToMainMenu);
        gameManager.OnRoundOver += ShowResult;
    }

    private void OnDestroy()
    {
        //photon destroys the game manager first when the session closes
        if (gameManager != null)
        {
            gameManager.OnRoundOver -= ShowResult;
        }
    }

    private void Update()
    {
        if (gameManager == null || !gameManager.IsReady || gameManager.RoundOver)
        {
            return;
        }

        //only the master sees the end game button, and the next master gets it if he leaves
        bool isMaster = gameManager.Runner.IsSharedModeMasterClient;
        if (endGameButton.gameObject.activeSelf != isMaster)
        {
            endGameButton.gameObject.SetActive(isMaster);
        }

        if (!gameManager.RoundStarted)
        {
            if (!showingWaiting)
            {
                showingWaiting = true;
                timerText.text = "Waiting for everyone to pick";
            }
            return;
        }

        //only touch the text when the second changes, not every frame
        int seconds = Mathf.CeilToInt(gameManager.RoundTimeLeft);
        if (seconds != lastShownSeconds)
        {
            lastShownSeconds = seconds;
            showingWaiting = false;
            timerText.text = $"{seconds / 60}:{seconds % 60:00}";
        }
    }

    private void ShowResult()
    {
        endGameButton.gameObject.SetActive(false);
        timerText.text = "0:00";
        resultPanel.SetActive(true);
        resultTitleText.text = gameManager.EndedByMaster ? "Game ended by the master" : "Round over";

        if (gameManager.Winner == PlayerRef.None)
        {
            resultText.text = $"Draw! ({gameManager.WinnerBlocks} blocks each)";
            return;
        }

        string color = ColorUtility.ToHtmlStringRGB(gameManager.GetPlayerColor(gameManager.Winner));
        string winnerName = PlayerInfo.GetNickname(gameManager.Winner);
        resultText.text = $"<color=#{color}>{winnerName}</color> wins with {gameManager.WinnerBlocks} blocks!";
    }

    //close our session and go back to the main menu
    private async void BackToMainMenu()
    {
        mainMenuButton.interactable = false;
        await gameManager.Runner.Shutdown();
        SceneManager.LoadScene(mainMenuSceneIndex);
    }
}
