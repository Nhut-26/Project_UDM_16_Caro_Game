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
            async (session, _) =>
            {
                await inviteService.CancelInvitesForSessionAsync(session.SessionId).ConfigureAwait(false);
                lobbyService.RemovePlayerBySession(session.SessionId);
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
