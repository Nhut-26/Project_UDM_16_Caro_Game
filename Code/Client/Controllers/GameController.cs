
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using CaroClient.Networking;
using Shared.Protocol;

namespace CaroClient.Controllers
{
    // Trạng thái quân cờ phía Client.
    public enum CellValue
    {
        Empty = 0,
        X = 1,
        O = 2
    }

    // Dữ liệu toàn bộ bàn cờ từ Server.
    public class BoardSnapshot
    {
        public int BoardSize { get; set; }

        public CellValue[][] Board { get; set; } =
            Array.Empty<CellValue[]>();

        public CellValue CurrentPlayer { get; set; }

        public bool IsGameOver { get; set; }

        public int StateVersion { get; set; }
    }

    // Dữ liệu một nước đi mới từ Server.
    public class MoveDelta
    {
        public int Row { get; set; }

        public int Column { get; set; }

        public CellValue Player { get; set; }

        public int StateVersion { get; set; }
    }

    public class GameController
    {
        private readonly NetworkClient networkClient;
        private readonly string roomId;

        private readonly SemaphoreSlim resyncLock =
            new SemaphoreSlim(1, 1);

        private CellValue[,] board;

        public int BoardSize { get; private set; }

        public CellValue CurrentPlayer { get; private set; }

        public bool IsGameOver { get; private set; }

        public int StateVersion { get; private set; }

        // Báo cho giao diện khi bàn cờ thay đổi.
        public event Action? BoardChanged;

        // Báo lỗi đồng bộ.
        public event Action<string>? SyncError;

        public GameController(
            NetworkClient networkClient,
            string roomId,
            int boardSize)
        {
            this.networkClient = networkClient
                ?? throw new ArgumentNullException(nameof(networkClient));

            if (string.IsNullOrWhiteSpace(roomId))
                throw new ArgumentException(
                    "Room ID không hợp lệ!",
                    nameof(roomId));

            if (boardSize != 13 &&
                boardSize != 15 &&
                boardSize != 19 &&
                boardSize != 22)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(boardSize),
                    "Kích thước bàn cờ không hợp lệ!");
            }

            this.roomId = roomId;

            BoardSize = boardSize;
            board = new CellValue[boardSize, boardSize];

