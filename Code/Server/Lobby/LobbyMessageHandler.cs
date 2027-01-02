using System.Text.Json;
using Server.Logging;
using Server.Networking;
using Shared.Messages;
using Shared.Protocol;

namespace Server.Lobby;

public sealed class LobbyMessageHandler
{
    public const int ProtocolVersion = 1;

    private readonly LobbyService _lobbyService;
    private readonly InviteService _inviteService;
    private readonly ServerLogger _logger;

    public LobbyMessageHandler(LobbyService lobbyService, InviteService inviteService, ServerLogger logger)
    {
        ArgumentNullException.ThrowIfNull(lobbyService);
        ArgumentNullException.ThrowIfNull(inviteService);
        ArgumentNullException.ThrowIfNull(logger);

        _lobbyService = lobbyService;
        _inviteService = inviteService;
        _logger = logger;
    }

    public async Task HandleAsync(ClientSession session, string rawMessage, CancellationToken cancellationToken)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(rawMessage);
        }
        catch (JsonException)
        {
            await SendErrorAsync(session, null, "INVALID_JSON", "Message must be a valid JSON object.", cancellationToken).ConfigureAwait(false);
            return;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                await SendErrorAsync(session, null, "INVALID_ENVELOPE", "Message root must be a JSON object.", cancellationToken).ConfigureAwait(false);
                return;
            }

            TryGetString(root, "requestId", out string? requestId);

            if (!TryGetInt(root, "version", out int version) || version != ProtocolVersion)
            {
                await SendErrorAsync(session, requestId, "UNSUPPORTED_VERSION", $"Protocol version {ProtocolVersion} is required.", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!TryGetString(root, "type", out string? messageType) || string.IsNullOrWhiteSpace(messageType))
            {
                await SendErrorAsync(session, requestId, "INVALID_ENVELOPE", "Message 'type' field is required.", cancellationToken).ConfigureAwait(false);
                return;
            }

            string normalizedType = messageType.Trim().ToUpperInvariant();
            if (normalizedType.EndsWith("_REQUEST", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(requestId))
            {
                await SendErrorAsync(session, null, "INVALID_ENVELOPE", "Request ID is required for request messages.", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!root.TryGetProperty("payload", out JsonElement payload) || payload.ValueKind != JsonValueKind.Object)
            {
                await SendErrorAsync(session, requestId, "INVALID_ENVELOPE", "Message 'payload' object is required.", cancellationToken).ConfigureAwait(false);
                return;
            }

            // Chỉ validate những Lobby Request đã được hỗ trợ.
            if (normalizedType is
                LobbyMessages.JoinLobbyRequest or
                LobbyMessages.ListOnlineRequest or
                LobbyMessages.ListMatchesRequest or
                LobbyMessages.SendInviteRequest or
                LobbyMessages.AcceptInviteRequest or
                LobbyMessages.RejectInviteRequest)
            {
                var envelope = new MessageEnvelope
                {
                    Version = version,
                    Type = normalizedType,
                    RequestId = requestId,
                    Payload = payload
                };

                try
                {
                    LobbyMessages.ValidateLobbyMessage(envelope);
                }
                catch (InvalidDataException ex)
                {
                    _logger.LogError(
                        "PROTOCOL",
                        $"Invalid lobby message: {ex.Message}",
                        session.SessionId);

                    await SendErrorAsync(
                        session,
                        requestId,
                        "INVALID_LOBBY_MESSAGE",
                        ex.Message,
                        cancellationToken).ConfigureAwait(false);

                    return;
                }
            }

            switch (normalizedType)
            {
                case "JOIN_LOBBY_REQUEST":
                    await HandleJoinLobbyAsync(session, requestId, payload, cancellationToken).ConfigureAwait(false);
                    break;

                case "LIST_ONLINE_REQUEST":
                    await HandleListOnlineAsync(session, requestId, cancellationToken).ConfigureAwait(false);
                    break;

                case "LIST_MATCHES_REQUEST":
                    await HandleListMatchesAsync(session, requestId, cancellationToken).ConfigureAwait(false);
                    break;

                case "SEND_INVITE_REQUEST":
                    await HandleSendInviteAsync(session, requestId, payload, cancellationToken).ConfigureAwait(false);
                    break;

                case "ACCEPT_INVITE_REQUEST":
                    await HandleAcceptInviteAsync(session, requestId, payload, cancellationToken).ConfigureAwait(false);
                    break;

                case "REJECT_INVITE_REQUEST":
                    await HandleRejectInviteAsync(session, requestId, payload, cancellationToken).ConfigureAwait(false);
                    break;

                default:
                    _logger.LogError("PROTOCOL", $"Unsupported message type '{normalizedType}'.", session.SessionId);
                    await SendErrorAsync(session, requestId, "UNKNOWN_MESSAGE_TYPE", $"Unsupported message type '{normalizedType}'.", cancellationToken).ConfigureAwait(false);
                    break;
            }
        }
    }

    private async Task HandleJoinLobbyAsync(ClientSession session, string? requestId, JsonElement payload, CancellationToken cancellationToken)
    {
        TryGetString(payload, "nickname", out string? nickname);
        LobbyJoinResult result = _lobbyService.JoinLobbyByNickname(session.SessionId, nickname, session);

        if (!result.Success || result.Player is null)
        {
            await SendErrorAsync(session, requestId, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendEnvelopeAsync(
            session,
            "JOIN_LOBBY_RESPONSE",
            requestId,
            new
            {
                sessionId = result.Player.SessionId,
                nickname = result.Player.Nickname,
                status = result.Player.Status.ToString()
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleListOnlineAsync(ClientSession session, string? requestId, CancellationToken cancellationToken)
    {
        IReadOnlyList<OnlinePlayerInfo> players = _lobbyService.ListOnlinePlayers();
        await SendEnvelopeAsync(
            session,
            "LIST_ONLINE_RESPONSE",
            requestId,
            new
            {
                players = players.Select(player => new
                {
                    sessionId = player.SessionId,
                    nickname = player.Nickname,
                    status = player.Status.ToString(),
                    joinedAt = player.JoinedAt
                })
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleListMatchesAsync(ClientSession session, string? requestId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ActiveMatchInfo> matches = _lobbyService.ListActiveMatches();
        await SendEnvelopeAsync(
            session,
            "LIST_MATCHES_RESPONSE",
            requestId,
            new
            {
                matches = matches.Select(match => new
                {
                    matchId = match.MatchId,
                    playerXSessionId = match.PlayerXSessionId,
                    playerXNickname = match.PlayerXNickname,
                    playerOSessionId = match.PlayerOSessionId,
                    playerONickname = match.PlayerONickname,
                    boardSize = match.BoardSize,
                    status = match.Status,
                    spectatorCount = match.SpectatorCount,
                    startedAt = match.StartedAt
                })
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleSendInviteAsync(ClientSession session, string? requestId, JsonElement payload, CancellationToken cancellationToken)
    {
        TryGetString(payload, "targetSessionId", out string? targetSessionId);
        int boardSize = TryGetInt(payload, "boardSize", out int parsedBoardSize) ? parsedBoardSize : 0;

        InviteActionResult result = await _inviteService.SendInviteAsync(
            session.SessionId,
            targetSessionId ?? string.Empty,
            boardSize,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Invite is null)
        {
            await SendErrorAsync(session, requestId, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendEnvelopeAsync(
            session,
            "SEND_INVITE_RESPONSE",
            requestId,
            new
            {
                inviteId = result.Invite.InviteId,
                toSessionId = result.Invite.TargetSessionId,
                toNickname = result.Invite.TargetNickname,
                boardSize = result.Invite.BoardSize,
                expiresAt = result.Invite.ExpiresAt
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleAcceptInviteAsync(ClientSession session, string? requestId, JsonElement payload, CancellationToken cancellationToken)
    {
        TryGetString(payload, "inviteId", out string? inviteId);

        InviteActionResult result = await _inviteService.AcceptInviteAsync(
            inviteId ?? string.Empty,
            session.SessionId,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Invite is null || result.Match is null)
        {
            await SendErrorAsync(session, requestId, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendEnvelopeAsync(
            session,
            "ACCEPT_INVITE_RESPONSE",
            requestId,
            new
            {
                inviteId = result.Invite.InviteId,
                matchId = result.Match.MatchId,
                boardSize = result.Match.BoardSize,
                playerXSessionId = result.Match.PlayerXSessionId,
                playerXNickname = result.Match.PlayerXNickname,
                playerOSessionId = result.Match.PlayerOSessionId,
                playerONickname = result.Match.PlayerONickname
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleRejectInviteAsync(ClientSession session, string? requestId, JsonElement payload, CancellationToken cancellationToken)
    {
        TryGetString(payload, "inviteId", out string? inviteId);

        InviteActionResult result = await _inviteService.RejectInviteAsync(
            inviteId ?? string.Empty,
            session.SessionId,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success || result.Invite is null)
        {
            await SendErrorAsync(session, requestId, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendEnvelopeAsync(
            session,
            "REJECT_INVITE_RESPONSE",
            requestId,
            new
            {
                inviteId = result.Invite.InviteId,
                fromSessionId = result.Invite.SenderSessionId,
                fromNickname = result.Invite.SenderNickname,
                toSessionId = result.Invite.TargetSessionId,
                toNickname = result.Invite.TargetNickname
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static Task SendErrorAsync(ClientSession session, string? requestId, string code, string message, CancellationToken cancellationToken)
    {
        return SendEnvelopeAsync(
            session,
            "ERROR",
            requestId,
            new
            {
                code,
                message
            },
            cancellationToken);
    }

    private static Task SendEnvelopeAsync(ClientSession session, string type, string? requestId, object payload, CancellationToken cancellationToken)
    {
        if (session.IsClosed)
        {
            return Task.CompletedTask;
        }

        string jsonEnvelope = JsonSerializer.Serialize(new
        {
            version = ProtocolVersion,
            type,
            requestId,
            payload
        });

        return session.SendFrameAsync(jsonEnvelope, cancellationToken);
    }

    private static bool TryGetString(JsonElement root, string propertyName, out string? value)
    {
        if (root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String)
        {
            value = element.GetString();
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryGetInt(JsonElement root, string propertyName, out int value)
    {
        if (root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
        {
            return true;
        }

        value = 0;
        return false;
    }
}
