
using System.Buffers.Binary;
using System.Text.Json;

namespace Shared.Protocol;

public static class MessageFramer
{
    public const int HeaderSize = 4;
    public const int MaxBodyLength = 8192;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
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

    public static async Task<MessageEnvelope?> ReadFrameAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // Đọc header 4 byte.
        byte[] header = new byte[HeaderSize];
        int headerBytesRead = 0;

        while (headerBytesRead < HeaderSize)
        {
            int bytesRead = await stream.ReadAsync(
                header.AsMemory(headerBytesRead),
                cancellationToken);

            if (bytesRead == 0)
            {
                if (headerBytesRead == 0)
                {
                    return null;
                }

                throw new EndOfStreamException(
                    "Connection closed while reading frame header.");
            }

            headerBytesRead += bytesRead;
        }

        // Xác định độ dài body.
        int bodyLength = DecodeHeader(header);

        // Đọc đủ body.
        byte[] body = new byte[bodyLength];
        int bodyBytesRead = 0;

        while (bodyBytesRead < bodyLength)
        {
            int bytesRead = await stream.ReadAsync(
                body.AsMemory(bodyBytesRead),
                cancellationToken);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException(
                    "Connection closed while reading frame body.");
            }

            bodyBytesRead += bytesRead;
        }

        // Deserialize JSON thành MessageEnvelope.
        MessageEnvelope? envelope =
            JsonSerializer.Deserialize<MessageEnvelope>(body, JsonOptions);

        if (envelope is null)
        {
            throw new InvalidDataException("Invalid message envelope.");
        }

        ValidateEnvelope(envelope);

        return envelope;
    }

    public static async Task WriteFrameAsync(
    Stream stream,
    MessageEnvelope envelope,
    CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] frame = EncodeFrame(envelope);

        await stream.WriteAsync(
            frame.AsMemory(),
            cancellationToken);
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

