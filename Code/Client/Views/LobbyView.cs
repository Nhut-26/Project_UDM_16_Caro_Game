using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace caro.client;

public class LobbyView : Form
{
    public LobbyView()
    {
        Text = "Sảnh Caro";
        ClientSize = new Size(960, 560);
        // Giới hạn kích thước nhỏ nhất của cửa sổ
        MinimumSize = new Size(720, 460);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(228, 242, 235);

        var layout = new TableLayoutPanel();
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Controls.Add(layout);

        var leftPanel = new Panel();
        leftPanel.BackColor = Color.FromArgb(24, 79, 69);
        leftPanel.Dock = DockStyle.Fill;
        leftPanel.Margin = Padding.Empty;
        layout.Controls.Add(leftPanel, 0, 0);
        leftPanel.Paint += (_, e) => GraphBoardCaro(leftPanel, e.Graphics);
        leftPanel.Resize += (_, _) => leftPanel.Invalidate();

        var rightPanel = new TableLayoutPanel();
        rightPanel.ColumnCount = 1;
        rightPanel.RowCount = 1;
        rightPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightPanel.BackColor = Color.FromArgb(250, 249, 242);
        rightPanel.Dock = DockStyle.Fill;
        rightPanel.Margin = Padding.Empty;
        layout.Controls.Add(rightPanel, 1, 0);

        var lobbyFields = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.None
        };

        var heading = new Label
        {
            Text = "Caro",
            AutoSize = false,
            ForeColor = Color.FromArgb(21, 56, 50),
            Margin = new Padding(0, 0, 0, 16),
            TextAlign = ContentAlignment.MiddleCenter,
        };

        lobbyFields.Controls.Add(heading);
        rightPanel.Controls.Add(lobbyFields, 0, 0);

        var nicknameLabel = new Label();
        nicknameLabel.Text = "Biệt danh";
        nicknameLabel.AutoSize = true;
        lobbyFields.Controls.Add(nicknameLabel);

        var inputFrame = new Panel();
        inputFrame.BackColor = Color.FromArgb(232, 239, 233);

        var nicknameBox = new TextBox();
        nicknameBox.PlaceholderText = "Nhập biệt danh";
        nicknameBox.AccessibleName = "Biệt danh";
        nicknameBox.BorderStyle = BorderStyle.None;
        nicknameBox.BackColor = inputFrame.BackColor;
        nicknameBox.ForeColor = heading.ForeColor;
        nicknameBox.MaxLength = 24;

        inputFrame.Controls.Add(nicknameBox);
        lobbyFields.Controls.Add(inputFrame);

        var sizeLabel = new Label();
        sizeLabel.Text = "Cỡ bàn cờ";
        sizeLabel.AutoSize = true;
        sizeLabel.ForeColor = heading.ForeColor;
        lobbyFields.Controls.Add(sizeLabel);

        var boardSizes = new ComboBox();
        boardSizes.AccessibleName = "Cỡ bàn cờ";
        boardSizes.DropDownStyle = ComboBoxStyle.DropDownList;
        boardSizes.Items.AddRange(new object[] { "13 × 13", "15 × 15", "19 × 19", "22 × 22" });
        boardSizes.SelectedIndex = 1;
        lobbyFields.Controls.Add(boardSizes);

        // Giả lập trường hợp kết nối thất bại để kiểm tra giao diện
        var simulateError = new CheckBox
        {
            Text = "Giả lập lỗi kết nối",
            AutoSize = true,
            ForeColor = heading.ForeColor
        };

        lobbyFields.Controls.Add(simulateError);

        var joinButton = new Button();
        joinButton.Text = "Vào bàn mẫu";
        joinButton.BackColor = Color.FromArgb(13, 105, 91);
        joinButton.ForeColor = Color.White;
        joinButton.FlatStyle = FlatStyle.Flat;
        joinButton.FlatAppearance.BorderSize = 0;
        joinButton.UseVisualStyleBackColor = false;
        lobbyFields.Controls.Add(joinButton);

        // Hiển thị trạng thái kết nối hiện tại
        var status = new Label
        {
            Text = "Chưa kết nối",
            ForeColor = Color.DimGray,
            AutoSize = true
        };

