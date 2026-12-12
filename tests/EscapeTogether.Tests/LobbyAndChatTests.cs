using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;
using EscapeTogether.Tests.TestHelpers;

namespace EscapeTogether.Tests;

public sealed class LobbyAndChatTests
{
    private static async Task<TcpTestClient> RegisterAndLoginAsync(TestServerHost host, string username)
    {
        TcpTestClient client = await host.ConnectClientAsync();
        RegisterResponse reg = await client.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest,
            new RegisterRequest { Username = username, Password = "Password123" });
        Assert.True(reg.Success);

        LoginResponse login = await client.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = username, Password = "Password123" });
        Assert.True(login.Success);
        return client;
    }

    [Fact]
    public async Task LobbyFlow_FullRoomRejection_ReadyAndStartConditions_AndCleanup()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient p1 = await RegisterAndLoginAsync(host, "alpha_owner");
        await using TcpTestClient p2 = await RegisterAndLoginAsync(host, "beta_guest");
        await using TcpTestClient p3 = await RegisterAndLoginAsync(host, "gamma_extra");

        // Invalid room code rejected
        JoinRoomResponse badJoin = await p2.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
            MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = "ZZZZZZ" });
        Assert.False(badJoin.Success);

        // Create room
        CreateRoomResponse created = await p1.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(
            MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        Assert.True(created.Success);
        string code = created.Room!.RoomCode;
        Assert.Equal(ProtocolConstants.RoomCodeLength, code.Length);

        // Cannot start with only 1 player
        StartGameResponse startTooEarly = await p1.SendRequestAsync<StartGameRequest, StartGameResponse>(
            MessageTypes.StartGameRequest, new StartGameRequest());
        Assert.False(startTooEarly.Success);

        // Second player joins
        JoinRoomResponse joined = await p2.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
            MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });
        Assert.True(joined.Success);
        Assert.Equal(2, joined.Room!.Players.Count);

        // Third player rejected because room is full
        JoinRoomResponse fullJoin = await p3.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
            MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });
        Assert.False(fullJoin.Success);

        // Cannot start until BOTH players are ready
        SetReadyResponse r1 = await p1.SendRequestAsync<SetReadyRequest, SetReadyResponse>(
            MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
        Assert.True(r1.Success);
        Assert.False(r1.Room!.CanStart);

        StartGameResponse startHalfReady = await p1.SendRequestAsync<StartGameRequest, StartGameResponse>(
            MessageTypes.StartGameRequest, new StartGameRequest());
        Assert.False(startHalfReady.Success);

        // Both ready, but non-owner cannot start
        SetReadyResponse r2 = await p2.SendRequestAsync<SetReadyRequest, SetReadyResponse>(
            MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
        Assert.True(r2.Success);
        Assert.True(r2.Room!.CanStart);

        StartGameResponse nonOwnerStart = await p2.SendRequestAsync<StartGameRequest, StartGameResponse>(
            MessageTypes.StartGameRequest, new StartGameRequest());
        Assert.False(nonOwnerStart.Success);

        // Leave cleans up abandoned room completely
        await p2.SendRequestAsync<LeaveRoomRequest, LeaveRoomResponse>(MessageTypes.LeaveRoomRequest, new LeaveRoomRequest());
        await p1.SendRequestAsync<LeaveRoomRequest, LeaveRoomResponse>(MessageTypes.LeaveRoomRequest, new LeaveRoomRequest());
        Assert.Equal(0, host.Server.ActiveRoomCount);
    }

    [Fact]
    public async Task SimultaneousJoinAttempts_ExactlyOneSecondPlayerSucceeds()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient owner = await RegisterAndLoginAsync(host, "race_owner");

        CreateRoomResponse created = await owner.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(
            MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        string code = created.Room!.RoomCode;

        var contenders = new List<TcpTestClient>();
        for (int i = 0; i < 5; i++)
        {
            contenders.Add(await RegisterAndLoginAsync(host, $"race_guest_{i}"));
        }

        try
        {
            Task<JoinRoomResponse>[] joinTasks = contenders
                .Select(c => c.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
                    MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code }))
                .ToArray();

            JoinRoomResponse[] results = await Task.WhenAll(joinTasks);
            Assert.Equal(1, results.Count(r => r.Success));
            Assert.Equal(4, results.Count(r => !r.Success));
        }
        finally
        {
            foreach (TcpTestClient c in contenders) await c.DisposeAsync();
        }
    }

    [Fact]
    public async Task MultipleIndependentRooms_ChatIsStrictlyScopedToOwnRoom()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient a1 = await RegisterAndLoginAsync(host, "roomA_p1");
        await using TcpTestClient a2 = await RegisterAndLoginAsync(host, "roomA_p2");
        await using TcpTestClient b1 = await RegisterAndLoginAsync(host, "roomB_p1");

        CreateRoomResponse roomA = await a1.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        await a2.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = roomA.Room!.RoomCode });

        CreateRoomResponse roomB = await b1.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        Assert.NotEqual(roomA.Room!.RoomCode, roomB.Room!.RoomCode);
        Assert.Equal(2, host.Server.ActiveRoomCount);

        // Empty chat rejected
        SendChatResponse emptyChat = await a1.SendRequestAsync<SendChatRequest, SendChatResponse>(
            MessageTypes.SendChatRequest, new SendChatRequest { Text = "   " });
        Assert.False(emptyChat.Success);

        // Room A chat received by a2, NEVER leaked to b1
        SendChatResponse sent = await a1.SendRequestAsync<SendChatRequest, SendChatResponse>(
            MessageTypes.SendChatRequest, new SendChatRequest { Text = "Secret clue for Room A only" });
        Assert.True(sent.Success);

        MessageEnvelope? a2Msg = null;
        for (int i = 0; i < 4; i++)
        {
            MessageEnvelope? ev = await a2.WaitForEventAsync(MessageTypes.ChatMessageReceived, 1500);
            if (ev?.DeserializePayload<ChatMessageDto>()?.Text == "Secret clue for Room A only")
            {
                a2Msg = ev;
                break;
            }
        }
        Assert.NotNull(a2Msg);

        MessageEnvelope? leakedToB = await b1.WaitForEventAsync(MessageTypes.ChatMessageReceived, 300);
        Assert.Null(leakedToB);
    }
}
