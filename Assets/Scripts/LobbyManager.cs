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
    [SerializeField] private Toggle hideRoomToggle;
    [SerializeField] private Button createRoomButton;
    [SerializeField] private Button leaveLobbyButton;

    [Header("Find Match")]
    [SerializeField] private MatchFinder matchFinder;
    [SerializeField] private TMP_Dropdown modeDropdown;
    [SerializeField] private TMP_Dropdown mapDropdown;
    [SerializeField] private Button findMatchButton;
    [SerializeField] private TMP_Text findMatchButtonText;

    [Header("Room Panel")]
    [SerializeField] private TMP_Text roomTitleText;
    [SerializeField] private TMP_Text roomInfoText;
    [SerializeField] private TMP_Text playerListText;
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button leaveRoomButton;

    //static so they survive the game scene and we can go back to the same lobby
    private static string currentLobbyName;
    private static string nickname;

    private RunnerReferences currentRunner;
    private bool isBusy;
    private readonly List<SessionItemView> sessionItems = new List<SessionItemView>();

    //put the buttons and start on the main menu
    private void Awake()
    {
        joinLobbyButton.onClick.AddListener(OnJoinLobbyClicked);
        createRoomButton.onClick.AddListener(OnCreateRoomClicked);
        leaveLobbyButton.onClick.AddListener(OnLeaveLobbyClicked);
        startGameButton.onClick.AddListener(OnStartGameClicked);
        leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
        findMatchButton.onClick.AddListener(OnFindMatchClicked);
        PlayerInfo.OnAnyInfoChanged += OnPlayerInfoChanged;

        matchFinder.OnRoomFound += OnMatchFound;
        matchFinder.OnMapFilterDropped += OnMapFilterDropped;
        matchFinder.OnNothingFound += OnNoMatchFound;

        modeDropdown.ClearOptions();
        modeDropdown.AddOptions(MatchSettings.ModeNames);
        mapDropdown.ClearOptions();
        mapDropdown.AddOptions(MatchSettings.MapNames);

        SetStatus(string.Empty);
        ShowPanel(menuPanel);
    }

    //after a match we already have a lobby so join it again
    private async void Start()
    {
        if (string.IsNullOrEmpty(currentLobbyName))
        {
            return;
        }

        nicknameInput.text = nickname;
        lobbyNameInput.text = currentLobbyName;
        await JoinLobby(currentLobbyName);
    }

    //the editor keeps static values between plays so clear them
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSavedLobby()
    {
        currentLobbyName = null;
        nickname = null;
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

        //room names are global in photon so we add the lobby name in front
        JoinRoom($"{currentLobbyName}/{roomName}", !hideRoomToggle.isOn);
    }

    //same button starts and cancels the search
    private void OnFindMatchClicked()
    {
        if (matchFinder.IsSearching)
        {
            matchFinder.StopSearch();
            SetStatus(string.Empty);
        }
        else
        {
            SetStatus($"Searching for {modeDropdown.captionText.text} on {mapDropdown.captionText.text}...");
            matchFinder.StartSearch((MatchMode)modeDropdown.value, (MatchMap)mapDropdown.value);
        }
        RefreshButtons();
    }

    private void OnMatchFound(string roomName)
    {
        JoinRoom(roomName, true);
    }

    private void OnMapFilterDropped()
    {
        SetStatus($"No room on {mapDropdown.captionText.text}, searching for {modeDropdown.captionText.text} on any map...");
    }

    //nobody is waiting so open a room that others can find
    private void OnNoMatchFound()
    {
        JoinRoom($"{currentLobbyName}/{nickname} {UnityEngine.Random.Range(100, 1000)}", true);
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

        //close the room first so nobody can join in the middle of the game
        runner.SessionInfo.IsOpen = false;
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

        //clear before joining because photon sends the list right after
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
    private async void JoinRoom(string roomName, bool isVisible)
    {
        matchFinder.StopSearch();
        SetBusy(true);
        SetStatus($"Joining room '{GetRoomDisplayName(roomName)}'...");

        StartGameArgs args = new StartGameArgs
        {
            GameMode = GameMode.Shared,
            SessionName = roomName,
            PlayerCount = MaxPlayers,
            CustomLobbyName = currentLobbyName,
            //these two only matter when we create the room, hidden rooms are joined by typing the name
            IsVisible = isVisible,
            SessionProperties = MatchSettings.CreateProperties((MatchMode)modeDropdown.value, (MatchMap)mapDropdown.value),
            SceneManager = currentRunner.SceneManager,
            //the room starts in this scene so photon doesnt warn
            Scene = SceneRef.FromIndex(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex)
        };

        StartGameResult result = await currentRunner.Runner.StartGame(args);

        if (!result.Ok)
        {
            //failed StartGame shuts the runner down so go back to the lobby with a new one
            string error = GetJoinError(result.ShutdownReason);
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

    private string GetJoinError(ShutdownReason reason)
    {
        switch (reason)
        {
            case ShutdownReason.GameClosed:
                return "The game in this room already started";
            case ShutdownReason.GameIsFull:
                return "This room is full";
            default:
                return $"Failed to join room: {reason}";
        }
    }

    private async Task ShutdownRunner()
    {
        matchFinder.Clear();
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
        roomInfoText.text = MatchSettings.GetDescription(runner.SessionInfo);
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

    //real name is lobby/room so we only show the room part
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
        isBusy = busy;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        bool isSearching = matchFinder.IsSearching;

        joinLobbyButton.interactable = !isBusy;
        leaveLobbyButton.interactable = !isBusy;
        startGameButton.interactable = !isBusy;
        leaveRoomButton.interactable = !isBusy;
        findMatchButton.interactable = !isBusy;
        findMatchButtonText.text = isSearching ? "Cancel" : "Find Match";

        //cant change the filters in the middle of a search
        createRoomButton.interactable = !isBusy && !isSearching;
        modeDropdown.interactable = !isBusy && !isSearching;
        mapDropdown.interactable = !isBusy && !isSearching;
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
            item.Setup(session, roomName => JoinRoom(roomName, true));
            sessionItems.Add(item);
        }
        matchFinder.SetSessions(sessionList);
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
        //if the master left we might be the new master so update the start button too
        if (roomPanel.activeSelf)
        {
            UpdateRoomPanel();
        }
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
    {
        //only on unexpected shutdowns because we remove callbacks before our own shutdown
        if (currentRunner == null || runner != currentRunner.Runner)
        {
            return;
        }

        currentRunner = null;
        matchFinder.Clear();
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
