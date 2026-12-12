using System.Buffers.Binary;
using System.Text;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;
using EscapeTogether.Tests.TestHelpers;

namespace EscapeTogether.Tests;

public sealed class MessageFramerTests
{
    /// <summary>
    /// Simulates extreme TCP fragmentation by returning at most maxChunkSize bytes per ReadAsync call.
    /// </summary>
    private sealed class FragmentedReadStream : Stream
    {
        private readonly byte[] _data;
        private readonly int _maxChunkSize;
        private int _position;

        public FragmentedReadStream(byte[] data, int maxChunkSize)
        {
            _data = data;
            _maxChunkSize = maxChunkSize;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int remaining = _data.Length - _position;
            if (remaining <= 0) return ValueTask.FromResult(0);

            int count = Math.Min(Math.Min(remaining, _maxChunkSize), buffer.Length);
            _data.AsSpan(_position, count).CopyTo(buffer.Span);
            _position += count;
            return ValueTask.FromResult(count);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;
        public override long Position { get => _position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task EncodeAndDecode_ValidMessage_UsesBigEndian4ByteLengthPrefix()
    {
        var original = MessageEnvelope.Create(
            MessageTypes.SendChatRequest,
            new SendChatRequest { Text = "Xin chào Scientist ▲◆●★" },
            requestId: "req-001");

        byte[] frame = MessageFramer.EncodeEnvelope(original);
        int declaredLength = BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(0, 4));
        Assert.Equal(frame.Length - 4, declaredLength);

        using var ms = new MemoryStream(frame);
        MessageEnvelope? decoded = await MessageFramer.ReadEnvelopeAsync(ms);

        Assert.NotNull(decoded);
        Assert.Equal(ProtocolConstants.ProtocolVersion, decoded!.Version);
        Assert.Equal(MessageTypes.SendChatRequest, decoded.Type);
        Assert.Equal("req-001", decoded.RequestId);
        Assert.Equal("Xin chào Scientist ▲◆●★", decoded.DeserializePayload<SendChatRequest>()?.Text);
    }

    [Fact]
    public async Task ReadEnvelopeAsync_Fragmented1ByteAtATime_ReassemblesHeaderAndPayload()
    {
        var original = MessageEnvelope.Create(
            MessageTypes.LoginRequest,
            new LoginRequest { Username = "alice", Password = "secretPassword1" },
            requestId: "frag-1");

        byte[] frame = MessageFramer.EncodeEnvelope(original);
        await using var stream = new FragmentedReadStream(frame, maxChunkSize: 1);

        MessageEnvelope? decoded = await MessageFramer.ReadEnvelopeAsync(stream);
        Assert.NotNull(decoded);
        Assert.Equal(MessageTypes.LoginRequest, decoded!.Type);
        Assert.Equal("alice", decoded.DeserializePayload<LoginRequest>()?.Username);

        // Next read hits clean EOF -> returns null
        MessageEnvelope? eof = await MessageFramer.ReadEnvelopeAsync(stream);
        Assert.Null(eof);
    }

    [Fact]
    public async Task ReadEnvelopeAsync_MultipleCoalescedFramesInOneBuffer_DecodesAllInOrder()
    {
        byte[] frame1 = MessageFramer.EncodeEnvelope(MessageEnvelope.Create(MessageTypes.SendChatRequest, new SendChatRequest { Text = "Msg 1" }, "r1"));
        byte[] frame2 = MessageFramer.EncodeEnvelope(MessageEnvelope.Create(MessageTypes.SendChatRequest, new SendChatRequest { Text = "Msg 2" }, "r2"));
        byte[] frame3 = MessageFramer.EncodeEnvelope(MessageEnvelope.Create(MessageTypes.SendChatRequest, new SendChatRequest { Text = "Msg 3" }, "r3"));

        byte[] combined = [.. frame1, .. frame2, .. frame3];
        await using var stream = new FragmentedReadStream(combined, maxChunkSize: 7);

        MessageEnvelope? m1 = await MessageFramer.ReadEnvelopeAsync(stream);
        MessageEnvelope? m2 = await MessageFramer.ReadEnvelopeAsync(stream);
        MessageEnvelope? m3 = await MessageFramer.ReadEnvelopeAsync(stream);
        MessageEnvelope? end = await MessageFramer.ReadEnvelopeAsync(stream);

        Assert.Equal("Msg 1", m1?.DeserializePayload<SendChatRequest>()?.Text);
        Assert.Equal("Msg 2", m2?.DeserializePayload<SendChatRequest>()?.Text);
        Assert.Equal("Msg 3", m3?.DeserializePayload<SendChatRequest>()?.Text);
        Assert.Null(end);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-42)]
    [InlineData(ProtocolConstants.MaxMessageSize + 1)]
    public async Task ReadEnvelopeAsync_InvalidOrOversizedLength_ThrowsProtocolViolation(int badLength)
    {
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, badLength);
        using var ms = new MemoryStream(header);

        await Assert.ThrowsAsync<MessageProtocolException>(() => MessageFramer.ReadEnvelopeAsync(ms));
    }

    [Fact]
    public async Task ReadEnvelopeAsync_MalformedJson_ThrowsProtocolViolation()
    {
        byte[] badJson = Encoding.UTF8.GetBytes("{ not valid json !!!");
        byte[] frame = MessageFramer.EncodePayload(badJson);
        using var ms = new MemoryStream(frame);

        await Assert.ThrowsAsync<MessageProtocolException>(() => MessageFramer.ReadEnvelopeAsync(ms));
    }

    [Fact]
    public async Task ReadEnvelopeAsync_TruncatedMidHeaderOrMidPayload_ThrowsEndOfStream()
    {
        using var truncatedHeader = new MemoryStream([0x00, 0x00]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => MessageFramer.ReadEnvelopeAsync(truncatedHeader));

        byte[] fullFrame = MessageFramer.EncodeEnvelope(MessageEnvelope.CreateEmpty(MessageTypes.Ping, "p1"));
        using var truncatedPayload = new MemoryStream(fullFrame, 0, fullFrame.Length - 3);
        await Assert.ThrowsAsync<EndOfStreamException>(() => MessageFramer.ReadEnvelopeAsync(truncatedPayload));
    }

    [Fact]
    public async Task RealTcpServer_ConcurrentConnectionsAndConcurrentOutgoingWrites_ZeroCorruption()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();

        var clients = new List<TcpTestClient>();
        for (int i = 0; i < 6; i++)
        {
            clients.Add(await host.ConnectClientAsync());
        }

        try
        {
            // Fire 20 concurrent Ping requests per client (120 concurrent framed TCP messages)
            var tasks = new List<Task>();
            foreach (TcpTestClient client in clients)
            {
                for (int j = 0; j < 20; j++)
                {
                    tasks.Add(Task.Run(async () =>
                    {
                        MessageEnvelope pong = await client.SendRawRequestAsync(MessageTypes.Ping, new { });
                        Assert.Equal(MessageTypes.Pong, pong.Type);
                    }));
                }
            }

            await Task.WhenAll(tasks);
        }
        finally
        {
            foreach (TcpTestClient c in clients)
            {
                await c.DisposeAsync();
            }
        }
    }
}
