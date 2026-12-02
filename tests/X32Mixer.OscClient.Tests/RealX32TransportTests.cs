using X32Mixer.Protocol.Domain;
using X32Mixer.Protocol.Osc;

namespace X32Mixer.OscClient.Tests;

public sealed class RealX32TransportTests
{
    [Fact]
    public async Task CA1_ConnectAsync_CompletesHandshakeLoadsNodesAndSubscribes()
    {
        await using var server = new FakeX32UdpServer();
        var options = new X32TransportOptions
        {
            NodeRequestInterval = TimeSpan.FromMilliseconds(1)
        };
        await using var transport = new RealX32Transport(options);

        await transport.ConnectAsync("127.0.0.1", server.Port);

        Assert.Equal(ConnectionStatus.Connected, transport.CurrentSession.Status);
        Assert.Equal("X32", transport.CurrentSession.ConsoleModel);
        Assert.Equal("4.06", transport.CurrentSession.FirmwareVersion);

        List<ReceivedOscMessage> messages = server.ReceivedMessages.ToList();
        Assert.Contains(messages, m => m.Address == "/info");
        Assert.Contains(messages, m => m.Address == "/xremote");

        int nodeCount = messages.Count(m => m.Address == "/node");
        Assert.True(nodeCount >= 66, $"Expected at least 66 /node queries (32 ch * 2 + master * 2), got {nodeCount}");

        List<string> meterSubs = messages
            .Where(m => m.Address == "/meters")
            .Select(m =>
            {
                OscPacketCodec.TryRead(m.RawPacket, out OscPacketReader reader);
                reader.TryGetString(0, out string arg);
                return arg;
            })
            .ToList();

        Assert.Contains("/meters/1", meterSubs);
        Assert.Contains("/meters/2", meterSubs);
    }

    [Fact]
    public async Task CA2_ConnectAsync_WhenNoResponse_RetriesTwiceAndThrowsFriendlyMessage()
    {
        await using var server = new FakeX32UdpServer { RespondToInfo = false };
        var options = new X32TransportOptions
        {
            HandshakeTimeout = TimeSpan.FromMilliseconds(100),
            HandshakeMaxAttempts = 2
        };
        await using var transport = new RealX32Transport(options);

        TimeoutException ex = await Assert.ThrowsAsync<TimeoutException>(
            () => transport.ConnectAsync("127.0.0.1", server.Port));

        Assert.Equal($"Console não respondeu em 127.0.0.1:{server.Port}", ex.Message);
        Assert.Equal(ConnectionStatus.Error, transport.CurrentSession.Status);
        Assert.Equal(2, server.ReceivedMessages.Count(m => m.Address == "/info"));
    }

    [Fact]
    public async Task CA3_ChannelDeltasAndSetMute_WorkBidirectionally()
    {
        await using var server = new FakeX32UdpServer();
        var options = new X32TransportOptions
        {
            NodeRequestInterval = TimeSpan.Zero
        };
        await using var transport = new RealX32Transport(options);
        await transport.ConnectAsync("127.0.0.1", server.Port);

        var ch5Updated = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.ChannelChanged += ch =>
        {
            if (ch.Index == 5 && ch.Muted && Math.Abs(ch.FaderDb - 0.0f) < 0.05f)
            {
                ch5Updated.TrySetResult(ch);
            }
        };

        await server.SendFloatAsync("/ch/05/mix/fader", 0.75f);
        await server.SendIntAsync("/ch/05/mix/on", 0);

        ChannelStripState state = await ch5Updated.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(5, state.Index);
        Assert.Equal(0.0f, state.FaderDb, precision: 1);
        Assert.True(state.Muted);

        await transport.SetChannelMuteAsync(5, false);

        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        ReceivedOscMessage? muteOffMsg = null;
        while (DateTime.UtcNow < deadline)
        {
            muteOffMsg = server.ReceivedMessages.FirstOrDefault(m => m.Address == "/ch/05/mix/on");
            if (muteOffMsg is not null)
            {
                break;
            }
            await Task.Delay(10);
        }

        Assert.NotNull(muteOffMsg);
        Assert.True(OscPacketCodec.TryRead(muteOffMsg.RawPacket, out OscPacketReader reader));
        Assert.True(reader.TryGetInt32(0, out int onValue));
        Assert.Equal(1, onValue);
    }

    [Fact]
    public async Task CA4_MetersBlobs_EmitMeterFrameWithChannelsAndMainLR()
    {
        await using var server = new FakeX32UdpServer();
        var options = new X32TransportOptions
        {
            NodeRequestInterval = TimeSpan.Zero
        };
        await using var transport = new RealX32Transport(options);
        await transport.ConnectAsync("127.0.0.1", server.Port);

        var frameTcs = new TaskCompletionSource<MeterFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.MeterFrameReceived += frame =>
        {
            if (frame.MainLeft > 0f && frame.Channels[0] > 0f)
            {
                frameTcs.TrySetResult(frame);
            }
        };

        float[] chLevels = new float[32];
        chLevels[0] = 0.42f;
        chLevels[31] = 0.84f;

        await server.SendMeters1Async(chLevels);
        await server.SendMeters2Async(0.65f, 0.70f);

        MeterFrame frame = await frameTcs.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(32, frame.Channels.Length);
        Assert.Equal(0.42f, frame.Channels[0], precision: 3);
        Assert.Equal(0.84f, frame.Channels[31], precision: 3);
        Assert.Equal(0.65f, frame.MainLeft, precision: 3);
        Assert.Equal(0.70f, frame.MainRight, precision: 3);
    }

    [Fact]
    public async Task CA5_InactivityTimeout_TransitionsToReconnectingAndRecovers()
    {
        await using var server = new FakeX32UdpServer();
        var options = new X32TransportOptions
        {
            NodeRequestInterval = TimeSpan.Zero,
            HandshakeTimeout = TimeSpan.FromMilliseconds(80),
            HandshakeMaxAttempts = 1,
            InactivityTimeout = TimeSpan.FromMilliseconds(200),
            KeepAliveInterval = TimeSpan.FromSeconds(30),
            ReconnectInterval = TimeSpan.FromMilliseconds(100),
            WatchdogPollInterval = TimeSpan.FromMilliseconds(50)
        };
        await using var transport = new RealX32Transport(options);

        var reconnectingTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reconnectedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool sawReconnecting = false;

        transport.SessionChanged += s =>
        {
            if (s.Status == ConnectionStatus.Connecting && s.ErrorMessage == "Reconnecting")
            {
                sawReconnecting = true;
                reconnectingTcs.TrySetResult();
            }
            else if (sawReconnecting && s.Status == ConnectionStatus.Connected)
            {
                reconnectedTcs.TrySetResult();
            }
        };

        await transport.ConnectAsync("127.0.0.1", server.Port);

        server.RespondToInfo = false;
        await reconnectingTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));

        server.RespondToInfo = true;
        await reconnectedTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(ConnectionStatus.Connected, transport.CurrentSession.Status);
    }
}
