using System.Collections.Concurrent;
using Server.Logging;
using Server.Networking;

namespace Server.Lobby;

public enum PlayerStatus
{
    Online,
    InMatch,
    Spectating
}

public sealed record OnlinePlayerInfo(
    string SessionId,
    string Nickname,
    PlayerStatus Status,
    DateTimeOffset JoinedAt);

public sealed record ActiveMatchInfo(
    string MatchId,
    string PlayerXSessionId,
    string PlayerXNickname,
    string PlayerOSessionId,
    string PlayerONickname,
    int BoardSize,
    string Status,
    int SpectatorCount,
    DateTimeOffset StartedAt);

public sealed record LobbyJoinResult(
    bool Success,
    string ErrorCode,
    string Message,
    OnlinePlayerInfo? Player);

public sealed class LobbyService
{
    public const int MaxNicknameLength = 24;

    private readonly ServerLogger _logger;
    private readonly ConcurrentDictionary<string, OnlinePlayerEntry> _onlinePlayers = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ActiveMatchInfo> _activeMatches = new(StringComparer.Ordinal);
    private readonly Lock _lobbyLock = new();

    public LobbyService(ServerLogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public LobbyJoinResult JoinLobbyByNickname(string sessionId, string? nickname, ClientSession? session = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return new LobbyJoinResult(false, "INVALID_SESSION", "SessionId must not be empty.", null);
        }

        string trimmedNickname = nickname?.Trim() ?? string.Empty;
        if (trimmedNickname.Length == 0)
        {
            _logger.LogError("LOBBY_JOIN", "Rejected empty nickname.", sessionId);
            return new LobbyJoinResult(false, "EMPTY_NICKNAME", "Nickname must not be empty.", null);
        }

        if (trimmedNickname.Length > MaxNicknameLength)
        {
            _logger.LogError("LOBBY_JOIN", $"Rejected nickname exceeding {MaxNicknameLength} characters.", sessionId);
            return new LobbyJoinResult(false, "NICKNAME_TOO_LONG", $"Nickname must not exceed {MaxNicknameLength} characters.", null);
        }

        if (ContainsControlCharacters(trimmedNickname))
        {
            _logger.LogError("LOBBY_JOIN", "Rejected nickname containing control characters.", sessionId);
            return new LobbyJoinResult(false, "INVALID_NICKNAME", "Nickname contains invalid characters.", null);
        }

        lock (_lobbyLock)
        {
            foreach (OnlinePlayerEntry existing in _onlinePlayers.Values)
            {
                if (!string.Equals(existing.Info.SessionId, sessionId, StringComparison.Ordinal)
                    && string.Equals(existing.Info.Nickname, trimmedNickname, StringComparison.OrdinalIgnoreCase))
                {
                    return new LobbyJoinResult(false, "NICKNAME_IN_USE", $"Nickname '{trimmedNickname}' is already online.", null);
                }
            }

            if (_onlinePlayers.TryGetValue(sessionId, out OnlinePlayerEntry? currentEntry)
                && currentEntry.Info.Status == PlayerStatus.InMatch)
            {
                return new LobbyJoinResult(false, "PLAYER_IN_MATCH", "Cannot change nickname while in an active match.", null);
            }

            OnlinePlayerInfo playerInfo = new(
                sessionId,
                trimmedNickname,
                currentEntry?.Info.Status ?? PlayerStatus.Online,
                currentEntry?.Info.JoinedAt ?? DateTimeOffset.UtcNow);

            _onlinePlayers[sessionId] = new OnlinePlayerEntry(playerInfo, session ?? currentEntry?.Session);
            _logger.LogServerInfo($"Lobby joined: session={sessionId} nickname={trimmedNickname} online={_onlinePlayers.Count}");

            return new LobbyJoinResult(true, string.Empty, "Joined lobby successfully.", playerInfo);
        }
    }

