using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Server.Configuration;
using Server.Logging;

namespace Server.Networking;

public sealed class SocketServer : IAsyncDisposable
{
    private readonly ServerOptions _options;
    private readonly ServerLogger _logger;
    private readonly Func<ClientSession, string, CancellationToken, Task>? _messageHandler;
    private readonly Func<ClientSession, string, Task>? _onSessionClosed;
    private readonly ConcurrentDictionary<string, ClientSession> _activeSessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Task> _sessionTasks = new(StringComparer.Ordinal);
    private TcpListener? _listener;
    private CancellationTokenSource? _serverCts;
    private bool _isListening;
    private int _state;

    public SocketServer(
        ServerOptions options,
        ServerLogger logger,
        Func<ClientSession, string, CancellationToken, Task>? messageHandler = null,
        Func<ClientSession, string, Task>? onSessionClosed = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options;
        _logger = logger;
        _messageHandler = messageHandler;
        _onSessionClosed = onSessionClosed;
    }

    public bool IsRunning => Volatile.Read(ref _state) == 1;

    public int ActiveSessionCount => _activeSessions.Count;

    public IPEndPoint? LocalEndPoint => _listener?.LocalEndpoint as IPEndPoint;

    public IReadOnlyCollection<string> GetActiveSessionIds()
    {
        return _activeSessions.Keys.ToArray();
    }

    public bool TryGetSession(string sessionId, out ClientSession? session)
    {
        return _activeSessions.TryGetValue(sessionId, out session);
    }

    public async Task<bool> CloseSessionAsync(string sessionId, string reason = "Closed by server")
    {
        if (!_activeSessions.TryGetValue(sessionId, out ClientSession? session))
        {
            return false;
        }

        await session.CloseSessionAsync(reason).ConfigureAwait(false);
        return true;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
        {
            throw new InvalidOperationException("SocketServer is already running.");
        }

        _options.Validate();
        IPAddress bindAddress = _options.ResolveBindAddress();
        _serverCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(bindAddress, _options.Port);

        try
        {
            _listener.Start();
            _isListening = true;
            IPEndPoint boundEndPoint = (IPEndPoint)_listener.LocalEndpoint;
            _logger.LogServerInfo(
                $"Listening on {boundEndPoint.Address}:{boundEndPoint.Port} (timeout={_options.SessionTimeoutSeconds}s, maxBytes={_options.MaxMessageBytes})");

            await AcceptClientsAsync(_serverCts.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError("SERVER_START", exception);
            throw;
        }
        finally
        {
            await StopAsync().ConfigureAwait(false);
        }
    }

    public async Task AcceptClientsAsync(CancellationToken cancellationToken = default)
    {
        TcpListener? listener = _listener;
        if (listener is null || !IsRunning)
        {
            throw new InvalidOperationException("SocketServer listener has not been started.");
        }

        while (!cancellationToken.IsCancellationRequested && IsRunning)
        {
            TcpClient? tcpClient = null;
            try
            {
                tcpClient = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                tcpClient.NoDelay = true;

                string sessionId = Guid.NewGuid().ToString("N")[..12];
                ClientSession session = new(
                    sessionId,
                    tcpClient,
                    _options,
                    _logger,
                    _messageHandler,
                    HandleSessionClosedAsync);

                _activeSessions[sessionId] = session;
                _logger.LogConnected(session.SessionId, session.RemoteEndPoint, _activeSessions.Count);

                TaskCompletionSource registrationSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);
                Task trackedTask = RunTrackedSessionAsync(session, registrationSignal.Task, cancellationToken);
                _sessionTasks[sessionId] = trackedTask;
                registrationSignal.TrySetResult();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || !IsRunning)
            {
                tcpClient?.Dispose();
                break;
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested || !IsRunning)
            {
                tcpClient?.Dispose();
                break;
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested || !IsRunning)
            {
                tcpClient?.Dispose();
                break;
            }
            catch (SocketException socketException)
            {
                tcpClient?.Dispose();
                _logger.LogError("ACCEPT_SOCKET", socketException);
            }
            catch (Exception exception)
            {
                tcpClient?.Dispose();
                _logger.LogError("ACCEPT", exception);
            }
        }
    }

    public async Task StopAsync()
    {
        if (Interlocked.CompareExchange(ref _state, 2, 1) != 1)
        {
            return;
        }

        try
        {
            if (_serverCts is not null)
            {
                try
                {
                    await _serverCts.CancelAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                }
            }

            try
            {
                _listener?.Stop();
            }
            catch (SocketException socketException)
            {
                _logger.LogError("SERVER_STOP", socketException);
            }

            ClientSession[] remainingSessions = _activeSessions.Values.ToArray();
            Task[] closeTasks = remainingSessions
                .Select(session => session.CloseSessionAsync("Server shutdown"))
                .ToArray();

            if (closeTasks.Length > 0)
            {
                await Task.WhenAll(closeTasks).ConfigureAwait(false);
            }

            Task[] runningTasks = _sessionTasks.Values.ToArray();
            if (runningTasks.Length > 0)
            {
                await Task.WhenAll(runningTasks).ConfigureAwait(false);
            }

            if (_isListening)
            {
                _logger.LogServerInfo("Server stopped.");
            }
        }
        finally
        {
            _isListening = false;
            _serverCts?.Dispose();
            _serverCts = null;
            _listener = null;
            Volatile.Write(ref _state, 0);
        }
    }

    public ValueTask DisposeAsync()
    {
        return new ValueTask(StopAsync());
    }

    private async Task RunTrackedSessionAsync(
        ClientSession session,
        Task registrationCompleted,
        CancellationToken cancellationToken)
    {
        await registrationCompleted.ConfigureAwait(false);
        try
        {
            await session.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sessionTasks.TryRemove(session.SessionId, out _);
        }
    }

    private async Task HandleSessionClosedAsync(ClientSession session, string reason)
    {
        _activeSessions.TryRemove(session.SessionId, out _);
        _logger.LogDisconnected(session.SessionId, session.RemoteEndPoint, reason, _activeSessions.Count);

        if (_onSessionClosed is not null)
        {
            try
            {
                await _onSessionClosed(session, reason).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogError("SERVER_DISCONNECT_CALLBACK", exception, session.SessionId);
            }
        }
    }
}
