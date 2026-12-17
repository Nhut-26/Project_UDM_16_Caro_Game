using System.Globalization;
using System.Text.RegularExpressions;

namespace Server.Logging;

public sealed partial class ServerLogger
{
    private readonly TextWriter _writer;
    private readonly Lock _writeLock = new();

    public ServerLogger(TextWriter? writer = null)
    {
        _writer = writer ?? Console.Out;
    }

    public void LogServerInfo(string message)
    {
        WriteEntry("INFO", "SERVER", Sanitize(message));
    }

    public void LogConnected(string sessionId, string remoteEndpoint, int activeSessions)
    {
        string details = $"session={SanitizeToken(sessionId)} endpoint={SanitizeToken(remoteEndpoint)} active={activeSessions}";
        WriteEntry("INFO", "CONNECT", details);
    }

    public void LogDisconnected(string sessionId, string remoteEndpoint, string reason, int activeSessions)
    {
        string details = $"session={SanitizeToken(sessionId)} endpoint={SanitizeToken(remoteEndpoint)} reason=\"{Sanitize(reason)}\" active={activeSessions}";
        WriteEntry("INFO", "DISCONNECT", details);
    }

    public void LogError(string scope, Exception exception, string? sessionId = null)
    {
        string normalizedScope = string.IsNullOrWhiteSpace(scope) ? "SERVER" : SanitizeToken(scope).ToUpperInvariant();
        string sessionPrefix = string.IsNullOrWhiteSpace(sessionId) ? string.Empty : $"session={SanitizeToken(sessionId)} ";
        string details = $"{sessionPrefix}type={exception.GetType().Name} message=\"{Sanitize(exception.Message)}\"";
        WriteEntry("ERROR", normalizedScope, details);
    }

    public void LogError(string scope, string message, string? sessionId = null)
    {
        string normalizedScope = string.IsNullOrWhiteSpace(scope) ? "SERVER" : SanitizeToken(scope).ToUpperInvariant();
        string sessionPrefix = string.IsNullOrWhiteSpace(sessionId) ? string.Empty : $"session={SanitizeToken(sessionId)} ";
        string details = $"{sessionPrefix}message=\"{Sanitize(message)}\"";
        WriteEntry("ERROR", normalizedScope, details);
    }

    public static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        string singleLine = ControlCharactersRegex().Replace(input, " ").Trim();
        string jsonRedacted = JsonSensitiveFieldRegex().Replace(singleLine, "$1\"[REDACTED]\"");
        string authSchemeRedacted = AuthSchemeRegex().Replace(jsonRedacted, "$1 [REDACTED]");
        string keyValueRedacted = KeyValueSensitiveRegex().Replace(authSchemeRedacted, "$1$2[REDACTED]");
        return keyValueRedacted.Replace("\"", "'");
    }

    private static string SanitizeToken(string? value)
    {
        string sanitized = Sanitize(value);
        return string.IsNullOrWhiteSpace(sanitized) ? "unknown" : sanitized.Replace(" ", "_");
    }

    private void WriteEntry(string level, string category, string details)
    {
        string timestamp = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);
        string line = $"[{timestamp}] [{level}] [{category}] {details}";

        lock (_writeLock)
        {
            _writer.WriteLine(line);
            _writer.Flush();
        }
    }

    [GeneratedRegex(@"[\r\n\t]+")]
    private static partial Regex ControlCharactersRegex();

    [GeneratedRegex("(?i)(\"(?:password|passwd|pwd|secret|access_?token|refresh_?token|reconnect_?token|session_?token|token|api_?key|private_?key|authorization|credentials?)\"\\s*:\\s*)(\"[^\"]*\"|[^,\\}\\s]+)")]
    private static partial Regex JsonSensitiveFieldRegex();

    [GeneratedRegex(@"(?i)\b(Bearer|Basic)\s+[A-Za-z0-9._~+/=-]+")]
    private static partial Regex AuthSchemeRegex();

    [GeneratedRegex("(?i)\\b(password|passwd|pwd|secret|access_?token|refresh_?token|reconnect_?token|session_?token|token|api_?key|private_?key|authorization|credentials?)\\b\\s*([=:])(?!\\s*(?:Bearer|Basic)\\s+\\[REDACTED\\])\\s*(\"[^\"]*\"|'[^']*'|[^\\s,;'\"\\)\\]]+)")]
    private static partial Regex KeyValueSensitiveRegex();
}
