using Server.Configuration;
using Server.Lobby;
using Server.Logging;
using Server.Networking;

ServerLogger logger = new();

try
{
    ServerOptions options = ServerOptions.Load(args);
    logger.LogServerInfo(
        $"Configuration loaded: bind={options.BindIp}:{options.Port} timeout={options.SessionTimeoutSeconds}s inviteTimeout={options.InviteTimeoutSeconds}s maxBytes={options.MaxMessageBytes}");

    LobbyService lobbyService = new(logger);
    InviteService inviteService = new(lobbyService, logger, options.InviteTimeout);
    LobbyMessageHandler messageHandler = new(lobbyService, inviteService, logger);

    using CancellationTokenSource shutdownCts = new();

    ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        shutdownCts.Cancel();
    };

    EventHandler processExitHandler = (_, _) =>
    {
        try
        {
            shutdownCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    };

    Console.CancelKeyPress += cancelHandler;
    AppDomain.CurrentDomain.ProcessExit += processExitHandler;

    try
    {
        await using SocketServer server = new(
            options,
            logger,
            messageHandler.HandleAsync,
            async (session, reason) =>
            {
                await inviteService.CancelInvitesForSessionAsync(session.SessionId).ConfigureAwait(false);
                IReadOnlyList<(ActiveMatchInfo Match, string RemainingSessionId, string DisconnectedNickname)> endedMatches =
                    lobbyService.HandlePlayerDisconnected(session.SessionId);

                foreach ((ActiveMatchInfo match, string remainingSessionId, string disconnectedNickname) in endedMatches)
                {
                    if (lobbyService.TryGetSession(remainingSessionId, out ClientSession? remainingSession)
                        && remainingSession is not null
                        && !remainingSession.IsClosed)
                    {
                        string notification = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            version = LobbyMessageHandler.ProtocolVersion,
                            type = "PLAYER_DISCONNECTED",
                            requestId = (string?)null,
                            payload = new
                            {
                                matchId = match.MatchId,
                                disconnectedSessionId = session.SessionId,
                                disconnectedNickname,
                                reason
                            }
                        });

                        await remainingSession.SendFrameAsync(notification).ConfigureAwait(false);
                    }
                }
            });

        await server.StartAsync(shutdownCts.Token);
    }
    finally
    {
        Console.CancelKeyPress -= cancelHandler;
        AppDomain.CurrentDomain.ProcessExit -= processExitHandler;
    }

    return 0;
}
catch (Exception exception)
{
    logger.LogError("STARTUP", exception);
    return 1;
}
