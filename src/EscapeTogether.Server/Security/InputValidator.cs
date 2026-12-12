using System.Text.RegularExpressions;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Server.Security;

/// <summary>
/// Centralized server-side input validation. Never rely solely on client-side checks.
/// </summary>
public static partial class InputValidator
{
    [GeneratedRegex("^[A-Za-z0-9_.-]+$", RegexOptions.Compiled)]
    private static partial Regex UsernameRegex();

    [GeneratedRegex("^[A-Z0-9]+$", RegexOptions.Compiled)]
    private static partial Regex RoomCodeRegex();

    public static (bool IsValid, string Error) ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return (false, "Tên đăng nhập không được để trống.");
        }

        string trimmed = username.Trim();
        if (trimmed.Length < ProtocolConstants.MinUsernameLength ||
            trimmed.Length > ProtocolConstants.MaxUsernameLength)
        {
            return (false, $"Tên đăng nhập phải từ {ProtocolConstants.MinUsernameLength} đến {ProtocolConstants.MaxUsernameLength} ký tự.");
        }

        if (!UsernameRegex().IsMatch(trimmed))
        {
            return (false, "Tên đăng nhập chỉ được chứa chữ cái, chữ số và ký tự '_', '.', '-'.");
        }

        return (true, string.Empty);
    }

    public static (bool IsValid, string Error) ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return (false, "Mật khẩu không được để trống.");
        }

        if (password.Length < ProtocolConstants.MinPasswordLength ||
            password.Length > ProtocolConstants.MaxPasswordLength)
        {
            return (false, $"Mật khẩu phải từ {ProtocolConstants.MinPasswordLength} đến {ProtocolConstants.MaxPasswordLength} ký tự.");
        }

        return (true, string.Empty);
    }

    public static (bool IsValid, string NormalizedCode, string Error) ValidateRoomCode(string? roomCode)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
        {
            return (false, string.Empty, "Mã phòng không được để trống.");
        }

        string normalized = roomCode.Trim().ToUpperInvariant();
        if (normalized.Length != ProtocolConstants.RoomCodeLength || !RoomCodeRegex().IsMatch(normalized))
        {
            return (false, string.Empty, $"Mã phòng hợp lệ gồm đúng {ProtocolConstants.RoomCodeLength} ký tự chữ in hoa hoặc chữ số.");
        }

        return (true, normalized, string.Empty);
    }

    public static (bool IsValid, string SanitizedText, string Error) ValidateChatMessage(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (false, string.Empty, "Tin nhắn không được để trống.");
        }

        string trimmed = text.Trim();
        if (trimmed.Length > ProtocolConstants.MaxChatMessageLength)
        {
            return (false, string.Empty, $"Tin nhắn tối đa {ProtocolConstants.MaxChatMessageLength} ký tự.");
        }

        return (true, trimmed, string.Empty);
    }

    public static (bool IsValid, string NormalizedAnswer, string Error) ValidatePuzzleAnswer(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return (false, string.Empty, "Đáp án không được để trống.");
        }

        string trimmed = answer.Trim();
        if (trimmed.Length > ProtocolConstants.MaxPuzzleAnswerLength)
        {
            return (false, string.Empty, $"Đáp án vượt quá giới hạn {ProtocolConstants.MaxPuzzleAnswerLength} ký tự.");
        }

        return (true, trimmed, string.Empty);
    }
}
