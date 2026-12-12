using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.Models;

public sealed class ClientSettings
{
    public string ServerHost { get; set; } = ProtocolConstants.DefaultHost;
    public int ServerPort { get; set; } = ProtocolConstants.DefaultPort;
    public double MusicVolume { get; set; } = 0.35;
    public double SfxVolume { get; set; } = 0.70;
    public bool IsMuted { get; set; } = false;
    public bool IsFullscreen { get; set; } = false;
}
