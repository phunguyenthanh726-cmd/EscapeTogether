using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace EscapeTogether.Shared.Protocol;

/// <summary>
/// Exception thrown when a peer violates the length-prefixed JSON wire protocol.
/// </summary>
public sealed class MessageProtocolException : Exception
{
    public MessageProtocolException(string message) : base(message) { }
    public MessageProtocolException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Implements length-prefixed JSON framing over a raw TCP byte stream.
/// Wire format: [4-byte Big-Endian signed Int32 length][UTF-8 JSON payload bytes].
///
/// TCP is a byte stream, NOT a message stream: a single ReadAsync call may return
/// only part of a header/payload (fragmentation) or multiple frames back-to-back (coalescing).
/// ReadExactAsync loops until the exact requested byte count has been read.
/// </summary>
public static class MessageFramer
{
    public static byte[] EncodeEnvelope(MessageEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        byte[] payloadBytes = JsonSerializer.SerializeToUtf8Bytes(envelope, ProtocolJson.Options);
        return EncodePayload(payloadBytes);
    }

    public static byte[] EncodePayload(ReadOnlySpan<byte> payloadBytes)
    {
        if (payloadBytes.Length <= 0 || payloadBytes.Length > ProtocolConstants.MaxMessageSize)
        {
            throw new MessageProtocolException(
                $"Invalid payload length {payloadBytes.Length}. Allowed range: 1..{ProtocolConstants.MaxMessageSize} bytes.");
        }

        byte[] frame = new byte[ProtocolConstants.HeaderSize + payloadBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, ProtocolConstants.HeaderSize), payloadBytes.Length);
        payloadBytes.CopyTo(frame.AsSpan(ProtocolConstants.HeaderSize));
        return frame;
    }

    public static async Task WriteEnvelopeAsync(
        Stream stream,
        MessageEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        byte[] frame = EncodeEnvelope(envelope);
        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads one complete length-prefixed JSON envelope from the stream.
    /// Returns null only when the peer cleanly closes the connection before the next frame starts.
    /// </summary>
    public static async Task<MessageEnvelope?> ReadEnvelopeAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        byte[] headerBuffer = new byte[ProtocolConstants.HeaderSize];
        int headerBytesRead = await ReadHeaderAsync(stream, headerBuffer, cancellationToken).ConfigureAwait(false);
        if (headerBytesRead == 0)
        {
            // Clean EOF right on a frame boundary.
            return null;
        }

        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(headerBuffer);
        if (payloadLength <= 0 || payloadLength > ProtocolConstants.MaxMessageSize)
        {
            throw new MessageProtocolException(
                $"Received invalid frame length {payloadLength}. Allowed range: 1..{ProtocolConstants.MaxMessageSize} bytes.");
        }

        byte[] payloadBuffer = new byte[payloadLength];
        await ReadExactAsync(stream, payloadBuffer, cancellationToken).ConfigureAwait(false);

        try
        {
            MessageEnvelope? envelope = JsonSerializer.Deserialize<MessageEnvelope>(payloadBuffer, ProtocolJson.Options);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.Type))
            {
                throw new MessageProtocolException("Message envelope is missing required field 'type'.");
            }

            return envelope;
        }
        catch (JsonException ex)
        {
            string preview = Encoding.UTF8.GetString(payloadBuffer, 0, Math.Min(payloadBuffer.Length, 120));
            throw new MessageProtocolException($"Malformed JSON payload: {preview}", ex);
        }
    }

    private static async Task<int> ReadHeaderAsync(
        Stream stream,
        byte[] headerBuffer,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < headerBuffer.Length)
        {
            int read = await stream
                .ReadAsync(headerBuffer.AsMemory(totalRead, headerBuffer.Length - totalRead), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                if (totalRead == 0)
                {
                    return 0; // Clean disconnect between messages.
                }

                throw new EndOfStreamException(
                    $"Connection closed mid-header after {totalRead}/{headerBuffer.Length} bytes.");
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static async Task ReadExactAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int read = await stream
                .ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                throw new EndOfStreamException(
                    $"Connection closed mid-payload after {totalRead}/{buffer.Length} bytes.");
            }

            totalRead += read;
        }
    }
}
