using Server.Configuration;
using Server.Logging;
using Server.Networking;

ServerLogger logger = new();

try
{
    ServerOptions options = ServerOptions.Load(args);
    logger.LogServerInfo(
        $"Configuration loaded: bind={options.BindIp}:{options.Port} timeout={options.SessionTimeoutSeconds}s maxBytes={options.MaxMessageBytes}");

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
        await using SocketServer server = new(options, logger);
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
