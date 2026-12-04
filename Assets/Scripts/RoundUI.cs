using TMPro;
using UnityEngine;

//shows the round timer and who won when the round is over
public class RoundUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultText;

    private int lastShownSeconds = -1;
    private bool showingWaiting;

    private void Awake()
    {
        resultPanel.SetActive(false);
        timerText.text = string.Empty;
        gameManager.OnRoundOver += ShowResult;
    }

    private void OnDestroy()
    {
        gameManager.OnRoundOver -= ShowResult;
    }

    private void Update()
    {
        if (!gameManager.IsReady || gameManager.RoundOver)
        {
            return;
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
        timerText.text = "0:00";
        resultPanel.SetActive(true);

        if (gameManager.Winner == Fusion.PlayerRef.None)
        {
            resultText.text = $"Draw! ({gameManager.WinnerBlocks} blocks each)";
            return;
        }

        string color = ColorUtility.ToHtmlStringRGB(gameManager.GetPlayerColor(gameManager.Winner));
        string winnerName = PlayerInfo.GetNickname(gameManager.Winner);
        resultText.text = $"<color=#{color}>{winnerName}</color> wins with {gameManager.WinnerBlocks} blocks!";
    }
}
