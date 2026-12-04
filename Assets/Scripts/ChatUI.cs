using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//the chat box, shows the messages and lets the player pick who to send to
public class ChatUI : MonoBehaviour
{
    private const int MaxLines = 30;

    //the character checks this so wasd doesnt move it while we type
    public static bool IsTyping { get; private set; }

    [SerializeField] private ChatManager chatManager;
    [SerializeField] private TMP_InputField messageInput;
    [SerializeField] private Button sendButton;
    [SerializeField] private TMP_Dropdown targetDropdown;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform messageContent;
    [SerializeField] private TMP_Text messageLinePrefab;

    [Header("Private Message Popup")]
    [SerializeField] private GameObject privatePopup;
    [SerializeField] private TMP_Text privatePopupText;
    [SerializeField] private float popupTime = 4f;

    //same order as the dropdown options, the first one is everyone
    private readonly List<PlayerRef> targets = new List<PlayerRef>();
    private readonly Queue<TMP_Text> lines = new Queue<TMP_Text>();
    private float popupTimer;

    private void Awake()
    {
        sendButton.onClick.AddListener(Send);
        messageInput.onSubmit.AddListener(text => Send());
        messageInput.onSelect.AddListener(text => IsTyping = true);
        messageInput.onDeselect.AddListener(text => IsTyping = false);

        chatManager.OnReady += RefreshTargets;
        chatManager.OnMessage += AddLine;
        PlayerInfo.OnAnyInfoChanged += RefreshTargets;

        privatePopup.SetActive(false);
        RefreshTargets();
    }

    private void OnDestroy()
    {
        PlayerInfo.OnAnyInfoChanged -= RefreshTargets;
        IsTyping = false;

        //photon destroys the chat manager first when the session closes
        if (chatManager != null)
        {
            chatManager.OnReady -= RefreshTargets;
            chatManager.OnMessage -= AddLine;
        }
    }

    private void Update()
    {
        if (popupTimer > 0f)
        {
            popupTimer -= Time.deltaTime;
            if (popupTimer <= 0f)
            {
                privatePopup.SetActive(false);
            }
        }
    }

    private void Send()
    {
        string message = messageInput.text.Trim();
        if (string.IsNullOrEmpty(message) || !chatManager.IsReady)
        {
            return;
        }

        int choice = targetDropdown.value;
        if (choice <= 0 || choice >= targets.Count)
        {
            chatManager.SendToAll(message);
        }
        else
        {
            chatManager.SendPrivate(targets[choice], message);
        }

        messageInput.text = string.Empty;
        messageInput.ActivateInputField();
    }

    private void AddLine(string line, bool isPrivate)
    {
        TMP_Text newLine = Instantiate(messageLinePrefab, messageContent);
        newLine.text = line;
        lines.Enqueue(newLine);

        //remove old lines so the chat doesnt grow forever
        if (lines.Count > MaxLines)
        {
            Destroy(lines.Dequeue().gameObject);
        }

        //jump to the newest message
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;

        if (isPrivate)
        {
            privatePopupText.text = line;
            privatePopup.SetActive(true);
            popupTimer = popupTime;
        }
    }

    //rebuild the dropdown with everyone in the room except us
    private void RefreshTargets()
    {
        PlayerRef selected = targetDropdown.value > 0 && targetDropdown.value < targets.Count ? targets[targetDropdown.value] : PlayerRef.None;

        targets.Clear();
        List<string> options = new List<string>();
        targets.Add(PlayerRef.None);
        options.Add("Everyone");

        if (chatManager.IsReady)
        {
            NetworkRunner runner = chatManager.Runner;
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (player != runner.LocalPlayer)
                {
                    targets.Add(player);
                    options.Add(PlayerInfo.GetNickname(player));
                }
            }
        }

        targetDropdown.ClearOptions();
        targetDropdown.AddOptions(options);

        //keep the same player selected if he is still here
        int index = targets.IndexOf(selected);
        targetDropdown.SetValueWithoutNotify(index > 0 ? index : 0);
    }
}
