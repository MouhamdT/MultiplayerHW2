using System;
using Fusion;
using UnityEngine;

//lives in the game scene, the master client owns it and decides who gets which character
public class GameManager : NetworkBehaviour, IPlayerLeft, IStateAuthorityChanged
{
    public const int CharacterCount = 10;

    [SerializeField] private PlayerCharacter characterPrefab;
    [SerializeField] private Transform[] spawnPoints;

    //which player took each character, PlayerRef.None means its free
    [Networked, Capacity(CharacterCount), OnChangedRender(nameof(TakenChanged))]
    public NetworkArray<PlayerRef> TakenBy => default;

    public bool IsReady { get; private set; }

    public event Action OnTakenChanged;
    public event Action<int> OnCharacterApproved;
    public event Action<int> OnCharacterDenied;

    public override void Spawned()
    {
        IsReady = true;
        OnTakenChanged?.Invoke();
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
