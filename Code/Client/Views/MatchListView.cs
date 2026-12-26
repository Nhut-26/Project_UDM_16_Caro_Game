#nullable disable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Caro.Client.Controllers;
using Timer = System.Windows.Forms.Timer;

namespace Caro.Client.Views
{
    /// <summary>Trạng thái hiển thị của danh sách trận.</summary>
    public enum MatchListState { Loading, Loaded, Empty, Error }

    /// <summary>
    /// Danh sách trận đang diễn ra: tải từ WatchController, hiển thị trạng thái
    /// đang tải / có trận / trống / lỗi, tự làm mới để thấy phòng mới. Chọn một trận để vào xem (SpectatorView).
    /// </summary>
    public class MatchListView : Form
    {
        private const int AutoRefreshSeconds = 5;

        private readonly WatchController _controller;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private ListView _list;
        private Label _lblOverlay, _lblState, _lblScenario;
        private Button _btnWatch, _btnRefresh;
        private CheckBox _chkAuto;
        private ComboBox _cmbScenario;
        private Timer _timer;
        private bool _isLoading;
        private bool _reloadRequested;

        public MatchListView() : this(new WatchController(new SampleMatchListSource())) { }

        public MatchListView(WatchController controller)
        {
            if (controller == null) throw new ArgumentNullException("controller");
            _controller = controller;

            InitializeMatchListView();

            Shown += async delegate { await RefreshAsync(true); };
            FormClosing += delegate
            {
                _timer.Stop();
                _cts.Cancel();     // hủy lần tải đang chờ để không cập nhật vào form đã đóng
            };
        }

        /// <summary>Dựng giao diện danh sách trận.</summary>
        public void InitializeMatchListView()
        {
            Text = "Danh sách trận đang diễn ra";
            ClientSize = new Size(760, 420);
            StartPosition = FormStartPosition.CenterScreen;

            _list = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                GridLines = true,
                HideSelection = false,
                Location = new Point(10, 10),
                Size = new Size(740, 300)
            };
            _list.Columns.Add("Mã trận", 80);
            _list.Columns.Add("Người chơi X", 120);
            _list.Columns.Add("Người chơi O", 120);
            _list.Columns.Add("Bàn cờ", 80);
            _list.Columns.Add("Số nước", 80);
            _list.Columns.Add("Khán giả", 80);
            _list.Columns.Add("Trạng thái", 140);
            _list.DoubleClick += async delegate { await WatchSelectedAsync(); };

            // Nhãn phủ lên danh sách khi đang tải, trống hoặc lỗi.
            _lblOverlay = new Label
            {
                Location = _list.Location,
                Size = _list.Size,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 12f)
            };

            _btnWatch = new Button { Text = "Xem trận", Location = new Point(10, 322), Size = new Size(110, 34), Enabled = false };
            _btnWatch.Click += async delegate { await WatchSelectedAsync(); };

            _btnRefresh = new Button { Text = "Làm mới", Location = new Point(130, 322), Size = new Size(110, 34) };
            _btnRefresh.Click += async delegate { await RefreshAsync(true); };

            _chkAuto = new CheckBox
            {
                Text = "Tự làm mới (" + AutoRefreshSeconds + " giây)",
                Checked = true,
                Location = new Point(255, 330),
                Size = new Size(190, 24)
            };
            _chkAuto.CheckedChanged += delegate { _timer.Enabled = _chkAuto.Checked; };

            _lblState = new Label
            {
                Location = new Point(10, 372),
                Size = new Size(740, 36),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };

            _timer = new Timer { Interval = AutoRefreshSeconds * 1000 };
            _timer.Tick += async delegate { await RefreshAsync(false); };
            _timer.Enabled = true;

            Controls.AddRange(new Control[] { _list, _lblOverlay, _btnWatch, _btnRefresh, _chkAuto, _lblState });

