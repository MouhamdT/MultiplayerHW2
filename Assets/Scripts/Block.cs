using System.Collections.Generic;
using Fusion;
using UnityEngine;

//drone that a player places, only other players can destroy it
public class Block : NetworkBehaviour
{
    //projectiles look through this list instead of using physics and GetComponent
    public static readonly List<Block> All = new List<Block>();

    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private SpriteRenderer ring;
    [SerializeField] private Sprite[] droneSprites;

    //character index of the owner for the color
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

    //only the owner can despawn it so we ask him with an rpc
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Destroy()
    {
        Runner.Despawn(Object);
    }

    private void ColorChanged()
    {
        ring.color = PlayerCharacter.Colors[Mathf.Clamp(ColorIndex, 0, PlayerCharacter.Colors.Length - 1)];
        visual.sprite = droneSprites[ColorIndex % droneSprites.Length];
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