        lobbyFields.Controls.Add(status);
        // Xử lý khi người chơi nhấn nút vào bàn
        joinButton.Click += async (_, _) =>
        {
            string nickname = nicknameBox.Text.Trim();

            // Kiểm tra người chơi đã nhập biệt danh chưa
            if (nickname.Length == 0)
            {
                status.Text = "Bạn nhập biệt danh trước nhé.";
                status.ForeColor = Color.Firebrick;

                nicknameBox.Focus();
                return;
            }

            // Lấy số 15 từ chuỗi "15 × 15"
            if (!int.TryParse(boardSizes.Text.Split('×')[0], out int size)
                || size < 3)
            {
                status.Text = "Vui lòng chọn lại cỡ bàn.";
                status.ForeColor = Color.Firebrick;
                return;
            }

            // Khóa các ô nhập trong lúc kết nối
            EnableInputs(false);

            // Hiển thị trạng thái đang kết nối
            status.Text = "Đang kết nối...";
            status.ForeColor = Color.SaddleBrown;

            // Giả lập thời gian chờ phản hồi từ server
            await Task.Delay(1500);

            // Dừng xử lý nếu người dùng đã đóng cửa sổ
            if (IsDisposed || Disposing)
                return;

            // Giả lập trường hợp kết nối thất bại
            if (simulateError.Checked)
            {
                status.Text = "Kết nối thất bại. Hãy thử lại.";
                status.ForeColor = Color.Firebrick;

                joinButton.Text = "Thử lại";

                EnableInputs(true);
                return;
            }

            // Kết nối thành công
            status.Text = "Đã kết nối";
            status.ForeColor = Color.FromArgb(13, 105, 91);

            // Chờ 1 giây để người chơi nhìn thấy thông báo
            await Task.Delay(1000);

            if (IsDisposed || Disposing)
                return;

            // Truyền biệt danh và cỡ bàn sang màn hình chơi
            using var game = new GameView(nickname, size);

            game.ShowDialog(this);

            if (IsDisposed || Disposing)
                return;

            // Khôi phục trạng thái ban đầu khi quay về sảnh
            EnableInputs(true);

            joinButton.Text = "Vào bàn mẫu";
            status.Text = "Chưa kết nối";
            status.ForeColor = Color.DimGray;
        };

        // Cho phép nhấn Enter để vào bàn
        AcceptButton = joinButton;

        // Khóa các ô nhập khi đang chờ kết nối
        // Tránh người chơi nhấn nút vào bàn nhiều lần
        void EnableInputs(bool enabled)
        {
            nicknameBox.Enabled = enabled;
            boardSizes.Enabled = enabled;
            simulateError.Enabled = enabled;
            joinButton.Enabled = enabled;
        }

        // Danh sách kích thước chữ của các thành phần giao diện
        (Control Control, int Pixels, FontStyle Style)[] textStyles =
        {
            (heading, 70, FontStyle.Bold),
            (nicknameLabel, 16, FontStyle.Bold),
            (nicknameBox, 17, FontStyle.Regular),
            (sizeLabel, 16, FontStyle.Bold),
            (boardSizes, 16, FontStyle.Regular),
            (simulateError, 15, FontStyle.Regular),
            (status, 15, FontStyle.Bold),
            (joinButton, 17, FontStyle.Bold)
        };

        var currentFonts = new Font?[textStyles.Length];
        Disposed += (_, _) =>
        {
            foreach (Font? font in currentFonts)
                font?.Dispose();
        };

        ClientSizeChanged += (_, _) => LayoutLobby();
        LayoutLobby();

