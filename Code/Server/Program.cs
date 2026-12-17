using Server.Configuration;
using Server.Logging;

ServerLogger logger = new();

try
{
    ServerOptions options = ServerOptions.Load(args);
    logger.LogServerInfo($"Configuration loaded: bind={options.BindIp}:{options.Port} timeout={options.SessionTimeoutSeconds}s maxBytes={options.MaxMessageBytes}");
    return 0;
}
catch (Exception exception)
{
    logger.LogError("STARTUP", exception);
    return 1;
}
