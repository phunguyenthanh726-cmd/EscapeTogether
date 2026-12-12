using System.Text.Json;
using System.Text.Json.Serialization;

namespace EscapeTogether.Shared.Protocol;

/// <summary>
/// Shared JSON serializer configuration used by both Client and Server.
/// </summary>
public static class ProtocolJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}

/// <summary>
/// Uniform envelope wrapping every TCP message in the protocol.
/// </summary>
public sealed class MessageEnvelope
{
    public int Version { get; set; } = ProtocolConstants.ProtocolVersion;
    public string Type { get; set; } = string.Empty;
    public string? RequestId { get; set; }
    public JsonElement? Payload { get; set; }

    public static MessageEnvelope Create<TPayload>(string type, TPayload payload, string? requestId = null)
    {
        JsonElement element = JsonSerializer.SerializeToElement(payload, ProtocolJson.Options);
        return new MessageEnvelope
        {
            Version = ProtocolConstants.ProtocolVersion,
            Type = type,
            RequestId = requestId,
            Payload = element
        };
    }

    public static MessageEnvelope CreateEmpty(string type, string? requestId = null)
    {
        return new MessageEnvelope
        {
            Version = ProtocolConstants.ProtocolVersion,
            Type = type,
            RequestId = requestId,
            Payload = null
        };
    }

    public TPayload? DeserializePayload<TPayload>()
    {
        if (Payload is null || Payload.Value.ValueKind == JsonValueKind.Null)
        {
            return default;
        }

        return Payload.Value.Deserialize<TPayload>(ProtocolJson.Options);
    }
}
