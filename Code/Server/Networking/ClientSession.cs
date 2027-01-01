using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Server.Configuration;
using Server.Logging;

namespace Server.Networking;

public sealed class ClientSession : IAsyncDisposable
{
    private readonly TcpClient _tcpClient;
    private readonly NetworkStream _networkStream;
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private readonly Func<ClientSession, string, CancellationToken, Task>? _messageHandler;
    private readonly Func<ClientSession, string, Task>? _onSessionClosed;
    private readonly CancellationTokenSource _sessionCts = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _closeState;

    public ClientSession(
        string sessionId,
        TcpClient tcpClient,
        ServerOptions options,
        ServerLogger logger,
        Func<ClientSession, string, CancellationToken, Task>? messageHandler = null,
        Func<ClientSession, string, Task>? onSessionClosed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(tcpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        SessionId = sessionId;
        _tcpClient = tcpClient;
        _networkStream = tcpClient.GetStream();
        _options = options;
        _logger = logger;
        _messageHandler = messageHandler;
        _onSessionClosed = onSessionClosed;
        RemoteEndPoint = tcpClient.Client?.RemoteEndPoint?.ToString() ?? "unknown";
        ConnectedAt = DateTimeOffset.UtcNow;
        LastActivityAt = ConnectedAt;
    }

    public string SessionId { get; }

    public string RemoteEndPoint { get; }

    public DateTimeOffset ConnectedAt { get; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public bool IsClosed => Volatile.Read(ref _closeState) != 0;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (IsClosed)
        {
            return;
        }

        string disconnectReason = "Remote client disconnected";
        byte[] headerBuffer = new byte[4];

        try
        {
            using CancellationTokenSource linkedSessionCts =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _sessionCts.Token);

            while (!linkedSessionCts.Token.IsCancellationRequested && !IsClosed)
            {
                bool hasHeader = await ReadHeaderWithIdleTimeoutAsync(headerBuffer, linkedSessionCts.Token).ConfigureAwait(false);
                if (!hasHeader)
                {
                    disconnectReason = "Remote client disconnected";
                    break;
                }

                uint bodyLength = BinaryPrimitives.ReadUInt32BigEndian(headerBuffer);
                if (bodyLength == 0 || bodyLength > _options.MaxMessageBytes)
                {
                    _logger.LogError(
                        "PROTOCOL",
                        $"Incoming frame length {bodyLength} is invalid (allowed: 1..{_options.MaxMessageBytes}).",
                        SessionId);
                    disconnectReason = "Incoming frame length is invalid";
                    await CloseSessionAsync(disconnectReason).ConfigureAwait(false);
                    return;
                }

                byte[] bodyBuffer = new byte[bodyLength];
                await ReadExactWithIdleTimeoutAsync(bodyBuffer, (int)bodyLength, linkedSessionCts.Token).ConfigureAwait(false);
                LastActivityAt = DateTimeOffset.UtcNow;

                string frameText = Encoding.UTF8.GetString(bodyBuffer);
                await DispatchFrameAsync(frameText, linkedSessionCts.Token).ConfigureAwait(false);
            }
        }
        catch (EndOfStreamException)
        {
            disconnectReason = "Remote client disconnected mid-frame";
        }
        catch (TimeoutException timeoutException)
        {
            _logger.LogError("TIMEOUT", timeoutException.Message, SessionId);
            disconnectReason = "Session idle timeout exceeded";
        }
        catch (OperationCanceledException)
        {
            disconnectReason = cancellationToken.IsCancellationRequested
                ? "Server shutdown"
                : "Session cancelled";
        }
        catch (ObjectDisposedException)
        {
            disconnectReason = "Session stream disposed";
        }
        catch (IOException ioException) when (!IsClosed)
        {
            _logger.LogError("SESSION_IO", ioException, SessionId);
            disconnectReason = "Connection reset or I/O failure";
        }
        catch (IOException)
        {
            disconnectReason = "Session stream closed";
        }
        catch (SocketException socketException) when (!IsClosed)
        {
            _logger.LogError("SESSION_SOCKET", socketException, SessionId);
            disconnectReason = "Socket error on session";
        }
        catch (SocketException)
        {
            disconnectReason = "Session socket closed";
        }
        catch (Exception exception)
        {
            _logger.LogError("SESSION", exception, SessionId);
            disconnectReason = "Unhandled session error";
        }
        finally
        {
            await CloseSessionAsync(disconnectReason).ConfigureAwait(false);
        }
    }

