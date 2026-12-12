using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Protocol;

namespace EscapeTogether.Client.Services;

/// <summary>
/// Persistent asynchronous raw TCP client communicating with EscapeTogether.Server
/// via 4-byte Big-Endian length-prefixed JSON framing.
/// Supports correlated request/response calls AND real-time server-pushed events.
/// </summary>
public sealed class GameTcpClient : IGameTransportClient
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<MessageEnvelope>> _pendingRequests = new();

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveLoopTask;
    private int _disconnectNotified;

    public bool IsConnected => _tcpClient?.Connected == true && _stream is not null;
    public string ConnectedEndpoint { get; private set; } = string.Empty;

    public event Action<MessageEnvelope>? ServerEventReceived;
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(string host, int port, int timeoutMs = 5000, CancellationToken cancellationToken = default)
    {
        await DisconnectAsync(notifyListeners: false).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentException("Địa chỉ IP máy chủ không hợp lệ.");
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Cổng TCP phải nằm trong khoảng 1–65535.");
        }

        var client = new TcpClient { NoDelay = true };
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            await client.ConnectAsync(host.Trim(), port, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            client.Dispose();
            throw new TimeoutException($"Kết nối tới máy chủ {host}:{port} quá thời gian chờ ({timeoutMs / 1000}s).");
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _tcpClient = client;
        _stream = client.GetStream();
        ConnectedEndpoint = $"{host.Trim()}:{port}";
        Interlocked.Exchange(ref _disconnectNotified, 0);

        _receiveCts = new CancellationTokenSource();
        _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(_stream, _receiveCts.Token));
    }

    public async Task<TResponse> SendRequestAsync<TRequest, TResponse>(
        string requestType,
        TRequest payload,
        int timeoutMs = 8000,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _stream is null)
        {
            throw new InvalidOperationException("Chưa kết nối tới máy chủ TCP.");
        }

        string requestId = Guid.NewGuid().ToString("N")[..12];
        var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = tcs;

        try
        {
            MessageEnvelope envelope = MessageEnvelope.Create(requestType, payload, requestId);
            await SendEnvelopeInternalAsync(envelope, cancellationToken).ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            using CancellationTokenRegistration reg = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("Máy chủ không phản hồi kịp thời.")));

            MessageEnvelope responseEnvelope = await tcs.Task.ConfigureAwait(false);

            if (responseEnvelope.Type == MessageTypes.Error)
            {
                ErrorPayload? err = responseEnvelope.DeserializePayload<ErrorPayload>();
                throw new InvalidOperationException(err?.Message ?? "Máy chủ trả về lỗi không xác định.");
            }

            TResponse? parsed = responseEnvelope.DeserializePayload<TResponse>();
            if (parsed is null)
            {
                throw new MessageProtocolException($"Phản hồi '{responseEnvelope.Type}' thiếu dữ liệu payload.");
            }

            return parsed;
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    public async Task<int> PingAsync(int timeoutMs = 5000, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _stream is null)
        {
            throw new InvalidOperationException("Chưa kết nối tới máy chủ TCP.");
        }

        string requestId = Guid.NewGuid().ToString("N")[..12];
        var tcs = new TaskCompletionSource<MessageEnvelope>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = tcs;

        try
        {
            Stopwatch sw = Stopwatch.StartNew();
            await SendEnvelopeInternalAsync(MessageEnvelope.CreateEmpty(MessageTypes.Ping, requestId), cancellationToken)
                .ConfigureAwait(false);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);
            using CancellationTokenRegistration reg = timeoutCts.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("Ping timeout.")));

            await tcs.Task.ConfigureAwait(false);
            sw.Stop();
            return (int)sw.ElapsedMilliseconds;
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    private async Task SendEnvelopeInternalAsync(MessageEnvelope envelope, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_stream is null)
            {
                throw new InvalidOperationException("Kết nối TCP đã đóng.");
            }

            await MessageFramer.WriteEnvelopeAsync(_stream, envelope, ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        string reason = "Mất kết nối tới máy chủ.";
        try
        {
            while (!ct.IsCancellationRequested)
            {
                MessageEnvelope? envelope = await MessageFramer.ReadEnvelopeAsync(stream, ct).ConfigureAwait(false);
                if (envelope is null)
                {
                    reason = "Máy chủ đã đóng kết nối.";
                    break;
                }

                if (!string.IsNullOrEmpty(envelope.RequestId) &&
                    _pendingRequests.TryRemove(envelope.RequestId, out TaskCompletionSource<MessageEnvelope>? pending))
                {
                    pending.TrySetResult(envelope);
                }
                else
                {
                    ServerEventReceived?.Invoke(envelope);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (EndOfStreamException)
        {
            reason = "Kết nối tới máy chủ bị ngắt giữa chừng.";
        }
        catch (IOException)
        {
            reason = "Kết nối mạng tới máy chủ bị gián đoạn.";
        }
        catch (Exception ex)
        {
            reason = $"Lỗi giao tiếp mạng: {ex.Message}";
        }

        FailAllPending(new IOException(reason));
        await CleanupSocketsAsync().ConfigureAwait(false);
        NotifyDisconnectedOnce(reason);
    }

    public async Task DisconnectAsync(bool notifyListeners = false)
    {
        CancellationTokenSource? cts = _receiveCts;
        _receiveCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }

        FailAllPending(new IOException("Đã ngắt kết nối khỏi máy chủ."));
        await CleanupSocketsAsync().ConfigureAwait(false);

        if (_receiveLoopTask is not null)
        {
            try { await _receiveLoopTask.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); } catch { }
            _receiveLoopTask = null;
        }

        if (notifyListeners)
        {
            NotifyDisconnectedOnce("Đã ngắt kết nối khỏi máy chủ.");
        }
    }

    private Task CleanupSocketsAsync()
    {
        try { _stream?.Close(); } catch { }
        try { _tcpClient?.Close(); } catch { }
        _stream = null;
        _tcpClient = null;
        ConnectedEndpoint = string.Empty;
        return Task.CompletedTask;
    }

    private void FailAllPending(Exception ex)
    {
        foreach (KeyValuePair<string, TaskCompletionSource<MessageEnvelope>> kv in _pendingRequests)
        {
            if (_pendingRequests.TryRemove(kv.Key, out TaskCompletionSource<MessageEnvelope>? tcs))
            {
                tcs.TrySetException(ex);
            }
        }
    }

    private void NotifyDisconnectedOnce(string reason)
    {
        if (Interlocked.Exchange(ref _disconnectNotified, 1) == 0)
        {
            Disconnected?.Invoke(reason);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(notifyListeners: false).ConfigureAwait(false);
        _writeLock.Dispose();
    }
}
