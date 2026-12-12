using EscapeTogether.Client.Mvvm;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Client.ViewModels;

/// <summary>
/// Projects a normalized (0..1) server RoomObjectDto onto a 1600x900 virtual room canvas
/// inside a WPF Viewbox so hotspots stay aligned across 1366x768, 1920x1080, and any resize.
/// </summary>
public sealed class HotspotItemViewModel : ObservableObject
{
    public const double VirtualCanvasWidth = 1600.0;
    public const double VirtualCanvasHeight = 900.0;

    public HotspotItemViewModel(RoomObjectDto dto)
    {
        Dto = dto;
        CanvasLeft = dto.X * VirtualCanvasWidth;
        CanvasTop = dto.Y * VirtualCanvasHeight;
        CanvasWidth = dto.Width * VirtualCanvasWidth;
        CanvasHeight = dto.Height * VirtualCanvasHeight;
    }

    public RoomObjectDto Dto { get; }
    public string Id => Dto.Id;
    public string Name => Dto.Name;
    public string ShortLabel => Dto.ShortLabel;
    public ObjectVisualState VisualState => Dto.VisualState;

    public double CanvasLeft { get; }
    public double CanvasTop { get; }
    public double CanvasWidth { get; }
    public double CanvasHeight { get; }

    public string BadgeText => Dto.VisualState switch
    {
        ObjectVisualState.Locked => $"🔒 {Dto.ShortLabel}",
        ObjectVisualState.Interactive => $"⚡ {Dto.ShortLabel}",
        ObjectVisualState.Solved => $"✓ {Dto.ShortLabel}",
        _ => $"🔍 {Dto.ShortLabel}"
    };
}

public sealed class InventorySlotViewModel : ObservableObject
{
    private bool _isSelected;

    public InventorySlotViewModel(InventoryItemDto dto)
    {
        Dto = dto;
        IconRelativePath = $"icons/{dto.IconKey}.png";
    }

    public InventoryItemDto Dto { get; }
    public string Id => Dto.Id;
    public string Name => Dto.Name;
    public string Description => Dto.Description;
    public string InspectionText => Dto.InspectionText;
    public string IconRelativePath { get; }
    public string? TargetObjectId => Dto.TargetObjectId;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class ChatEntryViewModel
{
    public ChatEntryViewModel(ChatMessageDto dto)
    {
        TimestampText = dto.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
        SenderUsername = dto.SenderUsername;
        Text = dto.Text;
        IsSystem = dto.IsSystem;
        RoleTag = dto.IsSystem
            ? "[HỆ THỐNG]"
            : dto.SenderRole switch
            {
                PlayerRole.Scientist => "[SCI]",
                PlayerRole.Operator => "[OP]",
                _ => "[PHÒNG]"
            };
    }

    public string TimestampText { get; }
    public string SenderUsername { get; }
    public string RoleTag { get; }
    public string Text { get; }
    public bool IsSystem { get; }
}
