using Microsoft.AspNetCore.SignalR;
using X32Mixer.Server.Session;

namespace X32Mixer.Server.Hubs;

/// <summary>
/// SignalR hub at /hubs/mixer for multi-client real-time mixer control and metering.
/// </summary>
public sealed class MixerHub : Hub
{
    private readonly MixerSessionManager _sessionManager;

    public MixerHub(MixerSessionManager sessionManager)
    {
        _sessionManager = sessionManager;
    }

    public override async Task OnConnectedAsync()
    {
        _sessionManager.OnClientConnected();
        await Clients.Caller.SendAsync("StateSnapshot", _sessionManager.GetSnapshot()).ConfigureAwait(false);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _sessionManager.OnClientDisconnected();
        return base.OnDisconnectedAsync(exception);
    }

    public Task SetChannelFader(int ch, float value) =>
        _sessionManager.SetChannelFaderAsync(ch, value, Context.ConnectionAborted);

    public Task SetChannelPan(int ch, float value) =>
        _sessionManager.SetChannelPanAsync(ch, value, Context.ConnectionAborted);

    public Task SetChannelMute(int ch, bool muted) =>
        _sessionManager.SetChannelMuteAsync(ch, muted, Context.ConnectionAborted);

    public Task SetChannelSolo(int ch, bool solo) =>
        _sessionManager.SetChannelSoloAsync(ch, solo, Context.ConnectionAborted);

    public Task SetChannelName(int ch, string name) =>
        _sessionManager.SetChannelNameAsync(ch, name, Context.ConnectionAborted);

    public Task SetMasterFader(float value) =>
        _sessionManager.SetMasterFaderAsync(value, Context.ConnectionAborted);

    public Task SetMasterMute(bool muted) =>
        _sessionManager.SetMasterMuteAsync(muted, Context.ConnectionAborted);

    public Task ClearSolo() =>
        _sessionManager.ClearSoloAsync(Context.ConnectionAborted);
}