        void LayoutLobby()
        {
            const int baseWidth = 900;
            const int baseHeight = 460;
            const int outerMargin = 24;
            const float zoomStartWidth = 1350f;
            const float zoomStartHeight = 780f;

            // Giữ cùng một tỷ lệ theo cả chiều ngang và chiều dọc.
            float preferredScale = Math.Max(1f, Math.Min(
                ClientSize.Width / zoomStartWidth,
                ClientSize.Height / zoomStartHeight));

            float availableWidth = ClientSize.Width - 2 * outerMargin;
            float availableHeight = ClientSize.Height - 2 * outerMargin;

            float fitScale = Math.Min(
                availableWidth / baseWidth,
                availableHeight / baseHeight);

            float scale = Math.Max(0f, Math.Min(preferredScale, fitScale));

            int width = (int)(baseWidth * scale);
            int height = (int)(baseHeight * scale);

            int x = (ClientSize.Width - width) / 2;
            int y = (ClientSize.Height - height) / 2;

            layout.SetBounds(x, y, width, height);

            if (scale <= 0)
                return;

            int Px(int value) => (int)System.Math.Round(value * scale);

            RoundCorners(layout, Px(24));

            lobbyFields.SuspendLayout();

            for (int i = 0; i < textStyles.Length; i++)
            {
                var (control, pixels, style) = textStyles[i];
                int fontSize = System.Math.Max(1, Px(pixels));
                if (currentFonts[i]?.Size == fontSize)
                    continue;

                var font = new Font("Segoe UI", fontSize, style, GraphicsUnit.Pixel);
                control.Font = font;
                currentFonts[i]?.Dispose();
                currentFonts[i] = font;
            }

            int contentWidth = Px(300);
            heading.Size = new Size(contentWidth, Px(100));

            heading.Margin = new Padding(0, 0, 0, Px(12));
            nicknameLabel.Margin = new Padding(0, 0, 0, Px(6));

            inputFrame.Size = new Size(contentWidth, Px(42));
            inputFrame.Margin = new Padding(0, 0, 0, Px(14));
            nicknameBox.Width = contentWidth - 2 * Px(14);
            nicknameBox.Location = new Point(Px(14), (inputFrame.Height - nicknameBox.Height) / 2);

            sizeLabel.Margin = new Padding(0, 0, 0, Px(6));

            // Kích thước và khoảng cách ô chọn cỡ bàn
            boardSizes.Width = contentWidth;
            boardSizes.Margin = new Padding(0, 0, 0, Px(6));

            // Khoảng cách giữa checkbox và nút vào bàn
            simulateError.Margin = new Padding(0, 0, 0, Px(12));

            // Kích thước nút vào bàn
            joinButton.Size = new Size(contentWidth, Px(48));
            joinButton.Margin = Padding.Empty;

            // Khoảng cách giữa nút vào bàn và thông báo
            status.Margin = new Padding(0, Px(8), 0, 0);

            lobbyFields.ResumeLayout();

            RoundCorners(inputFrame, Px(12));
            RoundCorners(joinButton, Px(14));
        }
    }
    private static void RoundCorners(Control control, int radius)
    {
        int width = control.ClientSize.Width;
        int height = control.ClientSize.Height;
        int shortestSide = Math.Min(width, height);
        int diameter = Math.Min(radius * 2, shortestSide);

        if (diameter <= 0)
            return;

        using var path = new GraphicsPath();
        path.AddArc(0, 0, diameter, diameter, 180, 90);                     // Trên trái
        path.AddArc(width - diameter, 0, diameter, diameter, 270, 90);      // Trên phải
        path.AddArc(width - diameter, height - diameter, diameter, diameter, 0, 90); // Dưới phải
        path.AddArc(0, height - diameter, diameter, diameter, 90, 90);      // Dưới trái
        path.CloseFigure();

        control.Region = new Region(path);
    }
    private static void GraphBoardCaro(Panel panel, Graphics graphics)
    {
        const int cellsPerSide = 5;
        int boardLimit = (int)Math.Min(panel.Width * 0.52f, panel.Height * 0.56f);
        int cellSize = boardLimit / cellsPerSide;

        if (cellSize < 8)
            return;

        int boardSize = cellSize * cellsPerSide;
        int captionGap = cellSize / 3;
        int captionHeight = cellSize;
        int groupHeight = boardSize + captionGap + captionHeight;

        int left = (panel.Width - boardSize) / 2;
        // Căn giữa bàn và dòng chữ bên dưới như một cụm.
        int top = (panel.Height - groupHeight) / 2;

        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using var paper = new SolidBrush(Color.FromArgb(250, 249, 242));
        using var grid = new Pen(Color.FromArgb(183, 206, 190));

        graphics.FillRectangle(paper, left, top, boardSize, boardSize);

        for (int i = 1; i < cellsPerSide; i++)
        {
            int offset = i * cellSize;
            graphics.DrawLine(grid, left + offset, top, left + offset, top + boardSize);
            graphics.DrawLine(grid, left, top + offset, left + boardSize, top + offset);
        }

        using var crossPen = new Pen(Color.FromArgb(16, 112, 95), cellSize / 9f);
        using var circlePen = new Pen(Color.FromArgb(198, 78, 63), cellSize / 9f);

        // Tọa độ tính từ ô trên cùng bên trái, bắt đầu từ 0
        DrawMark(1, 1, 'X');
        DrawMark(2, 1, 'O');
        DrawMark(2, 2, 'X');
        DrawMark(1, 3, 'O');
        DrawMark(3, 3, 'X');

        using var captionFont = new Font("Segoe UI", cellSize * 0.65f,
            FontStyle.Bold, GraphicsUnit.Pixel);
        using var captionFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        graphics.DrawString("Sảnh Caro", captionFont, paper,
            new RectangleF(left, top + boardSize + captionGap, boardSize, captionHeight),
            captionFormat);

        void DrawMark(int column, int row, char mark)
        {
            // Chừa lề quanh quân để nét X và O không chạm đường lưới
            int inset = cellSize / 4;
            int x = left + column * cellSize + inset;
            int y = top + row * cellSize + inset;
            int markSize = cellSize - 2 * inset;

            if (mark == 'X')
            {
                graphics.DrawLine(crossPen, x, y, x + markSize, y + markSize);
                graphics.DrawLine(crossPen, x + markSize, y, x, y + markSize);
            }
            else
            {
                graphics.DrawEllipse(circlePen, x, y, markSize, markSize);
            }
        }
    }
}