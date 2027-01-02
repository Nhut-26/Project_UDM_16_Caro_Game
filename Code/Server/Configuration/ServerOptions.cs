using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Server.Configuration;

public sealed class ServerOptions
{
    public string BindIp { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 5000;

    public int SessionTimeoutSeconds { get; set; } = 120;

    public int InviteTimeoutSeconds { get; set; } = 30;

    public int MaxMessageBytes { get; set; } = 8192;

    [JsonIgnore]
    public TimeSpan SessionTimeout => TimeSpan.FromSeconds(SessionTimeoutSeconds);

    [JsonIgnore]
    public TimeSpan InviteTimeout => TimeSpan.FromSeconds(InviteTimeoutSeconds);

    public IPAddress ResolveBindAddress()
    {
        if (!IPAddress.TryParse(BindIp, out IPAddress? address))
        {
            throw new ArgumentException($"Invalid BindIp value: '{BindIp}'.", nameof(BindIp));
        }

        return address;
    }

    public void Validate()
    {
        _ = ResolveBindAddress();

        if (Port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(Port), Port, "Port must be between 1 and 65535.");
        }

        if (SessionTimeoutSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SessionTimeoutSeconds), SessionTimeoutSeconds, "SessionTimeoutSeconds must be greater than 0.");
        }

        if (InviteTimeoutSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(InviteTimeoutSeconds), InviteTimeoutSeconds, "InviteTimeoutSeconds must be greater than 0.");
        }

        if (MaxMessageBytes is < 64 or > 1048576)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxMessageBytes), MaxMessageBytes, "MaxMessageBytes must be between 64 and 1048576.");
        }
    }

    public static ServerOptions Load(string[] args, string? explicitConfigPath = null)
    {
        string? cliConfigPath = ReadCliOption(args, "--config", "-c");
        string? configPath = ResolveConfigPath(cliConfigPath ?? explicitConfigPath);

        ServerOptions options = new();

        if (!string.IsNullOrWhiteSpace(configPath))
        {
            string json = File.ReadAllText(configPath);
            ServerOptions? loaded = JsonSerializer.Deserialize<ServerOptions>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (loaded is not null)
            {
                options = loaded;
            }
        }

        ApplyEnvironmentOverrides(options);
        ApplyCliOverrides(options, args);
        options.Validate();

        return options;
    }

    private static string? ResolveConfigPath(string? requestedPath)
    {
        if (!string.IsNullOrWhiteSpace(requestedPath))
        {
            string fullRequestedPath = Path.GetFullPath(requestedPath);
            if (!File.Exists(fullRequestedPath))
            {
                throw new FileNotFoundException("Server configuration file was not found.", fullRequestedPath);
            }

            return fullRequestedPath;
        }

        string? envConfigPath = Environment.GetEnvironmentVariable("CARO_CONFIG_PATH");
        if (!string.IsNullOrWhiteSpace(envConfigPath))
        {
            string fullEnvPath = Path.GetFullPath(envConfigPath);
            if (!File.Exists(fullEnvPath))
            {
                throw new FileNotFoundException("Server configuration file from CARO_CONFIG_PATH was not found.", fullEnvPath);
            }

            return fullEnvPath;
        }

        string workingDirectoryCandidate = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
        if (File.Exists(workingDirectoryCandidate))
        {
            return workingDirectoryCandidate;
        }

        string baseDirectoryCandidate = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (File.Exists(baseDirectoryCandidate))
        {
            return baseDirectoryCandidate;
        }

        return null;
    }

    private static void ApplyEnvironmentOverrides(ServerOptions options)
    {
        string? envBindIp = Environment.GetEnvironmentVariable("CARO_BIND_IP");
        if (!string.IsNullOrWhiteSpace(envBindIp))
        {
            options.BindIp = envBindIp.Trim();
        }

        string? envPort = Environment.GetEnvironmentVariable("CARO_PORT");
        if (!string.IsNullOrWhiteSpace(envPort))
        {
            if (!int.TryParse(envPort, out int parsedPort))
            {
                throw new ArgumentException("CARO_PORT must be a valid integer.");
            }

            options.Port = parsedPort;
        }

        string? envTimeout = Environment.GetEnvironmentVariable("CARO_TIMEOUT_SECONDS");
        if (!string.IsNullOrWhiteSpace(envTimeout))
        {
            if (!int.TryParse(envTimeout, out int parsedTimeout))
            {
                throw new ArgumentException("CARO_TIMEOUT_SECONDS must be a valid integer.");
            }

            options.SessionTimeoutSeconds = parsedTimeout;
        }
    }

    private static void ApplyCliOverrides(ServerOptions options, string[] args)
    {
        string? cliBindIp = ReadCliOption(args, "--ip", "--bind-ip");
        if (!string.IsNullOrWhiteSpace(cliBindIp))
        {
            options.BindIp = cliBindIp.Trim();
        }

        string? cliPort = ReadCliOption(args, "--port", "-p");
        if (!string.IsNullOrWhiteSpace(cliPort))
        {
            if (!int.TryParse(cliPort, out int parsedPort))
            {
                throw new ArgumentException("CLI option --port must be a valid integer.");
            }

            options.Port = parsedPort;
        }

        string? cliTimeout = ReadCliOption(args, "--timeout", "-t");
        if (!string.IsNullOrWhiteSpace(cliTimeout))
        {
            if (!int.TryParse(cliTimeout, out int parsedTimeout))
            {
                throw new ArgumentException("CLI option --timeout must be a valid integer.");
            }

            options.SessionTimeoutSeconds = parsedTimeout;
        }

        string? cliInviteTimeout = ReadCliOption(args, "--invite-timeout");
        if (!string.IsNullOrWhiteSpace(cliInviteTimeout))
        {
            if (!int.TryParse(cliInviteTimeout, out int parsedInviteTimeout))
            {
                throw new ArgumentException("CLI option --invite-timeout must be a valid integer.");
            }

            options.InviteTimeoutSeconds = parsedInviteTimeout;
        }
    }

    private static string? ReadCliOption(string[] args, params string[] names)
    {
        for (int index = 0; index < args.Length; index++)
        {
            foreach (string name in names)
            {
                if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase))
                {
                    if (index + 1 >= args.Length)
                    {
                        throw new ArgumentException($"Missing value for CLI option '{name}'.");
                    }

                    return args[index + 1];
                }
            }
        }

        return null;
    }
}
