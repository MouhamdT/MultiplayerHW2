using System;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//one row in the room list
public class SessionItemView : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private TMP_Text playerCountText;
    [SerializeField] private Button joinButton;
    [SerializeField] private TMP_Text joinButtonText;

    public void Setup(SessionInfo session, Action<string> onJoin)
    {
        nameText.text = LobbyManager.GetRoomDisplayName(session.Name);
        infoText.text = MatchSettings.GetDescription(session);
        playerCountText.text = $"{session.PlayerCount}/{session.MaxPlayers}";

        //the room closes when the game starts so closed means started
        bool isFull = session.PlayerCount >= session.MaxPlayers;
        joinButton.interactable = session.IsOpen && !isFull;

        if (!session.IsOpen)
        {
            joinButtonText.text = "Started";
        }
        else if (isFull)
        {
            joinButtonText.text = "Full";
        }
        else
        {
            joinButtonText.text = "Join";
        }

        joinButton.onClick.AddListener(() => onJoin(session.Name));
    }
}
