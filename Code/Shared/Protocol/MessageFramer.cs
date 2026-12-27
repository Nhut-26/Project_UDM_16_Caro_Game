
using System.Buffers.Binary;
using System.Text.Json;

namespace Shared.Protocol;

public static class MessageFramer
{
    public const int HeaderSize = 4;
    public const int MaxBodyLength = 8192;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static byte[] EncodeFrame(MessageEnvelope envelope)
    {
        ValidateEnvelope(envelope);

        byte[] body = JsonSerializer.SerializeToUtf8Bytes(
            envelope,
            JsonOptions
        );

        if (body.Length > MaxBodyLength)
        {
            throw new InvalidDataException("Message body exceeds maximum size.");
        }

        byte[] frame = new byte[HeaderSize + body.Length];

        BinaryPrimitives.WriteUInt32BigEndian(
            frame.AsSpan(0, HeaderSize),
            (uint)body.Length
        );

        body.CopyTo(frame.AsSpan(HeaderSize));

        return frame;
    }

    public static int DecodeHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length != HeaderSize)
        {
            throw new ArgumentException(
                "Header must contain exactly 4 bytes.",
                nameof(header)
            );
        }

        uint bodyLength = BinaryPrimitives.ReadUInt32BigEndian(header);

        if (bodyLength == 0 || bodyLength > MaxBodyLength)
        {
            throw new InvalidDataException("Invalid message body length.");
        }

        return (int)bodyLength;
    }


    public static void ValidateEnvelope(MessageEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (envelope.Version != 1)
        {
            throw new InvalidDataException(ProtocolErrorCodes.UnsupportedVersion);
        }

        if (string.IsNullOrWhiteSpace(envelope.Type))
        {
            throw new InvalidDataException("Message type is required.");
        }

        bool requiresRequestId =
            envelope.Type.EndsWith("_REQUEST", StringComparison.Ordinal)
            || envelope.Type.EndsWith("_RESPONSE", StringComparison.Ordinal);

        if (requiresRequestId && string.IsNullOrWhiteSpace(envelope.RequestId))
        {
            throw new InvalidDataException("Request ID is required.");
        }

        if (envelope.Payload.ValueKind is JsonValueKind.Undefined
            or JsonValueKind.Null)
        {
            throw new InvalidDataException("Message payload is required.");
        }
    }

    private static bool IsServerPushMessage(string type)
    {
        return type is
            ProtocolMessageTypes.GameStarted or
            ProtocolMessageTypes.OpponentMoved or
            ProtocolMessageTypes.GameOver or
            ProtocolMessageTypes.PlayerDisconnected;
    }
}

