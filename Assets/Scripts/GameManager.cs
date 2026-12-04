using System;
using Fusion;
using UnityEngine;

//lives in the game scene, the master client owns it and decides who gets which character
public class GameManager : NetworkBehaviour, IPlayerLeft, IStateAuthorityChanged
{
    public const int CharacterCount = 10;

    [SerializeField] private PlayerCharacter characterPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private float roundLength = 60f;

    //which player took each character, PlayerRef.None means its free
    [Networked, Capacity(CharacterCount), OnChangedRender(nameof(TakenChanged))]
    public NetworkArray<PlayerRef> TakenBy => default;

    //round state, only the master changes these and everyone reads them
    [Networked] public NetworkBool RoundStarted { get; set; }
    [Networked] public TickTimer RoundTimer { get; set; }
    [Networked] public PlayerRef Winner { get; set; }
    [Networked] public int WinnerBlocks { get; set; }
    [Networked] public NetworkBool EndedByMaster { get; set; }

    [Networked, OnChangedRender(nameof(RoundOverChanged))]
    public NetworkBool RoundOver { get; set; }

    //the characters are prefabs so they cant reference the scene, they reach the game manager through this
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
        OnTakenChanged?.Invoke();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        //the session is closing, the ui should stop reading from us
        IsReady = false;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    //the master runs the round, it starts when everyone picked a character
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

    //only the master can end the game early, it ends the round so everyone gets the end menu
    public void EndGameByMaster()
    {
        if (!HasStateAuthority || RoundOver)
        {
            return;
        }

        EndedByMaster = true;
        EndRound();
    }

    //the player with the most blocks left wins, if the top score is shared its a draw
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

    //each character has its own color so the color is unique per player, white if he didnt pick yet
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

    //if the master left we are the new master, so clean up after him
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
