using System;
using Fusion;
using UnityEngine;

//the master owns it and decides who gets which character
public class GameManager : NetworkBehaviour, IPlayerLeft, IStateAuthorityChanged
{
    public const int CharacterCount = 10;

    [SerializeField] private PlayerCharacter characterPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private float roundLength = 60f;
    //same order as MatchMap
    [SerializeField] private GameObject[] maps;

    //who took each character and PlayerRef.None means free
    [Networked, Capacity(CharacterCount), OnChangedRender(nameof(TakenChanged))]
    public NetworkArray<PlayerRef> TakenBy => default;

    //round state that only the master changes
    [Networked] public NetworkBool RoundStarted { get; set; }
    [Networked] public TickTimer RoundTimer { get; set; }
    [Networked] public PlayerRef Winner { get; set; }
    [Networked] public int WinnerBlocks { get; set; }
    [Networked] public NetworkBool EndedByMaster { get; set; }

    [Networked, OnChangedRender(nameof(RoundOverChanged))]
    public NetworkBool RoundOver { get; set; }

    //prefabs cant reference the scene so the ships use this
    public static GameManager Instance { get; private set; }

    public bool IsReady { get; private set; }
    public float RoundTimeLeft => RoundTimer.RemainingTime(Runner) ?? 0f;

    public event Action OnTakenChanged;
    public event Action OnRoundOver;
    public event Action<int> OnCharacterApproved;
    public event Action<int> OnCharacterDenied;

    public override void Spawned()
    {
        Instance = this;
        IsReady = true;
        ShowMap();
        OnTakenChanged?.Invoke();
    }

    //everyone reads the same map from the room so there is nothing to sync
    private void ShowMap()
    {
        int pickedMap = (int)MatchSettings.GetMap(Runner.SessionInfo);
        for (int i = 0; i < maps.Length; i++)
        {
            maps[i].SetActive(i == pickedMap);
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        //session is closing so the ui stops reading from us
        IsReady = false;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    //master runs the round and starts it when everyone picked
    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || RoundOver)
        {
            return;
        }

        if (!RoundStarted)
        {
            if (EveryoneHasCharacter())
            {
                RoundStarted = true;
                RoundTimer = TickTimer.CreateFromSeconds(Runner, roundLength);
            }
            return;
        }

        if (RoundTimer.Expired(Runner))
        {
            EndRound();
        }
    }

    //only for the master so everyone gets the end menu
    public void EndGameByMaster()
    {
        if (!HasStateAuthority || RoundOver)
        {
            return;
        }

        EndedByMaster = true;
        EndRound();
    }

    //most drones left wins and a shared top score is a draw
    private void EndRound()
    {
        PlayerRef bestPlayer = PlayerRef.None;
        int bestCount = -1;
        bool isDraw = false;

        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            int count = Block.CountOwnedBy(player);
            if (count > bestCount)
            {
                bestPlayer = player;
                bestCount = count;
                isDraw = false;
            }
            else if (count == bestCount)
            {
                isDraw = true;
            }
        }

        Winner = isDraw ? PlayerRef.None : bestPlayer;
        WinnerBlocks = bestCount;
        RoundOver = true;
    }

    private bool EveryoneHasCharacter()
    {
        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            if (!HasCharacter(player))
            {
                return false;
            }
        }
        return true;
    }

    private void RoundOverChanged()
    {
        if (RoundOver)
        {
            OnRoundOver?.Invoke();
        }
    }

    public void RequestCharacter(int index)
    {
        RPC_RequestCharacter(index);
    }

    public bool HasCharacter(PlayerRef player)
    {
        for (int i = 0; i < CharacterCount; i++)
        {
            if (TakenBy[i] == player)
            {
                return true;
            }
        }
        return false;
    }

    //white if he didnt pick a character yet
    public Color GetPlayerColor(PlayerRef player)
    {
        if (IsReady)
        {
            for (int i = 0; i < CharacterCount; i++)
            {
                if (TakenBy[i] == player)
                {
                    return PlayerCharacter.Colors[i];
                }
            }
        }
        return Color.white;
    }

    //step 1: a player asks the master for a character
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestCharacter(int index, RpcInfo info = default)
    {
        //when the master asks for itself the rpc runs locally and has no real source
        PlayerRef player = info.IsInvokeLocal ? Runner.LocalPlayer : info.Source;

        bool isFree = index >= 0 && index < CharacterCount && TakenBy[index] == PlayerRef.None;
        if (!isFree || HasCharacter(player))
        {
            RPC_CharacterDenied(player, index);
            return;
        }

        TakenBy.Set(index, player);
        Transform point = spawnPoints[index];
        RPC_CharacterApproved(player, index, point.position, point.rotation);
    }

    //step 2: the master tells only that player where to spawn
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_CharacterApproved([RpcTarget] PlayerRef player, int index, Vector3 position, Quaternion rotation)
    {
        PlayerCharacter character = Runner.Spawn(characterPrefab, position, rotation);
        character.CharacterIndex = index;
        OnCharacterApproved?.Invoke(index);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_CharacterDenied([RpcTarget] PlayerRef player, int index)
    {
        OnCharacterDenied?.Invoke(index);
    }

    public void PlayerLeft(PlayerRef player)
    {
        ReleaseMissingPlayers();
    }

    //if the master left we are the new master so clean up after him
    public void StateAuthorityChanged()
    {
        ReleaseMissingPlayers();
    }

    //free the characters of players that left so others can pick them
    private void ReleaseMissingPlayers()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        for (int i = 0; i < CharacterCount; i++)
        {
            PlayerRef owner = TakenBy[i];
            if (owner != PlayerRef.None && !IsInRoom(owner))
            {
                TakenBy.Set(i, PlayerRef.None);
            }
        }
    }

    private bool IsInRoom(PlayerRef player)
    {
        foreach (PlayerRef activePlayer in Runner.ActivePlayers)
        {
            if (activePlayer == player)
            {
                return true;
            }
        }
        return false;
    }

    private void TakenChanged()
    {
        OnTakenChanged?.Invoke();
    }
}
