
using System.Text.Json;

using Shared.Protocol;

namespace Shared.Messages;

public static class LobbyMessages
{
    public const int MaxNicknameLength = 24;

    // Board sizes được phép
    private static readonly HashSet<int> AllowedBoardSizes =
        new() { 13, 15, 19, 22 };

    // Lobby requests
public const string JoinLobbyRequest = "JOIN_LOBBY_REQUEST";
public const string ListOnlineRequest = "LIST_ONLINE_REQUEST";
public const string ListMatchesRequest = "LIST_MATCHES_REQUEST";
public const string SendInviteRequest = "SEND_INVITE_REQUEST";
public const string AcceptInviteRequest = "ACCEPT_INVITE_REQUEST";
public const string RejectInviteRequest = "REJECT_INVITE_REQUEST";

// Lobby responses
public const string JoinLobbyResponse = "JOIN_LOBBY_RESPONSE";
public const string ListOnlineResponse = "LIST_ONLINE_RESPONSE";
public const string ListMatchesResponse = "LIST_MATCHES_RESPONSE";
public const string SendInviteResponse = "SEND_INVITE_RESPONSE";
public const string AcceptInviteResponse = "ACCEPT_INVITE_RESPONSE";
public const string RejectInviteResponse = "REJECT_INVITE_RESPONSE";

// Invitation events
public const string InviteReceived = "INVITE_RECEIVED";
public const string InviteAccepted = "INVITE_ACCEPTED";
public const string InviteRejected = "INVITE_REJECTED";
public const string InviteCancelled = "INVITE_CANCELLED";

public static bool ValidateBoardSize(int boardSize)
{
    return AllowedBoardSizes.Contains(boardSize);
}

public static void ValidateLobbyMessage(MessageEnvelope envelope)
{
    ArgumentNullException.ThrowIfNull(envelope);

    if (envelope.Payload.ValueKind != JsonValueKind.Object)
    {
        throw new InvalidDataException(
            "Lobby message payload must be a JSON object.");
    }

    JsonElement payload = envelope.Payload;

    switch (envelope.Type)
    {
        case JoinLobbyRequest:
            ValidateNickname(payload);
            break;

        case ListOnlineRequest:
        case ListMatchesRequest:
            // Hai request này không yêu cầu trường dữ liệu.
            break;

        case SendInviteRequest:
            ValidateRequiredString(payload, "targetSessionId");

            int boardSize = GetRequiredInt(payload, "boardSize");
            if (!ValidateBoardSize(boardSize))
            {
                throw new InvalidDataException(
                    "Board size must be 13, 15, 19 or 22.");
            }
            break;

        case AcceptInviteRequest:
        case RejectInviteRequest:
            ValidateRequiredString(payload, "inviteId");
            break;

        default:
            throw new InvalidDataException(
                $"Unsupported lobby request type: '{envelope.Type}'.");
    }
}

private static void ValidateNickname(JsonElement payload)
{
    string nickname = GetRequiredString(payload, "nickname").Trim();

    if (nickname.Length == 0)
    {
        throw new InvalidDataException(
            "Nickname must not be empty.");
    }

    if (nickname.Length > MaxNicknameLength)
    {
        throw new InvalidDataException(
            $"Nickname must not exceed {MaxNicknameLength} characters.");
    }

    foreach (char character in nickname)
    {
        if (char.IsControl(character))
        {
            throw new InvalidDataException(
                "Nickname contains invalid characters.");
        }
    }
}

private static void ValidateRequiredString(
    JsonElement payload,
    string propertyName)
{
    _ = GetRequiredString(payload, propertyName);
}

private static string GetRequiredString(
    JsonElement payload,
    string propertyName)
{
    if (!payload.TryGetProperty(propertyName, out JsonElement value) ||
        value.ValueKind != JsonValueKind.String)
    {
        throw new InvalidDataException(
            $"Payload field '{propertyName}' must be a string.");
    }

    string? result = value.GetString();

    if (string.IsNullOrWhiteSpace(result))
    {
        throw new InvalidDataException(
            $"Payload field '{propertyName}' must not be empty.");
    }

    return result;
}

private static int GetRequiredInt(
    JsonElement payload,
    string propertyName)
{
    if (!payload.TryGetProperty(propertyName, out JsonElement value) ||
        value.ValueKind != JsonValueKind.Number ||
        !value.TryGetInt32(out int result))
    {
        throw new InvalidDataException(
            $"Payload field '{propertyName}' must be an integer.");
    }

    return result;
}
}
