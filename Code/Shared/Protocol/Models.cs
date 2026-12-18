
using System.Text.Json;

namespace Shared.Protocol;

public sealed class MessageEnvelope
{
    public int Version { get; set; } = 1;

    public string Type { get; set; } = string.Empty;

    public string? RequestId { get; set; };

    public JsonElement Payload { get; set; }
}

public sealed class ErrorPayload
{
    public string Code { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;
}