            CurrentPlayer = CellValue.X;
            IsGameOver = false;
            StateVersion = 0;
        }

        // Lấy quân cờ tại một ô.
        public CellValue GetCell(int row, int column)
        {
            if (!IsValidPosition(row, column))
                throw new ArgumentOutOfRangeException(
                    nameof(row),
                    "Tọa độ không hợp lệ!");

            return board[row, column];
        }

        // Kiểm tra tọa độ.
        private bool IsValidPosition(int row, int column)
        {
            return row >= 0 &&
                   row < BoardSize &&
                   column >= 0 &&
                   column < BoardSize;
        }

        // Kiểm tra giá trị quân cờ.
        private bool IsValidPlayer(CellValue player)
        {
            return player == CellValue.X ||
                   player == CellValue.O;
        }

        // Cập nhật toàn bộ bàn cờ từ Server.
        public bool ApplySnapshot(BoardSnapshot snapshot)
        {
            if (snapshot == null)
                return false;

            if (snapshot.BoardSize != BoardSize)
                return false;

            if (snapshot.Board == null ||
                snapshot.Board.Length != BoardSize)
                return false;

            // Không nhận snapshot cũ hơn trạng thái hiện tại.
            if (snapshot.StateVersion < StateVersion)
                return false;

            if (!IsValidPlayer(snapshot.CurrentPlayer))
                return false;

            var newBoard =
                new CellValue[BoardSize, BoardSize];

            for (int row = 0; row < BoardSize; row++)
            {
                if (snapshot.Board[row] == null ||
                    snapshot.Board[row].Length != BoardSize)
                    return false;

                for (int column = 0;
                     column < BoardSize;
                     column++)
                {
                    CellValue value =
                        snapshot.Board[row][column];

                    if (value != CellValue.Empty &&
                        !IsValidPlayer(value))
                        return false;

                    newBoard[row, column] = value;
                }
            }

            // Chỉ cập nhật khi toàn bộ snapshot hợp lệ.
            board = newBoard;

            CurrentPlayer = snapshot.CurrentPlayer;
            IsGameOver = snapshot.IsGameOver;
            StateVersion = snapshot.StateVersion;

            BoardChanged?.Invoke();

            return true;
        }

        // Cập nhật một nước đi mới từ Server.
        public bool ApplyDelta(MoveDelta delta)
        {
            if (delta == null)
                return false;

            if (IsGameOver)
                return false;

            if (!IsValidPosition(delta.Row, delta.Column))
                return false;

            if (!IsValidPlayer(delta.Player))
                return false;

            // Delta cũ hoặc trùng lặp: bỏ qua.
            if (delta.StateVersion <= StateVersion)
                return false;

            // Phát hiện bị thiếu nước đi.
            if (delta.StateVersion != StateVersion + 1)
            {
                SyncError?.Invoke(
                    "Phát hiện thiếu dữ liệu nước đi. Đang yêu cầu đồng bộ lại!");

                _ = RequestResyncAsync();

                return false;
            }

            // Không được ghi đè quân cờ đã có.
            if (board[delta.Row, delta.Column] != CellValue.Empty)
            {
                SyncError?.Invoke(
                    "Vị trí nước đi đã có quân. Đang yêu cầu đồng bộ lại!");

                _ = RequestResyncAsync();

                return false;
            }

            board[delta.Row, delta.Column] = delta.Player;

            CurrentPlayer = delta.Player == CellValue.X
                ? CellValue.O
                : CellValue.X;

            StateVersion = delta.StateVersion;

            BoardChanged?.Invoke();

            return true;
        }

        // Yêu cầu Server đồng bộ lại bàn cờ.
        // Chỉ hoạt động khi Server hỗ trợ RESYNC_REQUEST.
        public async Task RequestResyncAsync(
            CancellationToken cancellationToken = default)
        {
            // Tránh gửi nhiều yêu cầu resync cùng lúc.
            if (!await resyncLock.WaitAsync(
                    0,
                    cancellationToken))
            {
                return;
            }

            try
            {
                var request = new MessageEnvelope
                {
                    Version = 1,

                    Type = "RESYNC_REQUEST",

                    RequestId = Guid.NewGuid().ToString(),

                    Payload = JsonSerializer.SerializeToElement(
                        new
                        {
                            roomId = roomId,
                            lastStateVersion = StateVersion
                        })
                };

                MessageEnvelope response =
                    await networkClient.SendRequestAsync(
                        request,
                        cancellationToken);

                if (response.Type == ProtocolMessageTypes.Error)
                {
                    SyncError?.Invoke(
                        "Server từ chối yêu cầu đồng bộ!");
                    return;
                }

                // Chưa tự áp dụng response.Payload vì
                // cấu trúc snapshot response phía Server
                // chưa được xác nhận.
            }
            catch (TimeoutException)
            {
                SyncError?.Invoke(
                    "Yêu cầu đồng bộ đã hết thời gian chờ!");
            }
            catch (OperationCanceledException)
            {
                SyncError?.Invoke(
                    "Yêu cầu đồng bộ đã bị hủy!");
            }
            catch (Exception ex)
            {
                SyncError?.Invoke(
                    "Không thể đồng bộ: " + ex.Message);
            }
            finally
            {
                resyncLock.Release();
            }
        }

        // Chỉ reset khi có xác nhận bắt đầu ván mới
        // hoặc khi Server cung cấp trạng thái ban đầu.
        public void ResetBoard()
        {
            board = new CellValue[BoardSize, BoardSize];

            CurrentPlayer = CellValue.X;
            IsGameOver = false;
            StateVersion = 0;

            BoardChanged?.Invoke();
        }
    }
}
