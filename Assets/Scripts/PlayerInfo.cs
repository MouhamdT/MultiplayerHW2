using System;
using System.Collections.Generic;
using Fusion;

//each player spawns one when joining a room so everyone can see his nickname
public class PlayerInfo : NetworkBehaviour
{
    public static readonly List<PlayerInfo> All = new List<PlayerInfo>();
    public static event Action OnAnyInfoChanged;

    [Networked, OnChangedRender(nameof(InfoChanged))]
    public NetworkString<_16> Nickname { get; set; }

    //in shared mode the state authority is the player who spawned it
    public PlayerRef Owner => Object.StateAuthority;

    public override void Spawned()
    {
        //keep it alive when the master loads the game scene
        Runner.MakeDontDestroyOnLoad(gameObject);
        All.Add(this);
        OnAnyInfoChanged?.Invoke();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        All.Remove(this);
        OnAnyInfoChanged?.Invoke();
    }

    private void InfoChanged()
    {
        OnAnyInfoChanged?.Invoke();
    }

    public static bool IsNicknameTaken(string nickname)
    {
        foreach (PlayerInfo info in All)
        {
            if (string.Equals(info.Nickname.ToString(), nickname, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static string GetNickname(PlayerRef player)
    {
        foreach (PlayerInfo info in All)
        {
            if (info.Owner == player && !string.IsNullOrEmpty(info.Nickname.ToString()))
            {
                return info.Nickname.ToString();
            }
        }
        return $"Player {player.PlayerId}";
    }
}
