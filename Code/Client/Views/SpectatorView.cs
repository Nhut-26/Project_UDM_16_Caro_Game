#nullable disable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Caro.Client.Views
{

    public class SpectatorView : Form
    {
        private readonly WatchSnapshot _snapshot;
        private SpectatorBoardPanel _board;
        private Label _lblRole, _lblPlayers, _lblTurn, _lblTimer, _lblSpectators, _lblStatus;
        private Button _btnLeave;
        private Timer _clock;
        private int _secondsLeft;

        public SpectatorView(WatchSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            if (!SampleWatchData.IsValidBoardSize(snapshot.BoardSize))
                throw new ArgumentException("Cỡ bàn cờ chỉ được là 13, 15, 19 hoặc 22.", "snapshot");

            _snapshot = snapshot;
            InitializeSpectatorView();
            SetReadOnlyBoard(true);          
            LoadSnapshot();
        }

        public void InitializeSpectatorView()
        {
            Text = "Xem trận " + _snapshot.Info.MatchId + " - bàn " + _snapshot.BoardSize + "x" + _snapshot.BoardSize;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            int cell = Math.Min(32, 540 / _snapshot.BoardSize);
            _board = new SpectatorBoardPanel(_snapshot.BoardSize, cell) { Location = new Point(10, 10) };
            _board.BlockedClick += delegate
            {
                ShowWatchStatus("Khán giả chỉ được xem, không thể đánh.", WatchState.Warning);
            };

            int boardPx = _board.Width;
            int x = boardPx + 25;
            ClientSize = new Size(boardPx + 260, Math.Max(boardPx + 20, 380));

            _lblRole = MakeLabel("Vai trò: KHÁN GIẢ (chỉ xem)", x, 12, true);
            _lblPlayers = MakeLabel("", x, 45, false);
            _lblTurn = MakeLabel("", x, 80, false);
            _lblTimer = MakeLabel("", x, 110, true);
            _lblSpectators = MakeLabel("", x, 145, false);
            _lblStatus = MakeLabel("", x, 185, false);
            _lblStatus.Size = new Size(230, 60);

            _btnLeave = new Button
            {
                Text = "Rời phòng",
                Location = new Point(x, ClientSize.Height - 55),
                Size = new Size(120, 36)
            };
            _btnLeave.Click += delegate { LeaveRoom(); };

            _clock = new Timer { Interval = 1000 };
            _clock.Tick += delegate { OnClockTick(); };

            Controls.AddRange(new Control[]
            {
                _board, _lblRole, _lblPlayers, _lblTurn, _lblTimer, _lblSpectators, _lblStatus, _btnLeave
            });

            FormClosing += delegate { _clock.Stop(); };
        }

        
        public void SetReadOnlyBoard(bool readOnly)
        {
            _board.ReadOnlyMode = readOnly;
            _board.Cursor = readOnly ? Cursors.Default : Cursors.Hand;
        }

      
        public void ShowWatchStatus(string message, WatchState state)
        {
            switch (state)
            {
                case WatchState.Watching: _lblStatus.ForeColor = Color.ForestGreen; break;
                case WatchState.Connecting: _lblStatus.ForeColor = Color.DarkOrange; break;
                case WatchState.Warning: _lblStatus.ForeColor = Color.Firebrick; break;
                default: _lblStatus.ForeColor = Color.DimGray; break;
            }
            _lblStatus.Text = message;
        }

    

        private void LoadSnapshot()
        {
            ShowWatchStatus("Đang đồng bộ trận...", WatchState.Connecting);
            _board.SetCells(_snapshot.Cells);

            _lblPlayers.Text = "X: " + _snapshot.Info.PlayerX + "   O: " + _snapshot.Info.PlayerO;
            _lblTurn.Text = "Lượt hiện tại: " + _snapshot.CurrentTurn;
            _lblSpectators.Text = "Khán giả: " + (_snapshot.Info.SpectatorCount + 1);

            _secondsLeft = _snapshot.SecondsLeft;  
            UpdateTimerLabel();
            _clock.Start();

            ShowWatchStatus("Đang xem trận (chế độ chỉ xem).", WatchState.Watching);
        }

        private void OnClockTick()
        {
            if (_secondsLeft > 0) _secondsLeft--;
            UpdateTimerLabel();
            if (_secondsLeft == 0)
            {
                _clock.Stop();

                ShowWatchStatus(
                    "Hết giờ - chờ Server xử lý theo luật.",
                    WatchState.Warning);
            }
        }

        private void UpdateTimerLabel()
        {
            _lblTimer.Text = "Còn lại: " + _secondsLeft + " giây";
        }

        private void LeaveRoom()
        {
            _clock.Stop();
            ShowWatchStatus("Đã rời phòng. Trận vẫn tiếp tục.", WatchState.Left);
            DialogResult = DialogResult.OK;
            Close();
        }

        private static Label MakeLabel(string text, int x, int y, bool bold)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(230, 28),
                Font = new Font("Segoe UI", 10f, bold ? FontStyle.Bold : FontStyle.Regular)
            };
        }
    }

   
    public class SpectatorBoardPanel : Panel
    {
        private readonly int _size, _cell;
        private char[,] _cells;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ReadOnlyMode { get; set; }
        public event EventHandler BlockedClick;

        public SpectatorBoardPanel(int size, int cellSize)
        {
            _size = size;
            _cell = cellSize;
            ReadOnlyMode = true;
            DoubleBuffered = true;
            BackColor = Color.Cornsilk;
            BorderStyle = BorderStyle.FixedSingle;
            Size = new Size(size * cellSize + 1, size * cellSize + 1);
        }

        public void SetCells(char[,] cells)
        {
            _cells = cells;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (ReadOnlyMode)
            {
                var handler = BlockedClick;
                if (handler != null) handler(this, EventArgs.Empty);
            }
 
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int end = _size * _cell;

            using (var pen = new Pen(Color.Gray))
                for (int i = 0; i <= _size; i++)
                {
                    g.DrawLine(pen, 0, i * _cell, end, i * _cell);
                    g.DrawLine(pen, i * _cell, 0, i * _cell, end);
                }

            if (_cells == null) return;
            using (var font = new Font("Segoe UI", _cell * 0.45f, FontStyle.Bold))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int r = 0; r < _size; r++)
                    for (int c = 0; c < _size; c++)
                    {
                        char m = _cells[r, c];
                        if (m == '\0') continue;
                        var rect = new RectangleF(c * _cell, r * _cell, _cell, _cell);
                        using (var brush = new SolidBrush(m == 'X' ? Color.Crimson : Color.RoyalBlue))
                            g.DrawString(m.ToString(), font, brush, rect, fmt);
                    }
            }
        }
    }

    
    public enum WatchState { Connecting, Watching, Ended, Left, Warning }

    public class WatchMatchInfo
    {
        public string MatchId { get; set; }
        public string PlayerX { get; set; }
        public string PlayerO { get; set; }
        public int BoardSize { get; set; }
        public int MoveCount { get; set; }
        public int SpectatorCount { get; set; }
        public string Status { get; set; }
        public DateTimeOffset? StartedAt { get; set; }
    }

    public class WatchSnapshot
    {
        public WatchMatchInfo Info { get; set; }
        public int BoardSize { get; set; }
        public char[,] Cells { get; set; }      
        public char CurrentTurn { get; set; }
        public int SecondsLeft { get; set; }
    }

    public static class SampleWatchData
    {
        public static readonly int[] AllowedBoardSizes = { 13, 15, 19, 22 };
        public const int DefaultBoardSize = 15;

        public static bool IsValidBoardSize(int size)
        {
            return AllowedBoardSizes.Contains(size);
        }

        public static List<WatchMatchInfo> GetMatches(int boardSize)
        {
            CheckSize(boardSize);
            return new List<WatchMatchInfo>
            {
                new WatchMatchInfo { MatchId = "M001", PlayerX = "ngoc",   PlayerO = "nam",   BoardSize = boardSize, MoveCount = 12, SpectatorCount = 2, Status = "Đang diễn ra" },
                new WatchMatchInfo { MatchId = "M002", PlayerX = "minh",   PlayerO = "nhut",  BoardSize = boardSize, MoveCount = 12, SpectatorCount = 0, Status = "Đang diễn ra" },
                new WatchMatchInfo { MatchId = "M003", PlayerX = "nghiep", PlayerO = "thinh", BoardSize = boardSize, MoveCount = 12, SpectatorCount = 5, Status = "Đang diễn ra" }
            };
        }

        public static WatchSnapshot GetSnapshot(string matchId, int boardSize)
        {
            CheckSize(boardSize);

            int offset = boardSize / 2 - 7;
            int[][] moves =
            {
                new[]{7,7}, new[]{7,8}, new[]{8,8}, new[]{6,6}, new[]{8,7}, new[]{9,7},
                new[]{6,8}, new[]{8,9}, new[]{9,9}, new[]{10,10}, new[]{5,7}, new[]{8,6}
            };

            var cells = new char[boardSize, boardSize];
            for (int i = 0; i < moves.Length; i++)
                cells[moves[i][0] + offset, moves[i][1] + offset] = (i % 2 == 0) ? 'X' : 'O';

            var list = GetMatches(boardSize);
            WatchMatchInfo info = list.Find(m => m.MatchId == matchId);

            if (info == null)
            {
                throw new ArgumentException("Trận đấu không tồn tại.");
            }
            return new WatchSnapshot
            {
                Info = info,
                BoardSize = boardSize,
                Cells = cells,
                CurrentTurn = (moves.Length % 2 == 0) ? 'X' : 'O',
                SecondsLeft = 20
            };
        }

        private static void CheckSize(int boardSize)
        {
            if (!IsValidBoardSize(boardSize))
                throw new ArgumentException("Cỡ bàn cờ chỉ được là 13, 15, 19 hoặc 22.", "boardSize");
        }
    }
}