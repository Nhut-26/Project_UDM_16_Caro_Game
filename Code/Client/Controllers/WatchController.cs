#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Caro.Client.Views;
using Shared.Protocol;

namespace CaroClient.Controllers
{
    /// <summary>
    /// Lỗi khi tải danh sách trận. Message đã là câu thông báo hiển thị thẳng cho người dùng.
    /// </summary>
    public class MatchListLoadException : Exception
    {
        public MatchListLoadException(string message) : base(message) { }
        public MatchListLoadException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>SCRUM-14 - Lấy danh sách trận đang diễn ra từ Server qua LobbyController (dùng chung kết nối TCP).</summary>
    public class WatchController
    {
        private const string ListMatchesResponseType = "LIST_MATCHES_RESPONSE";

        private readonly LobbyController _lobby;

        public WatchController(LobbyController lobby)
        {
            if (lobby == null) throw new ArgumentNullException(nameof(lobby));
            _lobby = lobby;
        }

        /// <summary>
        /// Gọi LobbyController.ListMatchesAsync() và đọc payload.matches.
        /// Luôn trả về danh sách (rỗng nếu chưa có trận). Ném MatchListLoadException khi lỗi;
        /// ném OperationCanceledException khi chính người dùng hủy (ví dụ đóng form).
        /// </summary>
        public async Task<IReadOnlyList<WatchMatchInfo>> LoadActiveMatchesAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();   // đã hủy (ví dụ form đóng): không gửi yêu cầu nữa

            MessageEnvelope response;
            try
            {
                response = await _lobby.ListMatchesAsync().WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested) throw;   // người dùng hủy: để màn hình bỏ qua
                throw new MatchListLoadException("Yêu cầu đã bị hủy do ngắt kết nối.");
            }
            catch (Exception ex) when (ex is TimeoutException || ex is InvalidOperationException || ex is IOException)
            {
                // NetworkClient đã có sẵn câu thông báo tiếng Việt cho các lỗi này.
                throw new MatchListLoadException(ex.Message, ex);
            }
            catch (Exception ex)
            {
                throw new MatchListLoadException("Không tải được danh sách trận: " + ex.Message, ex);
            }

            return ParseMatches(response);
        }

        private static IReadOnlyList<WatchMatchInfo> ParseMatches(MessageEnvelope response)
        {
            if (response == null)
                throw new MatchListLoadException("Server không trả về dữ liệu.");

            if (string.Equals(response.Type, ProtocolMessageTypes.Error, StringComparison.OrdinalIgnoreCase))
                throw new MatchListLoadException(ReadErrorMessage(response.Payload));

            if (!string.Equals(response.Type, ListMatchesResponseType, StringComparison.OrdinalIgnoreCase))
                throw new MatchListLoadException("Server trả về loại dữ liệu không đúng: " + response.Type);

            JsonElement payload = response.Payload;
            JsonElement matches;
            if (payload.ValueKind != JsonValueKind.Object
                || !payload.TryGetProperty("matches", out matches)
                || matches.ValueKind != JsonValueKind.Array)
            {
                throw new MatchListLoadException("Dữ liệu danh sách trận từ Server không hợp lệ.");
            }

            var list = new List<WatchMatchInfo>();
            foreach (JsonElement item in matches.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                list.Add(new WatchMatchInfo
                {
                    MatchId = GetString(item, "matchId"),
                    PlayerX = GetString(item, "playerXNickname"),
                    PlayerO = GetString(item, "playerONickname"),
                    BoardSize = GetInt(item, "boardSize"),
                    SpectatorCount = GetInt(item, "spectatorCount"),
                    Status = ToDisplayStatus(GetString(item, "status")),
                    StartedAt = GetTime(item, "startedAt")
                });
            }

            return NormalizeMatches(list);
        }

        /// <summary>
        /// Làm sạch dữ liệu nhận được: bỏ mã trận trống, cỡ bàn ngoài 13/15/19/22 và mã trận bị trùng.
        /// Giữ nguyên thứ tự Server trả về (trận mới nhất trước).
        /// </summary>
        private static IReadOnlyList<WatchMatchInfo> NormalizeMatches(IEnumerable<WatchMatchInfo> matches)
        {
            return matches
                .Where(m => m != null
                            && !string.IsNullOrWhiteSpace(m.MatchId)
                            && SampleWatchData.IsValidBoardSize(m.BoardSize))
                .GroupBy(m => m.MatchId)
                .Select(g => g.First())
                .ToList();
        }

        private static string ToDisplayStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status) || string.Equals(status, "Playing", StringComparison.OrdinalIgnoreCase))
                return "Đang diễn ra";
            return status;
        }

        private static string ReadErrorMessage(JsonElement payload)
        {
            string message = payload.ValueKind == JsonValueKind.Object ? GetString(payload, "message") : null;
            return string.IsNullOrWhiteSpace(message) ? "Server báo lỗi khi lấy danh sách trận." : "Server báo lỗi: " + message;
        }

        private static string GetString(JsonElement item, string name)
        {
            JsonElement value;
            return item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private static int GetInt(JsonElement item, string name)
        {
            JsonElement value;
            int number;
            return item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number)
                ? number
                : 0;
        }

        private static DateTimeOffset? GetTime(JsonElement item, string name)
        {
            JsonElement value;
            DateTimeOffset time;
            return item.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out time)
                ? time
                : (DateTimeOffset?)null;
        }
    }
}