            // Chỉ khi dùng dữ liệu mẫu mới hiện ô chọn kịch bản để thử các trạng thái.
            var sample = _controller.Source as SampleMatchListSource;
            if (sample != null)
            {
                _lblScenario = new Label { Text = "Dữ liệu mẫu:", Location = new Point(455, 332), Size = new Size(85, 24) };
                _cmbScenario = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Location = new Point(545, 328),
                    Size = new Size(205, 28)
                };
                _cmbScenario.Items.AddRange(new object[]
                {
                    "Bình thường (3 trận)", "Chưa có trận", "Lỗi kết nối", "Server không phản hồi", "Có trận mới mỗi lần"
                });
                _cmbScenario.SelectedIndex = 0;
                _cmbScenario.SelectedIndexChanged += async delegate
                {
                    sample.Scenario = (SampleScenario)_cmbScenario.SelectedIndex;
                    await RefreshAsync(true);
                };
                Controls.Add(_lblScenario);
                Controls.Add(_cmbScenario);
            }
        }

        /// <summary>Hiển thị danh sách trận; danh sách rỗng thì hiển thị trạng thái "chưa có trận".</summary>
        public void RenderMatchList(IReadOnlyList<WatchMatchInfo> matches)
        {
            if (matches == null || matches.Count == 0)
            {
                _list.Items.Clear();
                SetState(MatchListState.Empty,
                    "Chưa có trận nào đang diễn ra.",
                    "Chưa có trận nào đang diễn ra.");
                return;
            }

            // Giữ lại dòng đang chọn sau khi làm mới.
            string selectedId = null;
            if (_list.SelectedItems.Count > 0)
                selectedId = ((WatchMatchInfo)_list.SelectedItems[0].Tag).MatchId;

            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (var m in matches)
                {
                    var item = new ListViewItem(m.MatchId);
                    item.SubItems.Add(m.PlayerX);
                    item.SubItems.Add(m.PlayerO);
                    item.SubItems.Add(m.BoardSize + "x" + m.BoardSize);
                    item.SubItems.Add(m.MoveCount.ToString());
                    item.SubItems.Add(m.SpectatorCount.ToString());
                    item.SubItems.Add(m.Status);
                    item.Tag = m;
                    _list.Items.Add(item);
                    if (m.MatchId == selectedId) item.Selected = true;
                }
            }
            finally
            {
                _list.EndUpdate();
            }

            SetState(MatchListState.Loaded, "",
                "Có " + matches.Count + " trận đang diễn ra. Cập nhật lúc " + DateTime.Now.ToString("HH:mm:ss") + ".");
        }

        /// <summary>Hiển thị lỗi tải danh sách trận (xóa danh sách cũ để không hiện dữ liệu có thể đã lỗi thời).</summary>
        public void ShowMatchListError(string message)
        {
            _list.Items.Clear();
            SetState(MatchListState.Error,
                message + "\nBấm \"Làm mới\" để thử lại.",
                message);
        }

        /// <summary>Hiển thị trạng thái đang tải.</summary>
        public void ShowMatchListLoading()
        {
            _list.Items.Clear();
            SetState(MatchListState.Loading,
                "Đang tải danh sách trận...",
                "Đang tải danh sách trận...");
        }

        // ---------- Nội bộ ----------

        private void SetState(MatchListState state, string overlayText, string statusText)
        {
            Color color;
            switch (state)
            {
                case MatchListState.Loaded: color = Color.ForestGreen; break;
                case MatchListState.Loading: color = Color.DarkOrange; break;
                case MatchListState.Error: color = Color.Firebrick; break;
                default: color = Color.DimGray; break;
            }

            _lblState.ForeColor = color;
            _lblState.Text = statusText;

            bool showOverlay = state != MatchListState.Loaded;
            _lblOverlay.Visible = showOverlay;
            if (showOverlay)
            {
                _lblOverlay.ForeColor = color;
                _lblOverlay.Text = overlayText;
                _lblOverlay.BringToFront();
            }

            _btnWatch.Enabled = state == MatchListState.Loaded;
        }

        /// <summary>
        /// Tải lại danh sách. showLoading = true: hiện trạng thái "Đang tải" (lần đầu, bấm Làm mới);
        /// false: làm mới ngầm khi tự làm mới để danh sách không bị nhấp nháy.
        /// </summary>
        private async Task RefreshAsync(bool showLoading)
        {
            if (_isLoading)
            {
                if (showLoading) _reloadRequested = true;   // yêu cầu thủ công khi đang tải: tải lại ngay sau đó
                return;
            }

            _isLoading = true;
            _btnRefresh.Enabled = false;
            try
            {
                if (showLoading) ShowMatchListLoading();
                var matches = await _controller.LoadActiveMatchesAsync(_cts.Token);
                if (!IsDisposed) RenderMatchList(matches);
            }
            catch (OperationCanceledException)
            {
                // Form đã đóng: bỏ qua.
            }
            catch (MatchListLoadException ex)
            {
                if (!IsDisposed) ShowMatchListError(ex.Message);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) ShowMatchListError("Lỗi không xác định: " + ex.Message);
            }
            finally
            {
                _isLoading = false;
                if (!IsDisposed) _btnRefresh.Enabled = true;
            }

            if (_reloadRequested && !IsDisposed)
            {
                _reloadRequested = false;
                await RefreshAsync(true);
            }
        }

        private async Task WatchSelectedAsync()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _lblState.ForeColor = Color.DimGray;
                _lblState.Text = "Hãy chọn một trận để xem.";
                return;
            }

            var match = (WatchMatchInfo)_list.SelectedItems[0].Tag;

            
            WatchSnapshot snapshot;
            try
            {
                snapshot = SampleWatchData.GetSnapshot(match.MatchId, match.BoardSize);
            }
            catch (ArgumentException)
            {
                _lblState.ForeColor = Color.Firebrick;
                _lblState.Text = "Không mở được trận " + match.MatchId + ": trận không tồn tại.";
                return;
            }

            bool wasAuto = _timer.Enabled;
            _timer.Stop();                       // tạm dừng tự làm mới khi đang xem
            using (var view = new SpectatorView(snapshot))
                view.ShowDialog(this);
            if (IsDisposed) return;
            _timer.Enabled = wasAuto && _chkAuto.Checked;

            await RefreshAsync(false);           // cập nhật lại danh sách sau khi rời phòng
        }
    }
}