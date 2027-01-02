using CaroClient.Config;
using CaroClient.Controllers;
using CaroClient.Networking;
using Shared.Protocol;
using System.Text.Json;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;


namespace caro.client;

public class LobbyView : Form
{
    #region 01. Màu sắc, thành phần giao diện và trạng thái

    const string ink = "123F36", green = "096B56", muted = "59776E";
    const string line = "DCE8DF", white = "FFFFFF";

    // Giữ các control của màn nhập tên để hiện lại khi rời sảnh.
    readonly TableLayoutPanel layout = new();
    readonly TextBox nicknameBox = new();
    readonly Button joinButton = new();
    readonly Panel inputFrame = new();
    readonly Label status = new();
    bool invalidName;
    int avatar = 5;

    bool inLobby;
    string playerName = "";
    int playerAvatar;

    // Lưu thông tin đối thủ nhận được từ Server.
    record Opponent(string Id, string Name, string Status)
    {
        public int Icon => Id[0] % 6;
    }

    readonly List<Opponent> players = new();
    readonly int[] boardSizes = { 13, 15, 19, 22 };
    int boardSize = 15;
    int page;
    bool readyOnly;
    string myId = "";
    Opponent? selected;
    bool inMatch;
    string notice = "";
    string listError = "";
    string sentId = "";
    string receivedId = "";
    DateTimeOffset sentUntil, receivedUntil;
    bool sending, responding, refreshing;
    bool waiting => sending || sentId != "" || responding || inMatch;
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 2000 };
    readonly List<(Rectangle Area, Action Click)> lobbyButtons = new();
    LobbyController? lobby;
    InviteDialog? activeInvite;
    // Cửa sổ danh sách trận đang mở
    MatchListView? activeMatchList;
    float Zoom => Math.Min(ClientSize.Width / 1200f, ClientSize.Height / 768f);
    float LeftEdge => (ClientSize.Width - 1200 * Zoom) / 2;
    float TopEdge => (ClientSize.Height - 768 * Zoom) / 2;

    #endregion

    #region 02. Khởi tạo cửa sổ

    public LobbyView()
    {
        Text = "Caro • Nhập biệt danh";
        ClientSize = new Size(1200, 768);
        MinimumSize = new Size(860, 600);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Hex("EFF6EF");
        DoubleBuffered = true;
        ResizeRedraw = true;

        SetupEntryView();
        AcceptButton = joinButton;
        joinButton.Click += async (_, _) => await SubmitNicknameAsync();
        refresh.Tick += async (_, _) => await UpdateOnlineListAsync();
        FormClosed += async (_, _) =>
        {
            refresh.Dispose();
            await DisconnectServerAsync();
        };
    }

    #endregion

    #region 03. Bố cục màn nhập biệt danh

    void SetupEntryView()
    {
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46.33f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53.67f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Controls.Add(layout);

        var leftPanel = new Panel();
        leftPanel.BackColor = Hex("114F43");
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
        rightPanel.BackColor = Color.White;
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

        var heading = new Panel();
        heading.Paint += (_, e) =>
        {
            PrepareDrawing(e.Graphics, heading, 380, 117, 623, 159);
            DrawEntryHeading(e.Graphics);
        };
        lobbyFields.Controls.Add(heading);
        rightPanel.Controls.Add(lobbyFields, 0, 0);
        int[] avatarIds = { 5, 0, 1, 2, 3, 4 };
        var avatarRow = new Panel { Cursor = Cursors.Hand };
        avatarRow.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            PrepareDrawing(g, avatarRow, 380, 108, 623, 276);
            LabelAt(g, "Chọn ảnh đại diện", 620, 292, 17, ink, true);
            for (int i = 0; i < avatarIds.Length; i++)
            {
                int x = 654 + 63 * i;
                int id = avatarIds[i];
                if (avatar == id)
                {
                    Dot(g, x, 344, 30, green);
                    Dot(g, x, 344, 27, white);
                }
                Avatar(g, id, x, 344, 24);
            }
        };
        avatarRow.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            float x = e.X * 380f / avatarRow.Width;
            float y = e.Y * 108f / avatarRow.Height;
            for (int i = 0; i < avatarIds.Length; i++)
            {
                if (Math.Abs(x - (31 + 63 * i)) <= 29 && Math.Abs(y - 68) <= 29)
                {
                    avatar = avatarIds[i];
                    avatarRow.Invalidate();
                    break;
                }
            }
        };
        lobbyFields.Controls.Add(avatarRow);

        var nicknameLabel = new Label();
        nicknameLabel.Text = "Biệt danh";
        nicknameLabel.AutoSize = false;
        nicknameLabel.TextAlign = ContentAlignment.MiddleLeft;
        nicknameLabel.ForeColor = Hex(ink);
        lobbyFields.Controls.Add(nicknameLabel);
        inputFrame.BackColor = Hex("F3F8F4");

        nicknameBox.PlaceholderText = "Nhập biệt danh";
        nicknameBox.AccessibleName = "Biệt danh";
        nicknameBox.BorderStyle = BorderStyle.None;
        nicknameBox.BackColor = inputFrame.BackColor;
        nicknameBox.ForeColor = Hex(ink);
        nicknameBox.MaxLength = 24;

        inputFrame.Controls.Add(nicknameBox);
        lobbyFields.Controls.Add(inputFrame);
        inputFrame.Paint += (_, e) =>
        {
            PrepareDrawing(e.Graphics, inputFrame, 380, 54, 0, 0);
            Box(e.Graphics, 1, 1, 378, 52, 24, "F3F8F4", invalidName ? "BE443C" : "B5D6C7");
            DrawIcon(e.Graphics, "\uE77B", 28, 27, 20, muted);
        };
        inputFrame.Click += (_, _) => nicknameBox.Focus();

        joinButton.Text = "Vào sảnh     ";
        joinButton.AccessibleName = "Vào sảnh";
        joinButton.Cursor = Cursors.Hand;
        joinButton.BackColor = Hex(green);
        joinButton.ForeColor = Color.White;
        joinButton.FlatStyle = FlatStyle.Flat;
        joinButton.FlatAppearance.BorderSize = 0;
        joinButton.UseVisualStyleBackColor = false;
        joinButton.Paint += (_, e) =>
        {
            PrepareDrawing(e.Graphics, joinButton, 380, 58, 0, 0);
            DrawIcon(e.Graphics, "\uE72A", 241, 29, 19, white);
        };

        status.Text = "Tối đa 24 ký tự";
        status.ForeColor = Hex(muted);
        status.AutoSize = false;
        status.TextAlign = ContentAlignment.MiddleLeft;
        lobbyFields.Controls.Add(status);
        lobbyFields.Controls.Add(joinButton);

        nicknameBox.TextChanged += (_, _) =>
        {
            invalidName = false;
            inputFrame.Invalidate();
            status.Text = "Tối đa 24 ký tự";
            status.ForeColor = Hex(muted);
        };

        (Control Control, int Pixels, FontStyle Style)[] textStyles =
        {
            (nicknameLabel, 17, FontStyle.Bold),
            (nicknameBox, 18, FontStyle.Regular),
            (status, 14, FontStyle.Regular),
            (joinButton, 19, FontStyle.Bold)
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
            float scale = Zoom;
            if (scale <= 0) return;
            int width = (int)Math.Round(1008 * scale);
            int height = (int)Math.Round(558 * scale);

            int x = (ClientSize.Width - width) / 2;
            int y = (ClientSize.Height - height) / 2;

            layout.SetBounds(x, y, width, height);

            if (scale <= 0)
                return;

            int Px(int value) => (int)System.Math.Round(value * scale);

            RoundCorners(layout, Px(26));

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

            int contentWidth = Px(380);
            foreach (Control item in lobbyFields.Controls)
                item.Margin = Padding.Empty;

            lobbyFields.Margin = new Padding(0, 0, Px(41), 0);
            heading.Size = new Size(contentWidth, Px(117));
            avatarRow.Size = new Size(contentWidth, Px(108));
            nicknameLabel.Size = new Size(contentWidth, Px(38));
            inputFrame.Size = new Size(contentWidth, Px(54));
            nicknameBox.Width = Px(302);
            nicknameBox.Location = new Point(Px(59), (inputFrame.Height - nicknameBox.Height) / 2);
            status.Size = new Size(contentWidth, Px(44));
            status.Margin = new Padding(0, 0, 0, Px(13));
            joinButton.Size = new Size(contentWidth, Px(58));
            joinButton.Margin = new Padding(0, 0, 0, Px(18));

            lobbyFields.ResumeLayout();
            RoundCorners(inputFrame, Px(12));
            RoundCorners(joinButton, Px(13));
            heading.Invalidate();
            avatarRow.Invalidate();
            inputFrame.Invalidate();
            joinButton.Invalidate();
        }
    }

    #endregion

    #region 04. Kết nối TCP, vào và rời sảnh

    async Task SubmitNicknameAsync()
    {
        if (lobby != null) return;

        string nickname = nicknameBox.Text.Trim();
        if (nickname.Length == 0)
        {
            invalidName = true;
            inputFrame.Invalidate();
            status.Text = "Bạn nhập biệt danh trước nhé.";
            status.ForeColor = Color.Firebrick;
            nicknameBox.Focus();
            return;
        }

        joinButton.Enabled = false;
        nicknameBox.Enabled = false;
        status.Text = "Đang kết nối đến Server…";
        status.ForeColor = Hex(muted);

        // Mỗi lần vào sảnh tạo một phiên kết nối mới.
        var network = new NetworkClient();
        network.SetUiContext();
        var session = new LobbyController(network);
        lobby = session;
        session.LobbyMessageReceived += message =>
        {
            if (lobby == session && !IsDisposed && !Disposing)
                HandleLobbyEvent(session, message);
        };

        network.ConnectionLost += () =>
        {
            if (lobby != session || IsDisposed || Disposing) return;

            activeInvite?.Close();
            LeaveLobby();
            status.Text = "Mất kết nối. Bấm Vào sảnh để thử lại.";
            status.ForeColor = Color.Firebrick;
        };

        try
        {
            var config = ClientConfig.LoadClientConfig();
            bool connected = await session.ConnectToServerAsync(config);
            if (lobby != session || IsDisposed) return;

            if (connected)
            {
                status.Text = "Đang vào sảnh…";
                var reply = await session.JoinLobbyAsync(nickname);
                if (lobby != session || IsDisposed) return;
                if (reply.Type != "JOIN_LOBBY_RESPONSE")
                {
                    status.Text = ErrorText(reply);
                    status.ForeColor = Color.Firebrick;
                    return;
                }

                myId = ReadText(reply.Payload, "sessionId");
                status.Text = "Tối đa 24 ký tự";
                EnterLobby(nickname, avatar);
                refresh.Start();
                await UpdateOnlineListAsync();
            }
            else
            {
                status.Text = "Không kết nối được. Kiểm tra Server.";
                status.ForeColor = Color.Firebrick;
            }
        }
        catch (OperationCanceledException) when (lobby != session)
        {
            // Người dùng đóng cửa sổ khi đang kết nối.
        }
        catch (Exception ex)
        {
            if (IsDisposed || lobby != session) return;
            status.Text = "Kiểm tra cấu hình và kết nối Server.";
            status.ForeColor = Color.Firebrick;
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally
        {
            if (!inLobby && lobby == session)
                await DisconnectServerAsync();

            if (!IsDisposed && (lobby == null || lobby == session))
            {
                joinButton.Enabled = true;
                nicknameBox.Enabled = true;
            }
        }
    }

    async Task DisconnectServerAsync()
    {
        var session = lobby;
        lobby = null;
        if (session == null) return;

        try
        {
            await session.DisconnectAsync();
        }
        catch (IOException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    void EnterLobby(string name, int avatarId)
    {
        playerName = name;
        playerAvatar = avatarId;
        players.Clear();
        selected = null;
        page = 0;
        boardSize = 15;
        readyOnly = inMatch = sending = responding = refreshing = false;
        sentId = receivedId = notice = listError = "";
        inLobby = true;
        Text = "Caro • Sảnh trực tuyến";
        AcceptButton = null;
        layout.Hide();
        Invalidate();
    }

    async void LeaveLobby()
    {
        refresh.Stop();
        inLobby = false;

        // Đóng các cửa sổ đang mở khi rời sảnh
        activeInvite?.Close();
        activeMatchList?.Close();

        lobbyButtons.Clear();
        await DisconnectServerAsync();
        if (IsDisposed || Disposing) return;
        Cursor = Cursors.Default;
        Text = "Caro • Nhập biệt danh";
        layout.Show();
        AcceptButton = joinButton;
        nicknameBox.Focus();
        Invalidate();
    }

    #endregion

    #region 05. Bàn phím và chuột

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (inLobby && keyData == Keys.Escape)
        {
            LeaveLobby();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Lưu vùng bấm theo tọa độ của bản thiết kế.
    void AddLobbyButton(int x, int y, int w, int h, Action click)
    {
        lobbyButtons.Add((new Rectangle(x, y, w, h), click));
    }

    Action? FindLobbyButton(Point mouse)
    {
        if (!inLobby || Zoom <= 0) return null;

        bool onHeader = mouse.Y < 82 * Zoom;
        int x = (int)((mouse.X - LeftEdge) / Zoom);
        int y = (int)((mouse.Y - (onHeader ? 0 : TopEdge)) / Zoom);

        foreach (var button in lobbyButtons)
        {
            if ((button.Area.Y < 82) != onHeader) continue;
            if (button.Area.Contains(x, y)) return button.Click;
        }
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (inLobby)
            Cursor = FindLobbyButton(e.Location) == null ? Cursors.Default : Cursors.Hand;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!inLobby || e.Button != MouseButtons.Left) return;

        Action? click = FindLobbyButton(e.Location);
        if (click == null) return;
        click();
        Invalidate();
    }

    #endregion

    #region 06. Chọn đối thủ, cỡ bàn và xử lý lời mời

    static string ReadText(JsonElement data, string key)
    {
        string? value = data.GetProperty(key).GetString();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException("Thiếu " + key);
        return value;
    }

    static string ErrorText(MessageEnvelope reply)
    {
        if (reply.Type != "ERROR") return "Phản hồi không hợp lệ.";
        return ReadText(reply.Payload, "code") switch
        {
            "NICKNAME_IN_USE" => "Biệt danh đã có người dùng.",
            "INVALID_NICKNAME" => "Biệt danh không hợp lệ.",
            "NICKNAME_TOO_LONG" => "Biệt danh tối đa 24 ký tự.",
            "PLAYER_IN_MATCH" => "Người chơi đang trong trận.",
            "DUPLICATE_INVITE" => "Lời mời trước vẫn còn hiệu lực.",
            "INVITE_EXPIRED" => "Lời mời đã hết hạn.",
            "INVITE_ALREADY_PROCESSED" => "Lời mời đã được xử lý.",
            "TARGET_NOT_FOUND" => "Đối thủ đã rời sảnh.",
            _ => "Lỗi " + ReadText(reply.Payload, "code")
        };
    }

    async Task UpdateOnlineListAsync()
    {
        var session = lobby;
        if (!inLobby || session == null || refreshing) return;
        refreshing = true;
        try
        {
            CheckExpiry();
            var reply = await session.ListOnlineAsync();
            if (lobby != session || IsDisposed) return;
            if (reply.Type != "LIST_ONLINE_RESPONSE")
            {
                listError = ErrorText(reply);
                return;
            }

            var next = new List<Opponent>();
            foreach (var item in reply.Payload.GetProperty("players").EnumerateArray())
            {
                string id = ReadText(item, "sessionId");
                if (id == myId)
                {
                    inMatch = ReadText(item, "status") == "InMatch";
                    continue;
                }
                next.Add(new Opponent(id, ReadText(item, "nickname"), ReadText(item, "status")));
            }

            players.Clear();
            players.AddRange(next);
            listError = "";
            // Giữ lựa chọn theo mã phiên dù thứ tự người chơi thay đổi.
            if (!waiting)
            {
                selected = players.Find(p => p.Id == selected?.Id && p.Status == "Online");
                selected ??= players.Find(p => p.Status == "Online");
            }
        }
        catch (Exception ex)
        {
            if (session == lobby) listError = "Chưa tải được danh sách. Đang thử lại…";
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally
        {
            if (session == lobby && !IsDisposed)
            {
                refreshing = false;
                lobbyButtons.Clear();
                Invalidate();
            }
        }
    }

    void SelectBoardSize(int size)
    {
        if (!waiting) boardSize = size;
    }

    // Mở danh sách các trận đấu đang diễn ra
    void ShowMatchList()
    {
        // Kiểm tra người chơi đã vào sảnh chưa
        if (lobby == null || !inLobby)
        {
            MessageBox.Show(this, "Bạn chưa kết nối với Server.",
                "Thông báo");
            return;
        }

        // Không mở nhiều cửa sổ danh sách trận
        if (activeMatchList != null)
            return;

        // Sử dụng lại kết nối hiện tại của người chơi
        var controller = new WatchController(lobby);

        // Tạo cửa sổ danh sách trận
        using var matchList = new MatchListView(controller);
        activeMatchList = matchList;

        try
        {
            matchList.ShowDialog(this);
        }
        finally
        {
            activeMatchList = null;
        }
    }

    // Làm tối sảnh trong lúc người chơi xem lời mời.
    Form CreateInviteShade()
    {
        return new Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            BackColor = Hex("082E27"),
            Bounds = RectangleToScreen(ClientRectangle),
            Opacity = 0.44
        };
    }

        async void SendInvite()
    {
        var session = lobby;
        var target = selected;
        if (session == null || target == null || waiting || listError != "") return;
        sending = true;
        notice = "Đang gửi lời mời…";
        Invalidate();
        try
        {
            var reply = await session.SendInviteAsync(target.Id, boardSize);
            if (lobby != session || IsDisposed) return;
            if (reply.Type != "SEND_INVITE_RESPONSE")
            {
                notice = ErrorText(reply);
                return;
            }
            sentUntil = reply.Payload.GetProperty("expiresAt").GetDateTimeOffset();
            sentId = ReadText(reply.Payload, "inviteId");
            notice = "Đang chờ đối thủ phản hồi…";
        }
        catch (Exception ex)
        {
            if (lobby == session) notice = "Không xác nhận được lời mời.";
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally
        {
            if (lobby == session && !IsDisposed)
            {
                sending = false;
                Invalidate();
            }
        }
    }

    void CheckExpiry()
    {
        if (sentId != "" && DateTimeOffset.UtcNow >= sentUntil)
        {
            sentId = "";
            notice = "Lời mời đã hết hạn.";
        }
        if (receivedId != "" && DateTimeOffset.UtcNow >= receivedUntil)
        {
            receivedId = "";
            notice = "Lời mời đã hết hạn.";
            activeInvite?.Close();
        }
    }

    // Phản hồi có RequestId đã được xử lý tại chỗ gọi await.
    async void HandleLobbyEvent(LobbyController session, MessageEnvelope message)
    {
        if (!string.IsNullOrEmpty(message.RequestId)) return;
        try
        {
            var data = message.Payload;
            if (message.Type == "INVITE_RECEIVED")
            {
                string id = ReadText(data, "inviteId");
                if (!inLobby || waiting || activeInvite != null)
                {
                    await session.RejectInviteAsync(id);
                    return;
                }
                var sender = new Opponent(ReadText(data, "fromSessionId"),
                    ReadText(data, "fromNickname"), "Online");
                int size = data.GetProperty("boardSize").GetInt32();
                receivedUntil = data.GetProperty("expiresAt").GetDateTimeOffset();
                if (!boardSizes.Contains(size) || receivedUntil <= DateTimeOffset.UtcNow) return;
                receivedId = id;

                // Đóng danh sách trận để hiển thị lời mời
                activeMatchList?.Close();
                activeMatchList?.Hide();

                await RespondToInviteAsync(session, sender, id, size);
            }
            else if (message.Type == "INVITE_CANCELLED")
            {
                string id = ReadText(data, "inviteId");
                if (id == receivedId)
                {
                    receivedId = "";
                    activeInvite?.Close();
                    notice = "Lời mời đã bị hủy.";
                }
                if (id == sentId)
                {
                    sentId = "";
                    notice = "Lời mời đã bị hủy.";
                }
            }
            else if (message.Type == "INVITE_ACCEPTED" || message.Type == "INVITE_REJECTED")
            {
                if (ReadText(data, "inviteId") != sentId) return;
                sentId = "";
                inMatch = message.Type == "INVITE_ACCEPTED";
                notice = inMatch ? "Đối thủ đã đồng ý." : "Đối thủ đã từ chối.";
                await UpdateOnlineListAsync();
            }
        }
        catch (Exception ex)
        {
            if (lobby == session) notice = "Không xử lý được lời mời.";
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        if (lobby == session && !IsDisposed) Invalidate();
    }

    async Task RespondToInviteAsync(LobbyController session, Opponent sender, string id, int size)
    {
        using var shade = CreateInviteShade();
        using var dialog = new InviteDialog(sender.Name, sender.Icon, size, Zoom, Avatar);
        shade.Show(this);
        activeInvite = dialog;
        DialogResult result;
        try
        {
            result = dialog.ShowDialog(shade);
        }
        finally
        {
            activeInvite = null;
            shade.Hide();
        }

        if (lobby != session || !inLobby || receivedId != id) return;
        receivedId = "";
        bool accept = result == DialogResult.Yes;
        responding = true;
        try
        {
            var reply = accept ? await session.AcceptInviteAsync(id)
                               : await session.RejectInviteAsync(id);
            if (lobby != session || IsDisposed) return;
            if (reply.Type == "ACCEPT_INVITE_RESPONSE")
            {
                selected = sender;
                boardSize = size;
                inMatch = true;
                notice = "Đã nhận lời mời.";
            }
            else if (reply.Type == "REJECT_INVITE_RESPONSE")
                notice = "Đã từ chối lời mời.";
            else
                notice = ErrorText(reply);
        }
        finally
        {
            if (lobby == session) responding = false;
        }
    }

    #endregion

    #region 07. Vẽ cửa sổ và nền

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (inLobby || Zoom <= 0) return;
        Graphics g = e.Graphics;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(LeftEdge, TopEdge);
        g.ScaleTransform(Zoom, Zoom);
        DrawEntryBackground(g);
        g.Restore(state);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!inLobby || Zoom <= 0) return;

        lobbyButtons.Clear();
        Graphics g = e.Graphics;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        DrawLobbyHeader(g);

        g.TranslateTransform(LeftEdge, TopEdge);
        g.ScaleTransform(Zoom, Zoom);
        LabelAt(g, "Sảnh trực tuyến", 54, 143, 37, ink, true);
        Box(g, 950, 119, 192, 48, 14, white, "C7DCD0");
        DrawIcon(g, "\uE7B3", 982, 143, 20, green);
        LabelAt(g, "Xem trận đấu", 1000, 142, 17, green, true);
        AddLobbyButton(950, 119, 192, 48, ShowMatchList);

        DrawPlayers(g);
        DrawChallenge(g);
        DrawInviteControls(g);
        g.Restore(state);
    }

    // Nền phủ toàn bộ cửa sổ, kể cả phần dư trên màn hình rộng.
    void DrawEntryBackground(Graphics g)
    {
        float x = -LeftEdge / Zoom, y = -TopEdge / Zoom;
        float w = ClientSize.Width / Zoom, h = ClientSize.Height / Zoom;
        using var gradient = new LinearGradientBrush(
            new RectangleF(x - 2, y - 2, w + 4, h + 4), Hex("D2EFE1"), Hex("C6E9DA"), 36f);
        gradient.InterpolationColors = new ColorBlend
        {
            Colors = new[] { Hex("C5E9DA"), Hex("E2F3E7"), Hex("FFF5D9"), Hex("D4EFE3"), Hex("BDE4D8") },
            Positions = new[] { 0f, .3f, .54f, .76f, 1f }
        };
        g.FillRectangle(gradient, x - 1, y - 1, w + 2, h + 2);
        using var dots = new SolidBrush(Color.FromArgb(43, Hex("398769")));
        for (float a = x + 12; a < x + w; a += 24)
            for (float b = y + 12; b < y + h; b += 24)
                if (a < 100 || a > 1100 || b < 110 || b > 656)
                    g.FillEllipse(dots, a, b, 2.3f, 2.3f);
        // Quân cờ trang trí ở rìa màn hình
        void Mark(float cx, float cy, float r, bool cross, float angle)
        {
            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angle);
            using var p = new Pen(Color.FromArgb(cross ? 38 : 61, Hex(cross ? "148568" : "EEAF40")), r * .36f);
            p.StartCap = p.EndCap = LineCap.Round;
            if (cross)
            {
                g.DrawLine(p, -r, -r, r, r);
                g.DrawLine(p, -r, r, r, -r);
            }
            else g.DrawEllipse(p, -r, -r, 2 * r, 2 * r);
            g.Restore(state);
        }
        Mark(x + 48, y + 64, 42, true, -16);
        Mark(x + w * .28f, y + 55, 17, false, 0);
        Mark(x + w * .67f, y + 43, 13, true, 11);
        Mark(x + w - 52, y + 125, 60, false, 0);
        Mark(x + 25, y + h * .59f, 22, true, 17);
        Mark(x + 99, y + h - 35, 55, false, 0);
        Mark(x + w * .37f, y + h - 43, 15, true, -13);
        Mark(x + w * .8f, y + h - 53, 19, false, 0);
        Mark(x + w - 39, y + h - 64, 46, true, -15);
        // Bóng mờ dưới khung
        using var shadow = new SolidBrush(Color.FromArgb(3, Hex("105441")));
        for (int i = 20; i > 0; i--)
        {
            using var outline = new GraphicsPath();
            outline.AddRoundedRectangle(new Rectangle(96 - i, 114 - i, 1008 + 2 * i, 558 + 2 * i), new Size(52 + 2 * i, 52 + 2 * i));
            g.FillPath(shadow, outline);
        }
    }

    #endregion

    #region 08. Vẽ màn nhập biệt danh

    private void GraphBoardCaro(Panel panel, Graphics g)
    {
        PrepareDrawing(g, panel, 467, 558, 96, 105);
        for (int i = 0; i < 11; i++) Stroke(g, 126 + i * 41, 126, 126 + i * 41, 642, "205B4E");
        for (int i = 0; i < 13; i++) Stroke(g, 107, 139 + i * 41, 562, 139 + i * 41, "205B4E");
        Box(g, 139, 146, 40, 40, 20, "F5FAEF");
        Stroke(g, 149, 156, 160, 167, green, 3); Stroke(g, 160, 156, 149, 167, green, 3);
        Dot(g, 166, 173, 7, "E4A63E"); Dot(g, 166, 173, 4, "F5FAEF");
        LabelAt(g, "Caro", 187, 164, 31, white, true);
        DrawBoard(g);
    }

    void DrawEntryHeading(Graphics g)
    {
        LabelAt(g, "Vào sảnh", 615, 193, 45, ink, false, false, "Segoe UI Black");
        var state = g.Save();
        g.TranslateTransform(846, 196);
        g.RotateTransform(-5);
        LabelAt(g, "Caro", -8, -4, 54, green, false, false, "Segoe UI Black");
        using var pen = new Pen(Hex("F5BA52"), 5);
        pen.StartCap = pen.EndCap = LineCap.Round;
        g.DrawBezier(pen, 7, 28, 40, 22, 88, 23, 121, 30);
        g.Restore(state);
        Stroke(g, 978, 163, 984, 151, "ECA638", 4);
        Stroke(g, 987, 171, 1000, 166, "ECA638", 4);
        Stroke(g, 988, 182, 997, 185, "ECA638", 4);
        LabelAt(g, "Chọn tên và ảnh đại diện để bắt đầu.", 620, 247, 17, muted);
    }
    void DrawBoard(Graphics g)
    {
        var state = g.Save();
        g.TranslateTransform(329, 399);
        g.RotateTransform(-8);
        Box(g, -137, -127, 274, 274, 34, "0A392F");
        Box(g, -137, -137, 274, 274, 34, "FFFCED");
        for (int i = -75; i <= 75; i += 50)
        {
            Stroke(g, i, -125, i, 125, "C1D6BE", 1.6f);
            Stroke(g, -125, i, 125, i, "C1D6BE", 1.6f);
        }
        foreach (var (x, y) in new[] { (-50, -50), (0, 0), (50, 50), (-50, 50), (50, -100) })
        {
            Stroke(g, x - 12, y - 12, x + 12, y + 12, green, 7);
            Stroke(g, x - 12, y + 12, x + 12, y - 12, green, 7);
        }
        foreach (var (x, y) in new[] { (0, -50), (50, 0), (-100, 0), (0, 100) })
        {
            Dot(g, x, y, 17, "E89639"); Dot(g, x, y, 10, "FFFCED");
        }
        g.Restore(state);
        Dot(g, 186, 504, 43, white); Avatar(g, 5, 186, 504, 40);
        Dot(g, 467, 284, 43, white); Avatar(g, 0, 467, 284, 40);
        foreach (var (x, y) in new[] { (167, 286), (483, 510), (427, 197), (267, 585) })
        {
            Stroke(g, x - 6, y, x + 6, y, "FFDB8F", 3); Stroke(g, x, y - 6, x, y + 6, "FFDB8F", 3);
        }
    }

    #endregion

    #region 09. Vẽ sảnh và khung thách đấu

    void DrawLobbyHeader(Graphics g)
    {
        // Phủ hết chiều ngang cửa sổ, kể cả khi phóng to.
        var state = g.Save();
        g.FillRectangle(Brushes.White, -1, -1, ClientSize.Width + 2, 82 * Zoom + 1);
        Stroke(g, 0, 82 * Zoom, ClientSize.Width, 82 * Zoom, line, Zoom);
        g.TranslateTransform(LeftEdge, 0);
        g.ScaleTransform(Zoom, Zoom);

        Box(g, 58, 20, 42, 42, 12, green);
        Stroke(g, 68, 31, 79, 42, white, 3);
        Stroke(g, 79, 31, 68, 42, white, 3);
        Dot(g, 86, 47, 7, "FAD68C");
        Dot(g, 86, 47, 4, green);
        LabelAt(g, "Caro", 110, 39, 31, ink, true);

        Dot(g, 796, 41, 5, "1DA373");
        LabelAt(g, "Đã kết nối", 808, 40, 15, muted);
        Stroke(g, 911, 25, 911, 57, line);
        Avatar(g, playerAvatar, 956, 41, 22);
        DrawPlayerName(g, 986, 40, 110, ink);

        // Biểu tượng rời sảnh
        Stroke(g, 1113, 31, 1123, 31, muted, 2);
        Stroke(g, 1113, 31, 1113, 51, muted, 2);
        Stroke(g, 1113, 51, 1123, 51, muted, 2);
        Stroke(g, 1119, 41, 1134, 41, muted, 2);
        Stroke(g, 1129, 36, 1134, 41, muted, 2);
        Stroke(g, 1129, 46, 1134, 41, muted, 2);
        AddLobbyButton(1100, 16, 46, 50, LeaveLobby);
        g.Restore(state);
    }

    void DrawPlayers(Graphics g)
    {
        Box(g, 58, 205, 640, 504, 24, "DFEBE2");
        Box(g, 58, 201, 640, 504, 24, white, line);
        LabelAt(g, "Người chơi", 84, 249, 23, ink, true);
        Box(g, 226, 234, 34, 30, 15, "E6F4EA");

        Box(g, 430, 229, 239, 40, 12, "F1F5F2");
        Box(g, readyOnly ? 547 : 434, 233, readyOnly ? 118 : 109, 32, 10, white, line);
        LabelAt(g, "Tất cả", 488, 249, 15, readyOnly ? muted : green, true, true);
        LabelAt(g, "Sẵn sàng", 606, 249, 15, readyOnly ? green : muted, true, true);
        AddLobbyButton(430, 229, 113, 40, () => { readyOnly = false; page = 0; });
        AddLobbyButton(545, 229, 124, 40, () => { readyOnly = true; page = 0; });
        Stroke(g, 85, 290, 670, 290, line);

        var visible = readyOnly ? players.FindAll(p => p.Status == "Online") : players;
        LabelAt(g, visible.Count.ToString(), 243, 249, 16, green, true, true);
        if (visible.Count == 0)
            LabelAt(g, readyOnly ? "Chưa có ai sẵn sàng" : "Đang chờ người chơi khác…",
                378, 475, 17, muted, false, true);

        int lastPage = Math.Max(0, (visible.Count - 1) / 5);
        page = Math.Min(page, lastPage);
        if (lastPage > 0)
        {
            LabelAt(g, $"‹   {page + 1}/{lastPage + 1}   ›", 344, 249, 17, green, true, true);
            if (page > 0) AddLobbyButton(280, 229, 45, 40, () => page--);
            if (page < lastPage) AddLobbyButton(363, 229, 45, 40, () => page++);
        }
        for (int row = 0; row < 5 && page * 5 + row < visible.Count; row++)
            DrawPlayerRow(g, visible[page * 5 + row], 343 + row * 78);
    }

    void DrawPlayerRow(Graphics g, Opponent player, int y)
    {
        bool busy = player.Status != "Online";
        bool chosen = selected?.Id == player.Id;
        if (chosen)
            Box(g, 78, y - 35, 600, 70, 15, "EBF8EF", "55A98C");

        Avatar(g, player.Icon, 122, y, 24);
        DrawPlayerName(g, 160, y, 285, ink, false, player.Name);
        Dot(g, 464, y, 4, busy ? "E2A348" : "1DA373");
        string state = player.Status == "Spectating" ? "Đang xem" :
            busy ? "Đang chơi" : "Sẵn sàng";
        LabelAt(g, state, 475, y, 16, busy ? "93621C" : "177154");

        if (chosen)
        {
            Dot(g, 642, y, 12, green);
            Stroke(g, 637, y, 641, y + 4, white, 2);
            Stroke(g, 641, y + 4, 648, y - 4, white, 2);
        }
        else if (!busy && !waiting)
            DrawIcon(g, "\uE76C", 642, y, 15, muted);

        if (!busy && !waiting)
            AddLobbyButton(78, y - 35, 600, 70, () => { selected = player; notice = ""; });
    }

    void DrawChallenge(Graphics g)
    {
        Box(g, 722, 205, 420, 504, 24, "DFEBE2");
        Box(g, 722, 201, 420, 504, 24, white, line);
        Box(g, 722, 201, 420, 236, 24, "114F43");
        using var panel = new SolidBrush(Hex("114F43"));
        g.FillRectangle(panel, 722, 400, 420, 37);

        for (int x = 748; x < 1140; x += 37)
            Stroke(g, x, 212, x, 436, "225B50");
        for (int y = 229; y < 437; y += 37)
            Stroke(g, 728, y, 1136, y, "225B50");

        LabelAt(g, "Thách đấu", 932, 247, 24, white, true, true);
        Dot(g, 830, 326, 45, "F8FAED");
        Avatar(g, playerAvatar, 830, 326, 41);
        Dot(g, 1034, 326, 45, "F8FAED");
        if (selected != null) Avatar(g, selected.Icon, 1034, 326, 41);
        else LabelAt(g, "?", 1034, 326, 28, green, true, true);
        LabelAt(g, "VS", 932, 325, 26, "FAD68C", true, true);
        DrawPlayerName(g, 739, 397, 182, white, true);
        DrawPlayerName(g, 943, 397, 182, white, true, selected?.Name ?? "Chờ đối thủ");
    }

    void DrawInviteControls(Graphics g)
    {
        LabelAt(g, "Cỡ bàn cờ", 749, 473, 18, ink, true);
        for (int i = 0; i < boardSizes.Length; i++)
        {
            int size = boardSizes[i];
            int x = 752 + i * 92;
            bool chosen = size == boardSize;

            Box(g, x, 498, 83, 46, 12, chosen ? "E1F4E9" : white, chosen ? green : line);
            LabelAt(g, $"{size} × {size}", x + 41, 521, 16, chosen ? green : muted, true, true);
            if (!waiting)
                AddLobbyButton(x, 498, 83, 46, () => SelectBoardSize(size));
        }

        bool canSend = selected != null && !waiting && listError == "";
        Box(g, 752, 572, 359, 57, 15, canSend ? green : muted);
        string caption = inMatch ? "Đã vào trận" : waiting ? "Đang chờ…" : "Gửi lời mời";
        LabelAt(g, caption, 932, 600, 19, white, true, true);
        if (canSend) AddLobbyButton(752, 572, 359, 57, SendInvite);
        string hint = listError != "" ? listError : notice;
        if (hint == "") hint = selected == null ? "Chưa có đối thủ sẵn sàng." :
            "Đối thủ sẽ thấy cỡ bàn trong lời mời.";
        LabelAt(g, hint, 932, 663, 15, muted, false, true);
    }

    void DrawPlayerName(Graphics g, int x, int y, int width, string color, bool center = false, string? name = null)
    {
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Hex(color));
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Trimming = StringTrimming.EllipsisCharacter,
            LineAlignment = StringAlignment.Center,
            Alignment = center ? StringAlignment.Center : StringAlignment.Near
        };
        g.DrawString(name ?? playerName, font, brush, new RectangleF(x, y - 17, width, 34), format);
    }

    #endregion

    #region 10. Các hàm hỗ trợ vẽ giao diện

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

    static void PrepareDrawing(Graphics g, Control target, int width, int height, int x, int y)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(target.Width / (float)width, target.Height / (float)height);
        g.TranslateTransform(-x, -y);
    }

    static Color Hex(string hex) => ColorTranslator.FromHtml("#" + hex);
    void Box(Graphics g, int x, int y, int w, int h, int r, string fill, string? edge = null)
    {
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(new Rectangle(x, y, w, h), new Size(r, r));
        using var brush = new SolidBrush(Hex(fill));
        g.FillPath(brush, path);
        if (edge != null) { using var pen = new Pen(Hex(edge), 1.4f); g.DrawPath(pen, path); }
    }
    void Dot(Graphics g, float x, float y, float r, string fill)
    {
        using var b = new SolidBrush(Hex(fill));
        g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
    }
    void Stroke(Graphics g, float x, float y, float a, float b, string color, float width = 1)
    {
        using var p = new Pen(Hex(color), width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(p, x, y, a, b);
    }
    void LabelAt(Graphics g, string s, int x, int y, int px, string color = ink, bool bold = false, bool center = false, string family = "Segoe UI")
    {
        using var f = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        using var b = new SolidBrush(Hex(color));
        using var format = new StringFormat { Alignment = center ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center };
        g.DrawString(s, f, b, new PointF(x, y), format);
    }
    void DrawIcon(Graphics g, string glyph, int x, int y, int size, string color) => LabelAt(g, glyph, x, y, size, color, false, true, "Segoe MDL2 Assets");

    // Mỗi người có một hình đại diện riêng.
    void Avatar(Graphics g, int id, int x, int y, int radius)
    {
        string[] bg = { "FFE2B4", "CDE6F5", "E5D9FA", "FFD9CC", "D7EBC3", "F6D5DE" };
        string[] fur = { "E88C3F", "789CBC", "FFFBF3", "D56A4B", "92B762", "FFF7EB" };
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(radius / 40f, radius / 40f);
        Dot(g, 0, 0, 40, bg[id]);
        string c = fur[id];
        foreach (int sign in new[] { -1, 1 })
        {
            int a = sign * 16;
            if (id == 0 || id == 3)
            {
                using var b = new SolidBrush(Hex(c));
                g.FillPolygon(b, new[] { new Point(a - sign * 12, -13), new Point(a + sign * 5, -25), new Point(a + sign * 8, 1) });
            }
            else if (id == 5) Box(g, a - 6, -30, 13, 31, 6, c);
            else Dot(g, a, -13, 10, c);
        }
        Dot(g, 0, 3, 24, c);
        if (id == 2) { Dot(g, -16, -13, 9, ink); Dot(g, 16, -13, 9, ink); Dot(g, -10, 1, 7, ink); Dot(g, 10, 1, 7, ink); }
        if (id == 0 || id == 3) { Dot(g, -7, 12, 12, "FFF1D9"); Dot(g, 7, 12, 12, "FFF1D9"); }
        foreach (int sign in new[] { -1, 1 })
        {
            Dot(g, 10 * sign, 1, 2.7f, id == 2 ? white : ink);
            Dot(g, 15 * sign, 8, 2.7f, "F7A18B");
        }
        Dot(g, 0, 7, 2.6f, ink);
        Stroke(g, 0, 9, -3, 12, ink, 1.7f); Stroke(g, 0, 9, 3, 12, ink, 1.7f);
        g.Restore(state);
    }

    #endregion

}
