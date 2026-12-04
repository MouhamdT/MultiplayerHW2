using System;
using Fusion;
using UnityEngine;

//sends chat messages over the network, to everyone or to one player
public class ChatManager : NetworkBehaviour
{
    [SerializeField] private GameManager gameManager;

    public bool IsReady { get; private set; }

    public event Action OnReady;
    //the bool is true when someone sent us a private message
    public event Action<string, bool> OnMessage;

    public override void Spawned()
    {
        IsReady = true;
        OnReady?.Invoke();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        IsReady = false;
    }

    public void SendToAll(string message)
    {
        RPC_SendToAll(message);
    }

    public void SendPrivate(PlayerRef target, string message)
    {
        RPC_SendPrivate(target, message);

        //only the target gets the rpc, so we show our own copy here
        OnMessage?.Invoke($"<i>[to {PlayerInfo.GetNickname(target)}]</i> {Format(Runner.LocalPlayer, message)}", false);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_SendToAll(string message, RpcInfo info = default)
    {
        OnMessage?.Invoke(Format(GetSender(info), message), false);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_SendPrivate([RpcTarget] PlayerRef target, string message, RpcInfo info = default)
    {
        OnMessage?.Invoke($"<i>[private]</i> {Format(GetSender(info), message)}", true);
    }

    //when we send to ourselves the rpc runs locally and has no real source
    private PlayerRef GetSender(RpcInfo info)
    {
        return info.IsInvokeLocal ? Runner.LocalPlayer : info.Source;
    }

    //the name gets the color of the players character, noparse so nobody can inject rich text tags
    private string Format(PlayerRef sender, string message)
    {
        string color = ColorUtility.ToHtmlStringRGB(gameManager.GetPlayerColor(sender));
        return $"<color=#{color}><b>{PlayerInfo.GetNickname(sender)}</b></color>: <noparse>{message}</noparse>";
    }
}