    public IReadOnlyList<OnlinePlayerInfo> ListOnlinePlayers()
    {
        return _onlinePlayers.Values
            .Select(entry => entry.Info)
            .OrderBy(player => player.JoinedAt)
            .ThenBy(player => player.Nickname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<ActiveMatchInfo> ListActiveMatches()
    {
        return _activeMatches.Values
            .OrderByDescending(match => match.StartedAt)
            .ThenBy(match => match.MatchId, StringComparer.Ordinal)
            .ToArray();
    }

    public bool TryGetOnlinePlayer(string sessionId, out OnlinePlayerInfo? player)
    {
        if (!string.IsNullOrWhiteSpace(sessionId)
            && _onlinePlayers.TryGetValue(sessionId, out OnlinePlayerEntry? entry))
        {
            player = entry.Info;
            return true;
        }

        player = null;
        return false;
    }

    public bool TryGetSession(string sessionId, out ClientSession? session)
    {
        if (!string.IsNullOrWhiteSpace(sessionId)
            && _onlinePlayers.TryGetValue(sessionId, out OnlinePlayerEntry? entry)
            && entry.Session is not null)
        {
            session = entry.Session;
            return true;
        }

        session = null;
        return false;
    }

    public bool SetPlayerStatus(string sessionId, PlayerStatus status)
    {
        lock (_lobbyLock)
        {
            if (!_onlinePlayers.TryGetValue(sessionId, out OnlinePlayerEntry? entry))
            {
                return false;
            }

            OnlinePlayerInfo updated = entry.Info with { Status = status };
            _onlinePlayers[sessionId] = entry with { Info = updated };
            return true;
        }
    }

    public void RegisterActiveMatch(ActiveMatchInfo match)
    {
        ArgumentNullException.ThrowIfNull(match);
        _activeMatches[match.MatchId] = match;
        _logger.LogServerInfo($"Active match registered: match={match.MatchId} board={match.BoardSize}x{match.BoardSize} players={match.PlayerXNickname} vs {match.PlayerONickname}");
    }

    public bool UpdateSpectatorCount(string matchId, int spectatorCount)
    {
        if (string.IsNullOrWhiteSpace(matchId) || spectatorCount < 0)
        {
            return false;
        }

        lock (_lobbyLock)
        {
            if (!_activeMatches.TryGetValue(matchId, out ActiveMatchInfo? match))
            {
                return false;
            }

            _activeMatches[matchId] = match with { SpectatorCount = spectatorCount };
            return true;
        }
    }

    public bool RemoveActiveMatch(string matchId)
    {
        if (string.IsNullOrWhiteSpace(matchId))
        {
            return false;
        }

        return _activeMatches.TryRemove(matchId, out _);
    }

    public bool RemovePlayerBySession(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        lock (_lobbyLock)
        {
            if (!_onlinePlayers.TryRemove(sessionId, out OnlinePlayerEntry? removed))
            {
                return false;
            }

            _logger.LogServerInfo($"Lobby left: session={sessionId} nickname={removed.Info.Nickname} online={_onlinePlayers.Count}");
            return true;
        }
    }

    public IReadOnlyList<(ActiveMatchInfo Match, string RemainingSessionId, string DisconnectedNickname)> HandlePlayerDisconnected(string sessionId)
    {
        List<(ActiveMatchInfo Match, string RemainingSessionId, string DisconnectedNickname)> affectedMatches = new();
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return affectedMatches;
        }

        lock (_lobbyLock)
        {
            _onlinePlayers.TryGetValue(sessionId, out OnlinePlayerEntry? disconnectedEntry);
            string disconnectedNickname = disconnectedEntry?.Info.Nickname ?? sessionId;

            foreach (ActiveMatchInfo match in _activeMatches.Values.ToArray())
            {
                bool isPlayerX = string.Equals(match.PlayerXSessionId, sessionId, StringComparison.Ordinal);
                bool isPlayerO = string.Equals(match.PlayerOSessionId, sessionId, StringComparison.Ordinal);
                if (!isPlayerX && !isPlayerO)
                {
                    continue;
                }

                if (_activeMatches.TryRemove(match.MatchId, out _))
                {
                    string remainingSessionId = isPlayerX ? match.PlayerOSessionId : match.PlayerXSessionId;
                    if (_onlinePlayers.TryGetValue(remainingSessionId, out OnlinePlayerEntry? remainingEntry))
                    {
                        _onlinePlayers[remainingSessionId] = remainingEntry with
                        {
                            Info = remainingEntry.Info with { Status = PlayerStatus.Online }
                        };
                    }

                    ActiveMatchInfo endedMatch = match with { Status = "EndedByDisconnect" };
                    affectedMatches.Add((endedMatch, remainingSessionId, disconnectedNickname));
                    _logger.LogServerInfo(
                        $"Active match ended by disconnect: match={match.MatchId} disconnected={disconnectedNickname}({sessionId}) restored={remainingSessionId}");
                }
            }

            if (_onlinePlayers.TryRemove(sessionId, out OnlinePlayerEntry? removed))
            {
                _logger.LogServerInfo($"Lobby left: session={sessionId} nickname={removed.Info.Nickname} online={_onlinePlayers.Count}");
            }
        }

        return affectedMatches;
    }

    private static bool ContainsControlCharacters(string value)
    {
        foreach (char character in value)
        {
            if (char.IsControl(character))
            {
                return true;
            }
        }

        return false;
    }

    private sealed record OnlinePlayerEntry(OnlinePlayerInfo Info, ClientSession? Session);
}
