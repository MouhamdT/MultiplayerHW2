using System.Collections.Generic;
using Fusion;
using UnityEngine;

//a block a player placed, it gets the owners color and only other players can destroy it
public class Block : NetworkBehaviour
{
    //projectiles look through this list instead of using physics and GetComponent
    public static readonly List<Block> All = new List<Block>();

    [SerializeField] private SpriteRenderer visual;

    //the character index of the owner, so the block gets the same color
    [Networked, OnChangedRender(nameof(ColorChanged))]
    public int ColorIndex { get; set; }

    //in shared mode the state authority is the player who placed it
    public PlayerRef Owner => Object.StateAuthority;

    public override void Spawned()
    {
        All.Add(this);
        ColorChanged();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        All.Remove(this);
    }

    public void RequestDestroy()
    {
        RPC_Destroy();
    }

    //only the owner of an object can despawn it, so we ask him to do it
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Destroy()
    {
        Runner.Despawn(Object);
    }

    private void ColorChanged()
    {
        visual.color = PlayerCharacter.Colors[Mathf.Clamp(ColorIndex, 0, PlayerCharacter.Colors.Length - 1)];
    }

    public static int CountOwnedBy(PlayerRef player)
    {
        int count = 0;
        foreach (Block block in All)
        {
            if (block.Owner == player)
            {
                count++;
            }
        }
        return count;
    }

    //used so players cant stack blocks on top of each other
    public static bool IsSpotFree(Vector3 position, float minDistance)
    {
        foreach (Block block in All)
        {
            if (Vector2.Distance(block.transform.position, position) < minDistance)
            {
                return false;
            }
        }
        return true;
    }
}
