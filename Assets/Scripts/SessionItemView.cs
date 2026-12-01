using System;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//one row in the room list, shows the room and joins it on click
public class SessionItemView : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text playerCountText;
    [SerializeField] private Button joinButton;

    public void Setup(SessionInfo session, Action<string> onJoin)
    {
        nameText.text = LobbyManager.GetRoomDisplayName(session.Name);
        playerCountText.text = $"{session.PlayerCount}/{session.MaxPlayers}";

        //cant join a closed or full room
        bool canJoin = session.IsOpen && session.PlayerCount < session.MaxPlayers;
        joinButton.interactable = canJoin;
        joinButton.onClick.AddListener(() => onJoin(session.Name));
    }
}
