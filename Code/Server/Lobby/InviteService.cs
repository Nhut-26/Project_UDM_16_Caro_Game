using System.Collections.Concurrent;
using System.Text.Json;
using Server.Logging;
using Server.Networking;

namespace Server.Lobby;

public enum InviteStatus
{
    Pending,
    Accepted,
    Rejected,
    Expired,
    Cancelled
}

public sealed record InviteRecord(
    string InviteId,
    string SenderSessionId,
    string SenderNickname,
    string TargetSessionId,
    string TargetNickname,
    int BoardSize,
    InviteStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset UpdatedAt);

public sealed record InviteActionResult(
    bool Success,
    string ErrorCode,
    string Message,
    InviteRecord? Invite,
    ActiveMatchInfo? Match = null);

public sealed class InviteService
{
    public static readonly IReadOnlySet<int> AllowedBoardSizes = new HashSet<int> { 13, 15, 19, 22 };
    public static readonly TimeSpan DefaultInviteTimeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultCompletedInviteRetention = TimeSpan.FromMinutes(5);

    private readonly LobbyService _lobbyService;
    private readonly ServerLogger _logger;
    private readonly TimeSpan _inviteTimeout;
    private readonly TimeSpan _completedInviteRetention;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, InviteRecord> _invites = new(StringComparer.Ordinal);
    private readonly Lock _inviteLock = new();

    public InviteService(
        LobbyService lobbyService,
        ServerLogger logger,
        TimeSpan? inviteTimeout = null,
        TimeProvider? timeProvider = null,
        TimeSpan? completedInviteRetention = null)
    {
        ArgumentNullException.ThrowIfNull(lobbyService);
        ArgumentNullException.ThrowIfNull(logger);

        TimeSpan resolvedTimeout = inviteTimeout ?? DefaultInviteTimeout;
        if (resolvedTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(inviteTimeout), resolvedTimeout, "Invite timeout must be greater than zero.");
        }

