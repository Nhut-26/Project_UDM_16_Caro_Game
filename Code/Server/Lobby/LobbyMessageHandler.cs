using System.Text.Json;
using Server.Logging;
using Server.Networking;

namespace Server.Lobby;

public sealed class LobbyMessageHandler
{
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
            await SendErrorAsync(session, "INVALID_JSON", "Message must be a valid JSON object.", cancellationToken).ConfigureAwait(false);
            return;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                await SendErrorAsync(session, "INVALID_MESSAGE", "Message root must be a JSON object.", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!TryGetString(document.RootElement, "type", out string? messageType) || string.IsNullOrWhiteSpace(messageType))
            {
                await SendErrorAsync(session, "MISSING_TYPE", "Message 'type' field is required.", cancellationToken).ConfigureAwait(false);
                return;
            }

            string normalizedType = messageType.Trim().ToUpperInvariant();
            switch (normalizedType)
            {
                case "JOIN_LOBBY":
                    await HandleJoinLobbyAsync(session, document.RootElement, cancellationToken).ConfigureAwait(false);
                    break;

                case "LIST_ONLINE":
                    await HandleListOnlineAsync(session, cancellationToken).ConfigureAwait(false);
                    break;

                case "LIST_MATCHES":
                    await HandleListMatchesAsync(session, cancellationToken).ConfigureAwait(false);
                    break;

                case "SEND_INVITE":
                    await HandleSendInviteAsync(session, document.RootElement, cancellationToken).ConfigureAwait(false);
                    break;

                case "ACCEPT_INVITE":
                    await HandleAcceptInviteAsync(session, document.RootElement, cancellationToken).ConfigureAwait(false);
                    break;

                case "REJECT_INVITE":
                    await HandleRejectInviteAsync(session, document.RootElement, cancellationToken).ConfigureAwait(false);
                    break;

                default:
                    _logger.LogError("PROTOCOL", $"Unsupported message type '{normalizedType}'.", session.SessionId);
                    await SendErrorAsync(session, "UNKNOWN_TYPE", $"Unsupported message type '{normalizedType}'.", cancellationToken).ConfigureAwait(false);
                    break;
            }
        }
    }

    private async Task HandleJoinLobbyAsync(ClientSession session, JsonElement root, CancellationToken cancellationToken)
    {
        TryGetString(root, "nickname", out string? nickname);
        LobbyJoinResult result = _lobbyService.JoinLobbyByNickname(session.SessionId, nickname, session);

        if (!result.Success || result.Player is null)
        {
            await SendErrorAsync(session, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendJsonAsync(
            session,
            new
            {
                type = "JOIN_LOBBY_OK",
                sessionId = result.Player.SessionId,
                nickname = result.Player.Nickname,
                status = result.Player.Status.ToString()
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task HandleListOnlineAsync(ClientSession session, CancellationToken cancellationToken)
    {
        IReadOnlyList<OnlinePlayerInfo> players = _lobbyService.ListOnlinePlayers();
        await SendJsonAsync(
            session,
            new
            {
                type = "ONLINE_PLAYERS",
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

    private async Task HandleListMatchesAsync(ClientSession session, CancellationToken cancellationToken)
    {
        IReadOnlyList<ActiveMatchInfo> matches = _lobbyService.ListActiveMatches();
        await SendJsonAsync(
            session,
            new
            {
                type = "ACTIVE_MATCHES",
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

    private async Task HandleSendInviteAsync(ClientSession session, JsonElement root, CancellationToken cancellationToken)
    {
        TryGetString(root, "targetSessionId", out string? targetSessionId);
        int boardSize = TryGetInt(root, "boardSize", out int parsedBoardSize) ? parsedBoardSize : 0;

        InviteActionResult result = await _inviteService.SendInviteAsync(
            session.SessionId,
            targetSessionId ?? string.Empty,
            boardSize,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            await SendErrorAsync(session, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task HandleAcceptInviteAsync(ClientSession session, JsonElement root, CancellationToken cancellationToken)
    {
        TryGetString(root, "inviteId", out string? inviteId);

        InviteActionResult result = await _inviteService.AcceptInviteAsync(
            inviteId ?? string.Empty,
            session.SessionId,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            await SendErrorAsync(session, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task HandleRejectInviteAsync(ClientSession session, JsonElement root, CancellationToken cancellationToken)
    {
        TryGetString(root, "inviteId", out string? inviteId);

        InviteActionResult result = await _inviteService.RejectInviteAsync(
            inviteId ?? string.Empty,
            session.SessionId,
            cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            await SendErrorAsync(session, result.ErrorCode, result.Message, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Task SendErrorAsync(ClientSession session, string code, string message, CancellationToken cancellationToken)
    {
        return SendJsonAsync(
            session,
            new
            {
                type = "ERROR",
                code,
                message
            },
            cancellationToken);
    }

    private static Task SendJsonAsync(ClientSession session, object payload, CancellationToken cancellationToken)
    {
        if (session.IsClosed)
        {
            return Task.CompletedTask;
        }

        string jsonLine = JsonSerializer.Serialize(payload);
        return session.SendLineAsync(jsonLine, cancellationToken);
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
