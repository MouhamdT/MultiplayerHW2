using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//the panel where each player picks one of the 10 characters
public class CharacterSelectUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameObject panel;
    [SerializeField] private Button[] characterButtons;
    [SerializeField] private TMP_Text[] characterLabels;
    [SerializeField] private TMP_Text statusText;

    private bool waitingForAnswer;

    private void Awake()
    {
        for (int i = 0; i < characterButtons.Length; i++)
        {
            int index = i; //copy for the lambda so each button keeps its own number
            characterButtons[i].onClick.AddListener(() => OnCharacterClicked(index));
            characterButtons[i].image.color = PlayerCharacter.Colors[i];
        }

        gameManager.OnTakenChanged += Refresh;
        gameManager.OnCharacterApproved += OnApproved;
        gameManager.OnCharacterDenied += OnDenied;
        PlayerInfo.OnAnyInfoChanged += Refresh;

        statusText.text = "Pick your character";
        Refresh();
    }

    private void OnDestroy()
    {
        PlayerInfo.OnAnyInfoChanged -= Refresh;

        //photon destroys the game manager first when the session closes
        if (gameManager != null)
        {
            gameManager.OnTakenChanged -= Refresh;
            gameManager.OnCharacterApproved -= OnApproved;
            gameManager.OnCharacterDenied -= OnDenied;
        }
    }

    private void OnCharacterClicked(int index)
    {
        waitingForAnswer = true;
        statusText.text = "Asking the master...";
        Refresh();
        gameManager.RequestCharacter(index);
    }

    private void OnApproved(int index)
    {
        waitingForAnswer = false;
        panel.SetActive(false);
    }

    private void OnDenied(int index)
    {
        waitingForAnswer = false;
        statusText.text = $"Character {index + 1} is taken, pick another one";
        Refresh();
    }

    //taken characters show the owners name and cant be clicked
    private void Refresh()
    {
        for (int i = 0; i < characterButtons.Length; i++)
        {
            PlayerRef owner = gameManager.IsReady ? gameManager.TakenBy[i] : PlayerRef.None;
            bool isTaken = owner != PlayerRef.None;

            characterButtons[i].interactable = gameManager.IsReady && !isTaken && !waitingForAnswer;
            characterLabels[i].text = isTaken ? PlayerInfo.GetNickname(owner) : $"{i + 1}";
        }
    }
}
