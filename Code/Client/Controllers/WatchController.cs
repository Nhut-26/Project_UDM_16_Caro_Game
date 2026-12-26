#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro.Client.Views;

namespace Caro.Client.Controllers
{
    /// <summary>
    /// Lỗi khi tải danh sách trận. Message đã là câu thông báo hiển thị thẳng cho người dùng.
    /// </summary>
    public class MatchListLoadException : Exception
    {
        public MatchListLoadException(string message) : base(message) { }
        public MatchListLoadException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Nguồn dữ liệu danh sách trận đang diễn ra.
    /// Hiện dùng SampleMatchListSource (dữ liệu mẫu). Khi NetworkClient (SendRequestAsync) và
    /// LobbyMessages sẵn sàng, chỉ cần viết thêm một lớp gọi Server (ListActiveMatches) rồi truyền
    /// vào WatchController; MatchListView không phải sửa.
    /// </summary>
    public interface IMatchListSource
    {
        Task<IReadOnlyList<WatchMatchInfo>> GetActiveMatchesAsync(CancellationToken cancellationToken);
    }

    /// <summary>TUẦN 2 - Điều phối việc tải danh sách trận cho MatchListView.</summary>
    public class WatchController
    {
        /// <summary>Thời gian tối đa chờ Server trả danh sách trận.</summary>
        public const int LoadTimeoutSeconds = 5;

        private readonly IMatchListSource _source;

        public WatchController(IMatchListSource source)
        {
            if (source == null) throw new ArgumentNullException("source");
            _source = source;
        }

        public IMatchListSource Source
        {
            get { return _source; }
        }

        /// <summary>
        /// Tải danh sách trận đang diễn ra. Luôn trả về danh sách (rỗng nếu chưa có trận).
        /// Ném MatchListLoadException khi lỗi hoặc hết thời gian chờ;
        /// ném OperationCanceledException khi chính người dùng hủy (ví dụ đóng form).
        /// </summary>
        public async Task<IReadOnlyList<WatchMatchInfo>> LoadActiveMatchesAsync(
            CancellationToken cancellationToken = default(CancellationToken))
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(LoadTimeoutSeconds));
                try
                {
                    var matches = await _source.GetActiveMatchesAsync(timeout.Token);
                    return NormalizeMatches(matches);
                }
                catch (OperationCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested) throw;   // người dùng hủy: để màn hình bỏ qua
                    throw new MatchListLoadException("Hết thời gian chờ Server.");
                }
                catch (MatchListLoadException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new MatchListLoadException("Không tải được danh sách trận: " + ex.Message, ex);
                }
            }
        }

        /// <summary>
        /// Làm sạch dữ liệu nhận được: bỏ phần tử rỗng, mã trận trống, cỡ bàn không hợp lệ (ngoài 13/15/19/22)
        /// và mã trận bị trùng; sắp xếp theo mã trận để danh sách ổn định giữa các lần làm mới.
        /// </summary>
        private static IReadOnlyList<WatchMatchInfo> NormalizeMatches(IEnumerable<WatchMatchInfo> matches)
        {
            if (matches == null) return new List<WatchMatchInfo>();

            return matches
                .Where(m => m != null
                            && !string.IsNullOrWhiteSpace(m.MatchId)
                            && SampleWatchData.IsValidBoardSize(m.BoardSize))
                .GroupBy(m => m.MatchId)
                .Select(g => g.First())
                .OrderBy(m => m.MatchId, StringComparer.Ordinal)
                .ToList();
        }
    }

    

    /// <summary>Kịch bản giả lập để thử đủ các trạng thái của danh sách trận.</summary>
    public enum SampleScenario
    {
        Normal,               // có 3 trận
        Empty,                // chưa có trận nào
        Error,                // lỗi kết nối
        Timeout,              // Server không phản hồi
        NewRoomEachRefresh    // mỗi lần làm mới xuất hiện thêm một trận mới
    }

    public class SampleMatchListSource : IMatchListSource
    {
        private SampleScenario _scenario = SampleScenario.Normal;
        private int _refreshCount;

        /// <summary>Độ trễ giả lập để nhìn thấy trạng thái "Đang tải".</summary>
        public int DelayMilliseconds = 700;

        public SampleScenario Scenario
        {
            get { return _scenario; }
            set { _scenario = value; _refreshCount = 0; }
        }

        public async Task<IReadOnlyList<WatchMatchInfo>> GetActiveMatchesAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(DelayMilliseconds, cancellationToken);

            switch (_scenario)
            {
                case SampleScenario.Error:
                    throw new IOException("Không kết nối được tới Server (dữ liệu mẫu).");

                case SampleScenario.Timeout:
                    await Task.Delay(Timeout.Infinite, cancellationToken);   // chờ mãi đến khi bị hủy do hết giờ
                    return null;

                case SampleScenario.Empty:
                    return new List<WatchMatchInfo>();

                case SampleScenario.NewRoomEachRefresh:
                    {
                        var all = BuildSampleMatches();
                        int count = Math.Min(all.Count, 1 + _refreshCount);
                        _refreshCount++;
                        return all.Take(count).ToList();
                    }

                default:
                    return BuildSampleMatches();
            }
        }

        // Mã trận M001-M003 trùng với SampleWatchData (Tuần 1) để mở được SpectatorView; mỗi trận một cỡ bàn.
        private static List<WatchMatchInfo> BuildSampleMatches()
        {
            return new List<WatchMatchInfo>
            {
                new WatchMatchInfo { MatchId = "M001", PlayerX = "ngoc",   PlayerO = "nam",   BoardSize = 15, MoveCount = 12, SpectatorCount = 2, Status = "Đang diễn ra" },
                new WatchMatchInfo { MatchId = "M002", PlayerX = "minh",   PlayerO = "nhut",  BoardSize = 19, MoveCount = 12, SpectatorCount = 0, Status = "Đang diễn ra" },
                new WatchMatchInfo { MatchId = "M003", PlayerX = "nghiep", PlayerO = "thinh", BoardSize = 13, MoveCount = 12, SpectatorCount = 5, Status = "Đang diễn ra" }
            };
        }
    }
}