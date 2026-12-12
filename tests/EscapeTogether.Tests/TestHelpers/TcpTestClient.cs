using System.Collections.Concurrent;
using System.Net.Sockets;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Tests.TestHelpers;

/// <summary>
/// Lightweight real TCP client used by integration tests to exercise the full
/// wire protocol (TcpClient + NetworkStream + MessageFramer) against TcpGameServer.
/// </summary>
public sealed class TcpTestClient : IAsyncDisposable
{
    private readonly TcpClient _tcp = new() { NoDelay = true };
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<MessageEnvelope>> _pending = new();
    private readonly ConcurrentQueue<MessageEnvelope> _events = new();
    private readonly SemaphoreSlim _eventSignal = new(0);
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _readLoop;

    public async Task ConnectAsync(int port)
    {
        await _tcp.ConnectAsync("127.0.0.1", port);
        _stream = _tcp.GetStream();
        _cts = new CancellationTokenSource();
        _readLoop = Task.Run(() => ReadLoopAsync(_cts.Token));
    }

    public async Task<MessageEnvelope> SendRawRequestAsync<TRequest>(string type, TRequest payload, int timeoutMs = 5000)
    {
        string requestId = Guid.NewGuid().ToString("N")[..10];
        var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[requestId] = tcs;

        MessageEnvelope envelope = MessageEnvelope.Create(type, payload, requestId);
        await SendEnvelopeAsync(envelope);

        using var cts = new CancellationTokenSource(timeoutMs);
        using CancellationTokenRegistration reg = cts.Token.Register(() =>
            tcs.TrySetException(new TimeoutException($"Timeout waiting for response to {type}.")));

        try
        {
            return await tcs.Task;
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    public async Task<TResponse> SendRequestAsync<TRequest, TResponse>(string type, TRequest payload, int timeoutMs = 5000)
    {
        MessageEnvelope env = await SendRawRequestAsync(type, payload, timeoutMs);
        TResponse? parsed = env.DeserializePayload<TResponse>();
        Assert.NotNull(parsed);
        return parsed!;
    }

    public async Task SendEnvelopeAsync(MessageEnvelope envelope)
    {
        await _writeLock.WaitAsync();
        try
        {
            await MessageFramer.WriteEnvelopeAsync(_stream!, envelope);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<MessageEnvelope?> WaitForEventAsync(string eventType, int timeoutMs = 4000)
    {
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        var buffered = new List<MessageEnvelope>();

        try
        {
            while (DateTime.UtcNow < deadline)
            {
                while (_events.TryDequeue(out MessageEnvelope? next))
                {
                    if (next.Type == eventType)
                    {
                        return next;
                    }
                    buffered.Add(next);
                }

                int remaining = (int)Math.Max(10, (deadline - DateTime.UtcNow).TotalMilliseconds);
                bool signaled = await _eventSignal.WaitAsync(Math.Min(remaining, 150));
                if (!signaled && DateTime.UtcNow >= deadline)
                {
                    break;
                }
            }

            return null;
        }
        finally
        {
            foreach (MessageEnvelope item in buffered)
            {
                _events.Enqueue(item);
            }
        }
    }

    public void ForceDropConnection()
    {
        try { _stream?.Close(); } catch { }
        try { _tcp.Close(); } catch { }
    }

    private async Task ReadLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _stream is not null)
            {
                MessageEnvelope? env = await MessageFramer.ReadEnvelopeAsync(_stream, ct);
                if (env is null) break;

                if (!string.IsNullOrEmpty(env.RequestId) &&
                    _pending.TryRemove(env.RequestId, out TaskCompletionSource<MessageEnvelope>? tcs))
                {
                    tcs.TrySetResult(env);
                }
                else
                {
                    _events.Enqueue(env);
                    _eventSignal.Release();
                }
            }
        }
        catch
        {
            // Expected on test disconnect.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts is not null)
        {
            try { _cts.Cancel(); } catch { }
            _cts.Dispose();
        }

        try { _stream?.Close(); } catch { }
        try { _tcp.Close(); } catch { }

        if (_readLoop is not null)
        {
            try { await _readLoop.WaitAsync(TimeSpan.FromSeconds(1)); } catch { }
        }

        _writeLock.Dispose();
        _eventSignal.Dispose();
    }
}
