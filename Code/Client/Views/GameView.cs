using System.Diagnostics;

namespace caro.client;

public class GameView : Form
{
    private const int TurnSeconds = 30;

    // Nếu sảnh chỉ gửi biệt danh, dùng bàn mặc định 15 × 15.
    public GameView(string nickname, int boardSize = 15)
    {
        if (boardSize < 3) throw new ArgumentOutOfRangeException(nameof(boardSize));

        Text = "Caro · Bàn chơi mẫu";
        ClientSize = new Size(740, 650);
        MinimumSize = new Size(520, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(228, 242, 235);
        ForeColor = Color.FromArgb(21, 56, 50);

        // Tạo hai kiểu chữ riêng cho tiêu đề và đồng hồ.
        var titleFont = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);
        var clockFont = new Font("Segoe UI", 24, FontStyle.Bold, GraphicsUnit.Pixel);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            ColumnCount = 2,
            RowCount = 4
        };
        // Cột phải vừa đủ cho đồng hồ, cột trái nhận phần chiều rộng còn lại.
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        // Hàng thứ ba nhận phần chiều cao còn lại khi phóng to cửa sổ.
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = $"Bàn Caro {boardSize} × {boardSize}",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Font = titleFont
        };
        var clock = new Label
        {
            Name = "lblTurnClock",
            AccessibleName = "Đồng hồ lượt mẫu",
            Text = "00:30",
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Font = clockFont
        };
        // An là người chơi mẫu để kiểm tra giao diện khi chưa có server.
        var turn = new Label
        {
            Name = "lblTurn",
            UseMnemonic = false,
            Text = $"{nickname} (X)  ·  An (O)  ·  Lượt X",
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 32),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var board = new BoardPreview(boardSize) { Dock = DockStyle.Fill };
        // DialogResult.Cancel đóng cửa sổ đang mở bằng ShowDialog.
        var back = new Button
        {
            Name = "btnBackToLobby",
            Text = "Về sảnh",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Padding = new Padding(8, 4, 8, 4),
            DialogResult = DialogResult.Cancel
        };

        // Bàn cờ chiếm hàng co giãn và trải qua cả hai cột.
        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(clock, 1, 0);
        layout.Controls.Add(turn, 0, 1);
        layout.SetColumnSpan(turn, 2);
        layout.Controls.Add(board, 0, 2);
        layout.SetColumnSpan(board, 2);
        layout.Controls.Add(back, 0, 3);
        Controls.Add(layout);
        // Nhấn Esc cũng đóng hộp thoại và trở về sảnh.
        CancelButton = back;

        // Stopwatch đo thời gian thực, Timer chỉ gọi cập nhật chữ trên màn hình.
        var elapsed = new Stopwatch();
        var timer = new System.Windows.Forms.Timer { Interval = 100 };
        // Chỉ bắt đầu tính giờ khi người chơi đã nhìn thấy bàn cờ.
        Shown += (_, _) =>
        {
            elapsed.Start();
            timer.Start();
        };
        timer.Tick += (_, _) =>
        {
            // Chặn ở 0 để đồng hồ không hiện số âm khi máy bận.
            int secondsLeft = Math.Max(0, TurnSeconds - (int)elapsed.Elapsed.TotalSeconds);
            clock.Text = TimeSpan.FromSeconds(secondsLeft).ToString(@"mm\:ss");
            if (secondsLeft == 0)
            {
                timer.Stop();
                turn.Text = "Lượt X đã hết giờ trong bàn mẫu.";
            }
        };
        FormClosed += (_, _) => timer.Stop();
        Disposed += (_, _) =>
        {
            // Form sở hữu bộ hẹn giờ và hai font được tạo ở trên.
            timer.Dispose();
            titleFont.Dispose();
            clockFont.Dispose();
        };
    }
}

// Phần vẽ được tách riêng để cửa sổ chỉ lo bố cục và đồng hồ.

public class BoardPreview : Control
{
    private readonly int size;

    public BoardPreview(int size)
    {
        // Lưu số ô trên một cạnh để dùng lại mỗi lần Windows yêu cầu vẽ.
        this.size = size;
        Name = "boardPreview";
        AccessibleName = $"Bàn Caro mẫu {size} nhân {size}";
        // Vẽ vào bộ đệm để giảm nhấp nháy, vẽ lại khi đổi kích thước.
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // Chọn cạnh ngắn hơn để bàn luôn vuông, chừa mỗi bên ít nhất 8 px.
        int available = Math.Min(ClientSize.Width, ClientSize.Height) - 16;
        if (available < size)
            return;

        // Chia nguyên để các ô có cạnh bằng nhau, rồi căn giữa lưới trong control.
        int cell = available / size;
        int extent = size * cell;
        int left = (ClientSize.Width - extent) / 2;
        int top = (ClientSize.Height - extent) / 2;
        using var paper = new SolidBrush(Color.FromArgb(250, 249, 242));
        e.Graphics.FillRectangle(paper, left, top, extent, extent);
        using var line = new Pen(Color.FromArgb(172, 193, 181));
        // Lưới n ô mỗi cạnh cần n + 1 đường, kể cả hai mép ngoài.
        for (int i = 0; i <= size; i++)
        {
            int offset = i * cell;
            // Đường dọc giữ nguyên tọa độ X.
            e.Graphics.DrawLine(line, left + offset, top, left + offset, top + extent);
            // Đường ngang giữ nguyên tọa độ Y.
            e.Graphics.DrawLine(line, left, top + offset, left + extent, top + offset);
        }

        // Các quân có sẵn dùng để minh họa bàn chơi tuần 1.
        int middle = size / 2;
        using var markFont = new Font("Segoe UI", Math.Max(6, cell * 0.65f), FontStyle.Bold, GraphicsUnit.Pixel);
        DrawMark("X", middle, middle, Color.DarkCyan);
        DrawMark("O", middle - 1, middle, Color.Firebrick);
        DrawMark("X", middle, middle - 1, Color.DarkCyan);
        DrawMark("O", middle + 1, middle, Color.Firebrick);

        void DrawMark(string mark, int column, int row, Color color)
        {
            // Cột quyết định vị trí ngang, hàng quyết định vị trí dọc. Cả hai bắt đầu từ 0.
            var bounds = new Rectangle(left + column * cell, top + row * cell, cell, cell);
            TextRenderer.DrawText(e.Graphics, mark, markFont, bounds, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}


