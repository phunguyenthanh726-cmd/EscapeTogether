using System.Net.Sockets;
using EscapeTogether.Server.Security;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;
using EscapeTogether.Tests.TestHelpers;

namespace EscapeTogether.Tests;

public sealed class AuthenticationAndSecurityTests
{
    [Fact]
    public void PasswordHasher_HashesWithUniqueSaltAndVerifiesCorrectly()
    {
        string hash1 = PasswordHasher.HashPassword("LabSecret123!");
        string hash2 = PasswordHasher.HashPassword("LabSecret123!");

        Assert.NotEqual(hash1, hash2); // Unique random salt per hash
        Assert.DoesNotContain("LabSecret123!", hash1);
        Assert.True(PasswordHasher.VerifyPassword("LabSecret123!", hash1));
        Assert.True(PasswordHasher.VerifyPassword("LabSecret123!", hash2));
        Assert.False(PasswordHasher.VerifyPassword("WrongPassword", hash1));
        Assert.False(PasswordHasher.VerifyPassword("LabSecret123!", "corrupted-hash"));
    }

    [Fact]
    public async Task AuthLifecycle_RegisterDuplicateLoginInvalidPasswordAndLogout_WorkCorrectly()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient client = await host.ConnectClientAsync();

        // Register success
        RegisterResponse reg1 = await client.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest,
            new RegisterRequest { Username = "DrVance", Password = "Password123" });
        Assert.True(reg1.Success);
        Assert.NotNull(reg1.UserId);

        // Duplicate username (case-insensitive) rejected
        RegisterResponse regDup = await client.SendRequestAsync<RegisterRequest, RegisterResponse>(
            MessageTypes.RegisterRequest,
            new RegisterRequest { Username = "drvance", Password = "Password456" });
        Assert.False(regDup.Success);

        // Wrong password rejected
        LoginResponse badLogin = await client.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = "DrVance", Password = "WrongPassword" });
        Assert.False(badLogin.Success);

        // Valid login succeeds
        LoginResponse goodLogin = await client.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = "DrVance", Password = "Password123" });
        Assert.True(goodLogin.Success);
        Assert.Equal("DrVance", goodLogin.Username);

        // Second client trying to log in with same active account is rejected
        await using TcpTestClient secondClient = await host.ConnectClientAsync();
        LoginResponse dupSession = await secondClient.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = "DrVance", Password = "Password123" });
        Assert.False(dupSession.Success);

        // Logout frees session so second client can log in
        LogoutResponse logout = await client.SendRequestAsync<LogoutRequest, LogoutResponse>(
            MessageTypes.LogoutRequest, new LogoutRequest());
        Assert.True(logout.Success);

        LoginResponse loginAfterLogout = await secondClient.SendRequestAsync<LoginRequest, LoginResponse>(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = "DrVance", Password = "Password123" });
        Assert.True(loginAfterLogout.Success);
    }

    [Fact]
    public async Task UnauthorizedRequests_AreRejectedBeforeLogin()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient unauth = await host.ConnectClientAsync();

        MessageEnvelope createRes = await unauth.SendRawRequestAsync(MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        Assert.Equal(MessageTypes.Error, createRes.Type);
        Assert.Equal("UNAUTHORIZED", createRes.DeserializePayload<ErrorPayload>()?.Code);

        MessageEnvelope historyRes = await unauth.SendRawRequestAsync(MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
        Assert.Equal(MessageTypes.Error, historyRes.Type);
        Assert.Equal("UNAUTHORIZED", historyRes.DeserializePayload<ErrorPayload>()?.Code);

        InteractObjectResponse interactRes = await unauth.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
            MessageTypes.InteractObjectRequest,
            new InteractObjectRequest { ObjectId = "sci_symbol_board" });
        Assert.False(interactRes.Success);
    }

    [Fact]
    public async Task MalformedFrameFromBadClient_DoesNotCrashServerForHealthyClients()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        await using TcpTestClient healthy = await host.ConnectClientAsync();

        // Malicious raw TCP client sends an oversized invalid 4-byte length header (999,999 bytes)
        using (var badTcp = new TcpClient())
        {
            await badTcp.ConnectAsync("127.0.0.1", host.Port);
            NetworkStream badStream = badTcp.GetStream();
            byte[] badHeader = [0x00, 0x0F, 0x42, 0x3F];
            await badStream.WriteAsync(badHeader);
            await badStream.FlushAsync();
            await Task.Delay(150);
        }

        // Healthy client must still communicate normally
        MessageEnvelope pong = await healthy.SendRawRequestAsync(MessageTypes.Ping, new { });
        Assert.Equal(MessageTypes.Pong, pong.Type);
    }
}
