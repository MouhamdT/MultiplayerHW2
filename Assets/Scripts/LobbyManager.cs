using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//shows the lobby scene from the main menu to the game sceene
public class LobbyManager : MonoBehaviour, INetworkRunnerCallbacks
{
    private const int MaxPlayers = 10;

    [Header("Network")]
    [SerializeField] private RunnerReferences runnerPrefab;
    [SerializeField] private int gameSceneBuildIndex = 1;
    [SerializeField] private PlayerInfo playerInfoPrefab;

    [Header("Panels")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject lobbyPanel;
    [SerializeField] private GameObject roomPanel;
    [SerializeField] private TMP_Text statusText;

    [Header("Menu Panel")]
    [SerializeField] private TMP_InputField nicknameInput;
    [SerializeField] private TMP_InputField lobbyNameInput;
    [SerializeField] private Button joinLobbyButton;

    [Header("Lobby Panel")]
    [SerializeField] private TMP_Text lobbyTitleText;
    [SerializeField] private Transform sessionListContent;
    [SerializeField] private SessionItemView sessionItemPrefab;
    [SerializeField] private TMP_InputField roomNameInput;
    [SerializeField] private Button createRoomButton;
    [SerializeField] private Button leaveLobbyButton;

    [Header("Room Panel")]
    [SerializeField] private TMP_Text roomTitleText;
    [SerializeField] private TMP_Text playerListText;
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button leaveRoomButton;

    private RunnerReferences currentRunner;
    private string currentLobbyName;
    private string nickname;
    private readonly List<SessionItemView> sessionItems = new List<SessionItemView>();

    //put the buttons and start on the main menu
    private void Awake()
    {
        joinLobbyButton.onClick.AddListener(OnJoinLobbyClicked);
        createRoomButton.onClick.AddListener(OnCreateRoomClicked);
        leaveLobbyButton.onClick.AddListener(OnLeaveLobbyClicked);
        startGameButton.onClick.AddListener(OnStartGameClicked);
        leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
        PlayerInfo.OnAnyInfoChanged += OnPlayerInfoChanged;

        SetStatus(string.Empty);
        ShowPanel(menuPanel);
    }

    private void OnDestroy()
    {
        PlayerInfo.OnAnyInfoChanged -= OnPlayerInfoChanged;

        //runner lives alonger life than the lobby manager
        if (currentRunner != null)
        {
            currentRunner.Runner.RemoveCallbacks(this);
        }
    }


    private async void OnJoinLobbyClicked()
    {
        nickname = nicknameInput.text.Trim();
        if (string.IsNullOrEmpty(nickname))
        {
            SetStatus("Please enter a nickname");
            return;
        }

        string lobbyName = lobbyNameInput.text.Trim();
        if (string.IsNullOrEmpty(lobbyName))
        {
            SetStatus("Please enter a lobby name.");
            return;
        }

        await JoinLobby(lobbyName);
    }

    //reads the room name and creats or joins that room
    private void OnCreateRoomClicked()
    {
        string roomName = roomNameInput.text.Trim();
        if (string.IsNullOrEmpty(roomName))
        {
            SetStatus("Please enter a room name.");
            return;
        }

        //room names are global in photon so we put the lobby name in front, otherwise the same room name in another lobby joins the same room
        JoinRoom($"{currentLobbyName}/{roomName}");
    }

    private async void OnLeaveLobbyClicked()
    {
        SetBusy(true);
        await ShutdownRunner();
        SetBusy(false);

        ClearSessionList();
        SetStatus(string.Empty);
        ShowPanel(menuPanel);
    }

    private void OnStartGameClicked()
    {
        NetworkRunner runner = currentRunner.Runner;

        //only the master client can start the game so ignore this if we're not the master
        if (!runner.IsSharedModeMasterClient)
        {
            return;
        }

        runner.LoadScene(SceneRef.FromIndex(gameSceneBuildIndex));
    }

    private async void OnLeaveRoomClicked()
    {
        //leaving a room shuts the runner down so we reconnect to the same lobby with a new one
        SetBusy(true);
        await ShutdownRunner();
        await JoinLobby(currentLobbyName);
    }

    //lobby managment
    private async Task JoinLobby(string lobbyName)
    {
        SetBusy(true);
        SetStatus($"Joining lobby '{lobbyName}'...");

        //clear the old list before joining, photon sends the room list right after we join
        ClearSessionList();
        currentRunner = Instantiate(runnerPrefab);
        currentRunner.Runner.AddCallbacks(this);

        StartGameResult result = await currentRunner.Runner.JoinSessionLobby(SessionLobby.Custom, lobbyName);
        SetBusy(false);

        if (!result.Ok)
        {
            await ShutdownRunner();
            ShowPanel(menuPanel);
            SetStatus($"Failed to join lobby: {result.ShutdownReason}");
            return;
        }

        currentLobbyName = lobbyName;
        lobbyTitleText.text = $"Lobby: {lobbyName}";
        roomNameInput.text = string.Empty;
        SetStatus(string.Empty);
        ShowPanel(lobbyPanel);
    }

    //create a room if it doesnt exist otherwise it joins the room
    private async void JoinRoom(string roomName)
    {
        SetBusy(true);
        SetStatus($"Joining room '{GetRoomDisplayName(roomName)}'...");

        StartGameArgs args = new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = roomName,
            PlayerCount = MaxPlayers,
            CustomLobbyName = currentLobbyName,
            SceneManager = currentRunner.SceneManager,
            //tell photon the room starts in this scene, it takes over the scene thats already open
            Scene = SceneRef.FromIndex(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)
        };

        StartGameResult result = await currentRunner.Runner.StartGame(args);

        if (!result.Ok)
        {
            //failed StartGame shuts the runner down so go back to the lobby with a new one
            string error = $"Failed to join room: {result.ShutdownReason}";
            await ShutdownRunner();
            await JoinLobby(currentLobbyName);
            SetStatus(error);
            return;
        }

        //wait a bit until we got the player info of everyone already in the room
        NetworkRunner runner = currentRunner.Runner;
        for (int i = 0; i < 30 && PlayerInfo.All.Count < CountPlayers(runner) - 1; i++)
        {
            await Task.Delay(100);
        }

        if (PlayerInfo.IsNicknameTaken(nickname))
        {
            await ShutdownRunner();
            ShowPanel(menuPanel);
            SetBusy(false);
            SetStatus($"The nickname '{nickname}' is already taken in this room, pick another one");
            return;
        }

        //spawn our player info so everyone sees our nickname
        PlayerInfo info = runner.Spawn(playerInfoPrefab);
        info.Nickname = nickname;

        SetBusy(false);
        SetStatus(string.Empty);
        UpdateRoomPanel();
        ShowPanel(roomPanel);
    }

