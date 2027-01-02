
using System.Buffers.Binary;
using System.Text.Json;
using Shared.Protocol;
using Shared.Messages;

namespace Shared.Tests;

public class MessageFramerTests
{
    private static MessageEnvelope CreateEnvelope()
    {
        using JsonDocument document = JsonDocument.Parse(
            """{"nickname":"Player1"}"""
        );

        return new MessageEnvelope
        {
            Version = 1,
            Type = "JOIN_LOBBY_REQUEST",
            RequestId = "req-001",
            Payload = document.RootElement.Clone()
        };
    }

    [Fact]
    public void EncodeFrame_ShouldCreateCorrectLengthPrefix()
    {
        // Arrange
        MessageEnvelope envelope = CreateEnvelope();

        // Act
        byte[] frame = MessageFramer.EncodeFrame(envelope);

        // Assert
        Assert.True(frame.Length > MessageFramer.HeaderSize);

        int bodyLength = MessageFramer.DecodeHeader(
            frame.AsSpan(0, MessageFramer.HeaderSize)
        );

        Assert.Equal(
            frame.Length - MessageFramer.HeaderSize,
            bodyLength
        );
    }

    [Fact]
    public void DecodeHeader_ShouldRejectInvalidLength()
    {
        // Arrange: độ dài body bằng 0
        byte[] header = new byte[MessageFramer.HeaderSize];

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => MessageFramer.DecodeHeader(header)
        );
    }

    [Fact]
    public void DecodeHeader_ShouldRejectHeaderWithWrongSize()
    {
        // Arrange
        byte[] header = new byte[3];

        // Act & Assert
        Assert.Throws<ArgumentException>(
            () => MessageFramer.DecodeHeader(header)
        );
    }


    [Fact]
    public async Task ReadFrameAsync_ShouldReadFrameWhenDataIsSplitIntoChunks()
    {
        // Arrange
        MessageEnvelope envelope = CreateEnvelope();
        byte[] frame = MessageFramer.EncodeFrame(envelope);

        // Mỗi lần Stream chỉ trả về tối đa 2 byte
        using ChunkedReadStream stream = new(frame, 2);

        // Act
        MessageEnvelope? result = await MessageFramer.ReadFrameAsync(stream);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(envelope.Version, result.Version);
        Assert.Equal(envelope.Type, result.Type);
        Assert.Equal(envelope.RequestId, result.RequestId);
        Assert.Equal(
            envelope.Payload.GetProperty("nickname").GetString(),
            result.Payload.GetProperty("nickname").GetString()
        );
    }

    [Fact]
    public async Task ReadFrameAsync_ShouldReadMultipleCoalescedFramesSeparately()
    {
        // Arrange
        MessageEnvelope firstEnvelope = CreateEnvelope();

        using JsonDocument document = JsonDocument.Parse(
            """{"nickname":"Player2"}"""
        );

        MessageEnvelope secondEnvelope = new()
        {
            Version = 1,
            Type = "JOIN_LOBBY_REQUEST",
            RequestId = "req-002",
            Payload = document.RootElement.Clone()
        };

        byte[] firstFrame = MessageFramer.EncodeFrame(firstEnvelope);
        byte[] secondFrame = MessageFramer.EncodeFrame(secondEnvelope);

        byte[] combinedFrames = firstFrame.Concat(secondFrame).ToArray();

        using MemoryStream stream = new(combinedFrames);

        // Act
        MessageEnvelope? firstResult =
            await MessageFramer.ReadFrameAsync(stream);

        MessageEnvelope? secondResult =
            await MessageFramer.ReadFrameAsync(stream);

        // Assert
        Assert.NotNull(firstResult);
        Assert.NotNull(secondResult);

        Assert.Equal("req-001", firstResult.RequestId);
        Assert.Equal("req-002", secondResult.RequestId);

        Assert.Equal(
            "Player1",
            firstResult.Payload.GetProperty("nickname").GetString()
        );

        Assert.Equal(
            "Player2",
            secondResult.Payload.GetProperty("nickname").GetString()
        );

        Assert.Equal(stream.Length, stream.Position);
    }

    [Fact]
    public async Task ReadFrameAsync_ShouldThrowWhenHeaderIsIncomplete()
    {
        // Arrange: Header chỉ có 2/4 byte
        byte[] incompleteHeader = { 0x00, 0x00 };

        using MemoryStream stream = new(incompleteHeader);

        // Act & Assert
        await Assert.ThrowsAsync<EndOfStreamException>(
            () => MessageFramer.ReadFrameAsync(stream)
        );
    }

    [Fact]
    public async Task ReadFrameAsync_ShouldThrowWhenBodyIsIncomplete()
    {
        // Arrange: Header khai báo body dài 5 byte,
        // nhưng thực tế chỉ cung cấp 2 byte.
        byte[] frame =
        {
        0x00, 0x00, 0x00, 0x05,
        0x7B, 0x7D
    };

        using MemoryStream stream = new(frame);

        // Act & Assert
        await Assert.ThrowsAsync<EndOfStreamException>(
            () => MessageFramer.ReadFrameAsync(stream)
        );
    }

    [Fact]
    public async Task ReadFrameAsync_ShouldThrowWhenJsonIsMalformed()
    {
        // Arrange: Body chứa JSON không hợp lệ.
        byte[] invalidJson = System.Text.Encoding.UTF8.GetBytes("{invalid}");

        byte[] frame = new byte[MessageFramer.HeaderSize + invalidJson.Length];

        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(
            frame.AsSpan(0, MessageFramer.HeaderSize),
            (uint)invalidJson.Length
        );

        invalidJson.CopyTo(frame.AsSpan(MessageFramer.HeaderSize));

        using MemoryStream stream = new(frame);

        // Act & Assert
        await Assert.ThrowsAsync<JsonException>(
            () => MessageFramer.ReadFrameAsync(stream)
        );
    }

    [Fact]
    public async Task WriteFrameAsync_ShouldWriteFrameThatCanBeReadBack()
    {
        // Arrange
        MessageEnvelope envelope = CreateEnvelope();

        using MemoryStream stream = new();

        // Act
        await MessageFramer.WriteFrameAsync(stream, envelope);

        // Assert
        Assert.True(stream.Length > MessageFramer.HeaderSize);

        stream.Position = 0;

        MessageEnvelope? result =
            await MessageFramer.ReadFrameAsync(stream);

        Assert.NotNull(result);
        Assert.Equal(envelope.Version, result.Version);
        Assert.Equal(envelope.Type, result.Type);
        Assert.Equal(envelope.RequestId, result.RequestId);

        Assert.Equal(
            "Player1",
            result.Payload.GetProperty("nickname").GetString()
        );
    }

    [Theory]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(19)]
    [InlineData(22)]
    public void ValidateBoardSize_ShouldAcceptAllowedSizes(int boardSize)
    {
        Assert.True(LobbyMessages.ValidateBoardSize(boardSize));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10)]
    [InlineData(14)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(25)]
    [InlineData(30)]
    public void ValidateBoardSize_ShouldRejectInvalidSizes(int boardSize)
    {
        Assert.False(LobbyMessages.ValidateBoardSize(boardSize));
    }

    private static MessageEnvelope CreateLobbyEnvelope(
        string type,
        string jsonPayload)
    {
        using JsonDocument document = JsonDocument.Parse(jsonPayload);

        return new MessageEnvelope
        {
            Version = 1,
            Type = type,
            RequestId = "req-test",
            Payload = document.RootElement.Clone()
        };
    }

    [Theory]
    [InlineData("Player1")]
    [InlineData("Caro_Pro")]
    [InlineData("Nguyen Van A")]
    public void ValidateLobbyMessage_ShouldAcceptValidNickname(string nickname)
    {
        // Arrange
        string json = JsonSerializer.Serialize(new { nickname });

        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.JoinLobbyRequest,
            json
        );

        // Act & Assert
        LobbyMessages.ValidateLobbyMessage(envelope);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ThisNicknameIsDefinitelyTooLong")]
    [InlineData("Player\n1")]
    public void ValidateLobbyMessage_ShouldRejectInvalidNickname(string nickname)
    {
        // Arrange
        string json = JsonSerializer.Serialize(new { nickname });

        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.JoinLobbyRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(19)]
    [InlineData(22)]
    public void ValidateLobbyMessage_ShouldAcceptValidInvite(int boardSize)
    {
        // Arrange
        string json = JsonSerializer.Serialize(new
        {
            targetSessionId = "session-001",
            boardSize
        });

        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.SendInviteRequest,
            json
        );

        // Act & Assert
        LobbyMessages.ValidateLobbyMessage(envelope);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(14)]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(25)]
    public void ValidateLobbyMessage_ShouldRejectInvalidInviteBoardSize(int boardSize)
    {
        // Arrange
        string json = JsonSerializer.Serialize(new
        {
            targetSessionId = "session-001",
            boardSize
        });

        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.SendInviteRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Fact]
    public void ValidateLobbyMessage_ShouldRejectInviteWithoutTargetSessionId()
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.SendInviteRequest,
            """{"boardSize":15}"""
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Fact]
    public void ValidateLobbyMessage_ShouldRejectInviteWithoutBoardSize()
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.SendInviteRequest,
            """{"targetSessionId":"session-001"}"""
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData("LIST_ONLINE_REQUEST")]
    [InlineData("LIST_MATCHES_REQUEST")]
    public void ValidateLobbyMessage_ShouldAcceptRequestsWithoutRequiredFields(
        string messageType)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            messageType,
            "{}"
        );

        // Act & Assert
        LobbyMessages.ValidateLobbyMessage(envelope);
    }

    [Theory]
    [InlineData("ACCEPT_INVITE_REQUEST")]
    [InlineData("REJECT_INVITE_REQUEST")]
    public void ValidateLobbyMessage_ShouldAcceptInviteRequestsWithValidId(
        string messageType)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            messageType,
            """{"inviteId":"invite-001"}"""
        );

        // Act & Assert
        LobbyMessages.ValidateLobbyMessage(envelope);
    }

    [Theory]
    [InlineData("ACCEPT_INVITE_REQUEST")]
    [InlineData("REJECT_INVITE_REQUEST")]
    public void ValidateLobbyMessage_ShouldRejectInviteRequestsWithoutId(
        string messageType)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            messageType,
            "{}"
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Fact]
    public void ValidateLobbyMessage_ShouldRejectUnsupportedMessageType()
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            "UNKNOWN_LOBBY_REQUEST",
            "{}"
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"Player1\"")]
    [InlineData("123")]
    public void ValidateLobbyMessage_ShouldRejectNonObjectPayload(string json)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.JoinLobbyRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"nickname":123}""")]
    public void ValidateLobbyMessage_ShouldRejectMissingOrWrongNicknameType(
        string json)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.JoinLobbyRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData("""{"targetSessionId":"","boardSize":15}""")]
    [InlineData("""{"targetSessionId":123,"boardSize":15}""")]
    [InlineData("""{"targetSessionId":"session-001","boardSize":"15"}""")]
    [InlineData("""{"targetSessionId":"session-001","boardSize":15.5}""")]
    public void ValidateLobbyMessage_ShouldRejectInvalidInviteFieldTypes(
        string json)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.SendInviteRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }

    [Theory]
    [InlineData("""{"inviteId":""}""")]
    [InlineData("""{"inviteId":"   "}""")]
    [InlineData("""{"inviteId":123}""")]
    public void ValidateLobbyMessage_ShouldRejectInvalidInviteId(string json)
    {
        // Arrange
        MessageEnvelope envelope = CreateLobbyEnvelope(
            LobbyMessages.AcceptInviteRequest,
            json
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => LobbyMessages.ValidateLobbyMessage(envelope)
        );
    }
    [Fact]
    public void DecodeHeader_ShouldRejectBodyLengthExceedingMaxBodyLength()
    {
        // Arrange
        byte[] header = new byte[MessageFramer.HeaderSize];

        BinaryPrimitives.WriteUInt32BigEndian(
            header,
            (uint)(MessageFramer.MaxBodyLength + 1)
        );

        // Act & Assert
        Assert.Throws<InvalidDataException>(
            () => MessageFramer.DecodeHeader(header)
        );
    }
    [Fact]
    public async Task ReadFrameAsync_ShouldReturnNullWhenStreamEndsCleanly()
    {
        // Arrange
        using MemoryStream stream = new();

        // Act
        MessageEnvelope? result =
            await MessageFramer.ReadFrameAsync(stream);

        // Assert
        Assert.Null(result);
    }
}


public class ChunkedReadStream : MemoryStream
{
    private readonly int _maxChunkSize;

    public ChunkedReadStream(byte[] data, int maxChunkSize)
        : base(data)
    {
        _maxChunkSize = maxChunkSize;
    }

    public override ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        int limitedLength = Math.Min(buffer.Length, _maxChunkSize);

        return base.ReadAsync(
            buffer[..limitedLength],
            cancellationToken
        );
    }
}