        TimeSpan resolvedRetention = completedInviteRetention ?? DefaultCompletedInviteRetention;
        if (resolvedRetention < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(completedInviteRetention), resolvedRetention, "Completed invite retention cannot be negative.");
        }

        _lobbyService = lobbyService;
        _logger = logger;
        _inviteTimeout = resolvedTimeout;
        _completedInviteRetention = resolvedRetention;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public int TrackedInviteCount => _invites.Count;

    public async Task<InviteActionResult> SendInviteAsync(
        string senderSessionId,
        string targetSessionId,
        int boardSize,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(senderSessionId))
        {
            return new InviteActionResult(false, "INVALID_SESSION", "Sender session is required.", null);
        }

        if (string.IsNullOrWhiteSpace(targetSessionId))
        {
            return new InviteActionResult(false, "TARGET_OFFLINE", "Target player is offline or does not exist.", null);
        }

        if (string.Equals(senderSessionId, targetSessionId, StringComparison.Ordinal))
        {
            return new InviteActionResult(false, "SELF_INVITE", "Cannot invite yourself.", null);
        }

        if (!AllowedBoardSizes.Contains(boardSize))
        {
            return new InviteActionResult(
                false,
                "INVALID_BOARD_SIZE",
                $"Board size {boardSize} is not supported. Allowed sizes: {string.Join(", ", AllowedBoardSizes.Order())}.",
                null);
        }

        InviteRecord invite;
        lock (_inviteLock)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            ExpireElapsedInvitesUnsafe(now);

            if (!_lobbyService.TryGetOnlinePlayer(senderSessionId, out OnlinePlayerInfo? sender) || sender is null)
            {
                return new InviteActionResult(false, "SENDER_NOT_IN_LOBBY", "Join the lobby with a nickname before sending invites.", null);
            }

            if (sender.Status == PlayerStatus.InMatch)
            {
                return new InviteActionResult(false, "SENDER_IN_MATCH", "Cannot send an invite while in an active match.", null);
            }

            if (!_lobbyService.TryGetOnlinePlayer(targetSessionId, out OnlinePlayerInfo? target) || target is null)
            {
                return new InviteActionResult(false, "TARGET_OFFLINE", "Target player is offline.", null);
            }

            if (target.Status == PlayerStatus.InMatch)
            {
                return new InviteActionResult(false, "TARGET_IN_MATCH", $"Player '{target.Nickname}' is currently in a match.", null);
            }

            bool duplicateExists = _invites.Values.Any(existing =>
                existing.Status == InviteStatus.Pending
                && string.Equals(existing.SenderSessionId, senderSessionId, StringComparison.Ordinal)
                && string.Equals(existing.TargetSessionId, targetSessionId, StringComparison.Ordinal));

            if (duplicateExists)
            {
                return new InviteActionResult(false, "DUPLICATE_INVITE", $"An active invite to '{target.Nickname}' is already pending.", null);
            }

            string inviteId = Guid.NewGuid().ToString("N")[..12];
            invite = new InviteRecord(
                inviteId,
                sender.SessionId,
                sender.Nickname,
                target.SessionId,
                target.Nickname,
                boardSize,
                InviteStatus.Pending,
                now,
                now.Add(_inviteTimeout),
                now);

            _invites[inviteId] = invite;
        }

        _logger.LogServerInfo(
            $"Invite sent: id={invite.InviteId} from={invite.SenderNickname}({invite.SenderSessionId}) to={invite.TargetNickname}({invite.TargetSessionId}) board={invite.BoardSize}x{invite.BoardSize}");

        await NotifySessionAsync(
            invite.TargetSessionId,
            new
            {
                type = "INVITE_RECEIVED",
                inviteId = invite.InviteId,
                fromSessionId = invite.SenderSessionId,
                fromNickname = invite.SenderNickname,
                boardSize = invite.BoardSize,
                expiresAt = invite.ExpiresAt
            },
            cancellationToken).ConfigureAwait(false);

        await NotifySessionAsync(
            invite.SenderSessionId,
            new
            {
                type = "INVITE_SENT",
                inviteId = invite.InviteId,
                toSessionId = invite.TargetSessionId,
                toNickname = invite.TargetNickname,
                boardSize = invite.BoardSize,
                expiresAt = invite.ExpiresAt
            },
            cancellationToken).ConfigureAwait(false);

        return new InviteActionResult(true, string.Empty, "Invite sent successfully.", invite);
    }

    public InviteActionResult SendInvite(string senderSessionId, string targetSessionId, int boardSize)
    {
        return SendInviteAsync(senderSessionId, targetSessionId, boardSize).GetAwaiter().GetResult();
    }

    public async Task<InviteActionResult> AcceptInviteAsync(
        string inviteId,
        string responderSessionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(inviteId))
        {
            return new InviteActionResult(false, "INVITE_NOT_FOUND", "InviteId is required.", null);
        }

        InviteRecord acceptedInvite;
        ActiveMatchInfo createdMatch;
        List<InviteRecord> cancelledPeers = new();

        lock (_inviteLock)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            ExpireElapsedInvitesUnsafe(now);

            if (!_invites.TryGetValue(inviteId, out InviteRecord? existing))
            {
                return new InviteActionResult(false, "INVITE_NOT_FOUND", "Invite does not exist.", null);
            }

            if (!string.Equals(existing.TargetSessionId, responderSessionId, StringComparison.Ordinal))
            {
                return new InviteActionResult(false, "NOT_INVITE_TARGET", "Only the invited player can accept this invite.", existing);
            }

            if (existing.Status == InviteStatus.Expired || now >= existing.ExpiresAt)
            {
                InviteRecord expired = existing with { Status = InviteStatus.Expired, UpdatedAt = now };
                _invites[inviteId] = expired;
                return new InviteActionResult(false, "INVITE_EXPIRED", "Invite has expired.", expired);
            }

            if (existing.Status != InviteStatus.Pending)
            {
                return new InviteActionResult(
                    false,
                    "INVITE_ALREADY_PROCESSED",
                    $"Invite was already {existing.Status.ToString().ToLowerInvariant()}.",
                    existing);
            }

            if (!_lobbyService.TryGetOnlinePlayer(existing.SenderSessionId, out OnlinePlayerInfo? sender) || sender is null)
            {
                InviteRecord cancelled = existing with { Status = InviteStatus.Cancelled, UpdatedAt = now };
                _invites[inviteId] = cancelled;
                return new InviteActionResult(false, "SENDER_OFFLINE", "Invite sender is no longer online.", cancelled);
            }

            if (!_lobbyService.TryGetOnlinePlayer(existing.TargetSessionId, out OnlinePlayerInfo? target) || target is null)
            {
                InviteRecord cancelled = existing with { Status = InviteStatus.Cancelled, UpdatedAt = now };
                _invites[inviteId] = cancelled;
                return new InviteActionResult(false, "TARGET_OFFLINE", "Target player is no longer online.", cancelled);
            }

            if (sender.Status == PlayerStatus.InMatch || target.Status == PlayerStatus.InMatch)
            {
                return new InviteActionResult(false, "PLAYER_IN_MATCH", "One of the players is already in a match.", existing);
            }

            acceptedInvite = existing with { Status = InviteStatus.Accepted, UpdatedAt = now };
            _invites[inviteId] = acceptedInvite;

            string matchId = Guid.NewGuid().ToString("N")[..12];
            createdMatch = new ActiveMatchInfo(
                matchId,
                sender.SessionId,
                sender.Nickname,
                target.SessionId,
                target.Nickname,
                acceptedInvite.BoardSize,
                "Playing",
                0,
                now);

            _lobbyService.SetPlayerStatus(sender.SessionId, PlayerStatus.InMatch);
            _lobbyService.SetPlayerStatus(target.SessionId, PlayerStatus.InMatch);
            _lobbyService.RegisterActiveMatch(createdMatch);

            foreach (InviteRecord other in _invites.Values.ToArray())
            {
                if (other.Status != InviteStatus.Pending || string.Equals(other.InviteId, inviteId, StringComparison.Ordinal))
                {
                    continue;
                }

                bool involvesMatchedPlayer =
                    string.Equals(other.SenderSessionId, sender.SessionId, StringComparison.Ordinal)
                    || string.Equals(other.TargetSessionId, sender.SessionId, StringComparison.Ordinal)
                    || string.Equals(other.SenderSessionId, target.SessionId, StringComparison.Ordinal)
                    || string.Equals(other.TargetSessionId, target.SessionId, StringComparison.Ordinal);

                if (involvesMatchedPlayer)
                {
                    InviteRecord cancelledOther = other with { Status = InviteStatus.Cancelled, UpdatedAt = now };
                    _invites[other.InviteId] = cancelledOther;
                    cancelledPeers.Add(cancelledOther);
                }
            }
        }

        _logger.LogServerInfo(
            $"Invite accepted: id={acceptedInvite.InviteId} match={createdMatch.MatchId} board={createdMatch.BoardSize}x{createdMatch.BoardSize}");

        object matchPayload = new
        {
            type = "INVITE_ACCEPTED",
            inviteId = acceptedInvite.InviteId,
            matchId = createdMatch.MatchId,
            boardSize = createdMatch.BoardSize,
            playerXSessionId = createdMatch.PlayerXSessionId,
            playerXNickname = createdMatch.PlayerXNickname,
            playerOSessionId = createdMatch.PlayerOSessionId,
            playerONickname = createdMatch.PlayerONickname
        };

        await NotifySessionAsync(acceptedInvite.SenderSessionId, matchPayload, cancellationToken).ConfigureAwait(false);
        await NotifySessionAsync(acceptedInvite.TargetSessionId, matchPayload, cancellationToken).ConfigureAwait(false);

        foreach (InviteRecord cancelled in cancelledPeers)
        {
            await NotifyCancelledAsync(cancelled, "Player entered another match", cancellationToken).ConfigureAwait(false);
        }

        return new InviteActionResult(true, string.Empty, "Invite accepted.", acceptedInvite, createdMatch);
    }

    public InviteActionResult AcceptInvite(string inviteId, string responderSessionId)
    {
        return AcceptInviteAsync(inviteId, responderSessionId).GetAwaiter().GetResult();
    }

    public async Task<InviteActionResult> RejectInviteAsync(
        string inviteId,
        string responderSessionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(inviteId))
        {
            return new InviteActionResult(false, "INVITE_NOT_FOUND", "InviteId is required.", null);
        }

        InviteRecord rejectedInvite;
        lock (_inviteLock)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            ExpireElapsedInvitesUnsafe(now);

            if (!_invites.TryGetValue(inviteId, out InviteRecord? existing))
            {
                return new InviteActionResult(false, "INVITE_NOT_FOUND", "Invite does not exist.", null);
            }

            if (!string.Equals(existing.TargetSessionId, responderSessionId, StringComparison.Ordinal))
            {
                return new InviteActionResult(false, "NOT_INVITE_TARGET", "Only the invited player can reject this invite.", existing);
            }

            if (existing.Status == InviteStatus.Expired || now >= existing.ExpiresAt)
            {
                InviteRecord expired = existing with { Status = InviteStatus.Expired, UpdatedAt = now };
                _invites[inviteId] = expired;
                return new InviteActionResult(false, "INVITE_EXPIRED", "Invite has expired.", expired);
            }

            if (existing.Status != InviteStatus.Pending)
            {
                return new InviteActionResult(
                    false,
                    "INVITE_ALREADY_PROCESSED",
                    $"Invite was already {existing.Status.ToString().ToLowerInvariant()}.",
                    existing);
            }

            rejectedInvite = existing with { Status = InviteStatus.Rejected, UpdatedAt = now };
            _invites[inviteId] = rejectedInvite;
        }

        _logger.LogServerInfo(
            $"Invite rejected: id={rejectedInvite.InviteId} by={rejectedInvite.TargetNickname}({rejectedInvite.TargetSessionId})");

        object rejectPayload = new
        {
            type = "INVITE_REJECTED",
            inviteId = rejectedInvite.InviteId,
            fromSessionId = rejectedInvite.SenderSessionId,
            fromNickname = rejectedInvite.SenderNickname,
            toSessionId = rejectedInvite.TargetSessionId,
            toNickname = rejectedInvite.TargetNickname
        };

        await NotifySessionAsync(rejectedInvite.SenderSessionId, rejectPayload, cancellationToken).ConfigureAwait(false);
        await NotifySessionAsync(rejectedInvite.TargetSessionId, rejectPayload, cancellationToken).ConfigureAwait(false);

        return new InviteActionResult(true, string.Empty, "Invite rejected.", rejectedInvite);
    }

    public InviteActionResult RejectInvite(string inviteId, string responderSessionId)
    {
        return RejectInviteAsync(inviteId, responderSessionId).GetAwaiter().GetResult();
    }

    public async Task CancelInvitesForSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        List<InviteRecord> cancelledInvites = new();
        lock (_inviteLock)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            ExpireElapsedInvitesUnsafe(now);

            foreach (InviteRecord existing in _invites.Values.ToArray())
            {
                if (existing.Status != InviteStatus.Pending)
                {
                    continue;
                }

                if (string.Equals(existing.SenderSessionId, sessionId, StringComparison.Ordinal)
                    || string.Equals(existing.TargetSessionId, sessionId, StringComparison.Ordinal))
                {
                    InviteRecord cancelled = existing with { Status = InviteStatus.Cancelled, UpdatedAt = now };
                    _invites[existing.InviteId] = cancelled;
                    cancelledInvites.Add(cancelled);
                }
            }
        }

        foreach (InviteRecord cancelled in cancelledInvites)
        {
            await NotifyCancelledAsync(cancelled, "Player disconnected", cancellationToken).ConfigureAwait(false);
        }
    }

    public bool TryGetInvite(string inviteId, out InviteRecord? invite)
    {
        lock (_inviteLock)
        {
            ExpireElapsedInvitesUnsafe(_timeProvider.GetUtcNow());
            return _invites.TryGetValue(inviteId, out invite);
        }
    }

    public int CleanupInactiveInvites()
    {
        lock (_inviteLock)
        {
            return ExpireElapsedInvitesUnsafe(_timeProvider.GetUtcNow());
        }
    }

    private int ExpireElapsedInvitesUnsafe(DateTimeOffset now)
    {
        int removedCount = 0;

        foreach (InviteRecord existing in _invites.Values.ToArray())
        {
            InviteRecord current = existing;
            if (current.Status == InviteStatus.Pending && now >= current.ExpiresAt)
            {
                current = current with { Status = InviteStatus.Expired, UpdatedAt = now };
                _invites[current.InviteId] = current;
            }

            if (current.Status != InviteStatus.Pending && now - current.UpdatedAt >= _completedInviteRetention)
            {
                if (_invites.TryRemove(current.InviteId, out _))
                {
                    removedCount++;
                }
            }
        }

        return removedCount;
    }

    private async Task NotifyCancelledAsync(InviteRecord invite, string reason, CancellationToken cancellationToken)
    {
        object payload = new
        {
            type = "INVITE_CANCELLED",
            inviteId = invite.InviteId,
            reason
        };

        await NotifySessionAsync(invite.SenderSessionId, payload, cancellationToken).ConfigureAwait(false);
        await NotifySessionAsync(invite.TargetSessionId, payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task NotifySessionAsync(string sessionId, object payload, CancellationToken cancellationToken)
    {
        if (!_lobbyService.TryGetSession(sessionId, out ClientSession? session) || session is null || session.IsClosed)
        {
            return;
        }

        try
        {
            string jsonLine = JsonSerializer.Serialize(payload);
            await session.SendLineAsync(jsonLine, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError("INVITE_NOTIFY", exception, sessionId);
        }
    }
}