    private async Task ShutdownRunner()
    {
        if (currentRunner == null)
        {
            return;
        }

        NetworkRunner runner = currentRunner.Runner;
        currentRunner = null;

        //remove callbacks first so OnShutdown doesnt treat this as an unexpected disconnect
        runner.RemoveCallbacks(this);
        await runner.Shutdown();
    }

    //update the room panel with the current players in the room
    private void UpdateRoomPanel()
    {
        NetworkRunner runner = currentRunner.Runner;

        StringBuilder players = new StringBuilder();
        int playerCount = 0;
        foreach (PlayerRef player in runner.ActivePlayers)
        {
            players.Append(PlayerInfo.GetNickname(player));
            if (player == runner.LocalPlayer)
            {
                players.Append(" (You)");
            }
            players.AppendLine();
            playerCount++;
        }

        roomTitleText.text = $"Room: {GetRoomDisplayName(runner.SessionInfo.Name)} ({playerCount}/{MaxPlayers})";
        playerListText.text = players.ToString();
        startGameButton.gameObject.SetActive(runner.IsSharedModeMasterClient);
    }

    private int CountPlayers(NetworkRunner runner)
    {
        int count = 0;
        foreach (PlayerRef player in runner.ActivePlayers)
        {
            count++;
        }
        return count;
    }

    //the real room name is "lobby/room", we only show the room part
    public static string GetRoomDisplayName(string sessionName)
    {
        int slash = sessionName.IndexOf('/');
        return slash >= 0 ? sessionName.Substring(slash + 1) : sessionName;
    }

    private void OnPlayerInfoChanged()
    {
        if (currentRunner != null && roomPanel.activeSelf)
        {
            UpdateRoomPanel();
        }
    }

    private void ClearSessionList()
    {
        foreach (SessionItemView item in sessionItems)
        {
            Destroy(item.gameObject);
        }
        sessionItems.Clear();
    }

    private void ShowPanel(GameObject panel)
    {
        menuPanel.SetActive(panel == menuPanel);
        lobbyPanel.SetActive(panel == lobbyPanel);
        roomPanel.SetActive(panel == roomPanel);
    }

    private void SetBusy(bool busy)
    {
        joinLobbyButton.interactable = !busy;
        createRoomButton.interactable = !busy;
        leaveLobbyButton.interactable = !busy;
        startGameButton.interactable = !busy;
        leaveRoomButton.interactable = !busy;
    }

    private void SetStatus(string message)
    {
        statusText.text = message;
    }


    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
    {
        ClearSessionList();
        foreach (SessionInfo session in sessionList)
        {
            SessionItemView item = Instantiate(sessionItemPrefab, sessionListContent);
            item.Setup(session, JoinRoom);
            sessionItems.Add(item);
        }
    }

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (roomPanel.activeSelf)
        {
            UpdateRoomPanel();
        }
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        //refresh the list, if the master left we might be the new master so the start button shows
        if (roomPanel.activeSelf)
        {
            UpdateRoomPanel();
        }
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        //only reached on unexpected shutdowns, we remove callbacks before shutting down ourselves
        if (currentRunner == null || runner != currentRunner.Runner)
        {
            return;
        }

        currentRunner = null;
        ClearSessionList();
        SetBusy(false);
        ShowPanel(menuPanel);
        SetStatus($"Disconnected: {shutdownReason}");
    }

    //callbacks we dont need in the lobby
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnInput(NetworkRunner runner, NetworkInput input) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    //photon marks this obsolete but the interface still needs it so we hide the warning
#pragma warning disable CS0618
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
}