    public async Task SendFrameAsync(string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (IsClosed)
        {
            throw new InvalidOperationException($"Session '{SessionId}' is already closed.");
        }

        byte[] body = Encoding.UTF8.GetBytes(message);
        if (body.Length == 0 || body.Length > _options.MaxMessageBytes)
        {
            throw new InvalidDataException($"Outgoing frame body length {body.Length} is outside 1..{_options.MaxMessageBytes}.");
        }

        byte[] frame = new byte[4 + body.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(0, 4), (uint)body.Length);
        body.CopyTo(frame.AsSpan(4));

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsClosed)
            {
                throw new InvalidOperationException($"Session '{SessionId}' is already closed.");
            }

            await _networkStream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await _networkStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            LastActivityAt = DateTimeOffset.UtcNow;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task CloseSessionAsync(string reason = "Session closed")
    {
        if (Interlocked.CompareExchange(ref _closeState, 1, 0) != 0)
        {
            return;
        }

        string normalizedReason = string.IsNullOrWhiteSpace(reason) ? "Session closed" : reason;

        try
        {
            await _sessionCts.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
        }

        try
        {
            if (_tcpClient.Client is { Connected: true } socket)
            {
                socket.Shutdown(SocketShutdown.Both);
            }
        }
        catch (SocketException)
        {
        }
        catch (ObjectDisposedException)
        {
        }

        try
        {
            _networkStream.Close();
        }
        catch (Exception exception)
        {
            _logger.LogError("SESSION_CLOSE", exception, SessionId);
        }

        try
        {
            _tcpClient.Close();
            _tcpClient.Dispose();
        }
        catch (Exception exception)
        {
            _logger.LogError("SESSION_CLOSE", exception, SessionId);
        }

        if (_onSessionClosed is not null)
        {
            try
            {
                await _onSessionClosed(this, normalizedReason).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogError("SESSION_CALLBACK", exception, SessionId);
            }
        }
        else
        {
            _logger.LogDisconnected(SessionId, RemoteEndPoint, normalizedReason, 0);
        }

        _sessionCts.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        return new ValueTask(CloseSessionAsync("Session disposed"));
    }

    private async Task<bool> ReadHeaderWithIdleTimeoutAsync(byte[] headerBuffer, CancellationToken sessionToken)
    {
        int totalRead = 0;
        while (totalRead < 4)
        {
            int bytesRead = await ReadWithIdleTimeoutAsync(
                headerBuffer.AsMemory(totalRead, 4 - totalRead),
                sessionToken).ConfigureAwait(false);

            if (bytesRead == 0)
            {
                if (totalRead == 0)
                {
                    return false;
                }

                throw new EndOfStreamException("Unexpected end of stream while reading 4-byte frame header.");
            }

            totalRead += bytesRead;
        }

        return true;
    }

    private async Task ReadExactWithIdleTimeoutAsync(byte[] buffer, int length, CancellationToken sessionToken)
    {
        int totalRead = 0;
        while (totalRead < length)
        {
            int bytesRead = await ReadWithIdleTimeoutAsync(
                buffer.AsMemory(totalRead, length - totalRead),
                sessionToken).ConfigureAwait(false);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException("Unexpected end of stream while reading frame body.");
            }

            totalRead += bytesRead;
        }
    }

    private async Task<int> ReadWithIdleTimeoutAsync(Memory<byte> buffer, CancellationToken sessionToken)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
        timeoutCts.CancelAfter(_options.SessionTimeout);

        try
        {
            return await _networkStream.ReadAsync(buffer, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!sessionToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException($"Session idle timeout of {_options.SessionTimeoutSeconds}s elapsed.");
        }
    }

    private async Task DispatchFrameAsync(string frameText, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(frameText))
        {
            return;
        }

        if (_messageHandler is null)
        {
            return;
        }

        try
        {
            await _messageHandler(this, frameText, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError("SESSION_HANDLER", exception, SessionId);
        }
    }
}
