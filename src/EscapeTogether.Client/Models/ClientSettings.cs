using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.Models;

public enum ConnectionMode
{
    LanTcp = 0,
    InternetWebSocket = 1
}

/// <summary>
/// Optional edition.json placed alongside EscapeTogether.Client.exe in packaged releases
/// so the LAN package defaults to Raw TCP and the Internet package defaults to WebSocket/WSS.
/// </summary>
public sealed class EditionProfile
{
    public string EditionKey { get; set; } = "lan";
    public string DisplayLabel { get; set; } = "LAN TCP";
    public ConnectionMode DefaultMode { get; set; } = ConnectionMode.LanTcp;
    public string DefaultInternetUrl { get; set; } = "ws://127.0.0.1:8080/ws";
}

public sealed class ClientSettings
{
    public ConnectionMode ConnectionMode { get; set; } = ConnectionMode.LanTcp;
    public string ServerHost { get; set; } = ProtocolConstants.DefaultHost;
    public int ServerPort { get; set; } = ProtocolConstants.DefaultPort;
    public string InternetServerUrl { get; set; } = "ws://127.0.0.1:8080/ws";
    public double MusicVolume { get; set; } = 0.35;
    public double SfxVolume { get; set; } = 0.70;
    public bool IsMuted { get; set; } = false;
    public bool IsFullscreen { get; set; } = false;
}
