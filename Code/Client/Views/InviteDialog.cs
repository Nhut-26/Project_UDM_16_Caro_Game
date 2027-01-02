using System.Drawing.Drawing2D;

namespace caro.client;

// Hiển thị lời mời và trả lựa chọn của người chơi về sảnh.
public sealed class InviteDialog : Form
{
    readonly string senderName;
    readonly int boardSize;
    readonly int avatarId;
    readonly Action<Graphics, int, int, int, int> drawAvatar;
    readonly float scale;
    readonly Font buttonFont;

    public InviteDialog(string name, int avatar, int size, float zoom,
        Action<Graphics, int, int, int, int> avatarPainter)
    {
        senderName = name;
        avatarId = avatar;
        boardSize = size;
        drawAvatar = avatarPainter;
        scale = Math.Clamp(zoom, 0.9f, 2.5f);
        Text = senderName;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(Px(456), Px(404));
        DoubleBuffered = true;
        BackColor = Color.White;
        Round(this, 25);

        buttonFont = new Font("Segoe UI", Px(17), FontStyle.Bold, GraphicsUnit.Pixel);
        var decline = CreateButton("Từ chối", 32, 156, "EDF4EF", "245046", DialogResult.No);
        var accept = CreateButton("Chấp nhận", 200, 224, "096B56", "FFFFFF", DialogResult.Yes);
        AcceptButton = accept;
        CancelButton = decline;
        ActiveControl = accept;
    }

    int Px(int n) => (int)Math.Round(n * scale);
    static Color Hex(string hex) => ColorTranslator.FromHtml("#" + hex);

    void Round(Control c, int radius)
    {
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(c.ClientRectangle, new Size(Px(2 * radius), Px(2 * radius)));
        c.Region = new Region(path);
    }

    Button CreateButton(string label, int x, int width, string fill, string ink, DialogResult result)
    {
        var b = new Button
        {
            Text = label,
            DialogResult = result,
            Font = buttonFont,
            BackColor = Hex(fill),
            ForeColor = Hex(ink),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Hex(result == DialogResult.Yes ? "085744" : "DDEBE2");
        b.SetBounds(Px(x), Px(320), Px(width), Px(52));
        Round(b, 14);
        Controls.Add(b);
        return b;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) buttonFont?.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);
        // Nền lưới và các dấu X O phía trên.
        using var header = new SolidBrush(Hex("114F43"));
        using var grid = new Pen(Hex("286254"));
        using var gold = new Pen(Hex("FFDA89"), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.FillRectangle(header, -1, -1, 458, 119);
        for (int x = 12; x < 456; x += 36) g.DrawLine(grid, x, 0, x, 117);
        for (int y = 15; y < 117; y += 36) g.DrawLine(grid, 0, y, 456, y);
        foreach (var (x, y, r) in new[] { (105, 67, 6), (321, 34, 5), (351, 91, 4), (156, 26, 3) })
        {
            g.DrawLine(gold, x - r, y, x + r, y);
            g.DrawLine(gold, x, y - r, x, y + r);
        }
        using var mark = new Pen(Hex("87C4AB"), 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(mark, 141, 77, 160, 91);
        g.DrawLine(mark, 144, 94, 157, 74);
        g.DrawEllipse(gold, 284, 62, 22, 22);
        g.FillEllipse(Brushes.White, 174, 41, 108, 108);
        drawAvatar(g, avatarId, 228, 95, 48);

        void Center(string text, int y, int pixels, string color, bool bold = true)
        {
            using var font = new Font("Segoe UI", pixels, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Hex(color));
            using var fmt = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            };
            g.DrawString(text, font, brush, new RectangleF(15, y - 22, 426, 44), fmt);
        }
        Center(senderName, 173, 28, "123F36");
        Center("mời bạn chơi Caro.", 213, 17, "45685F", false);
        // Nhãn hiển thị kích thước bàn cờ.
        using var badge = new GraphicsPath();
        badge.AddRoundedRectangle(new Rectangle(120, 245, 216, 44), new Size(34, 34));
        using var mint = new SolidBrush(Hex("E8F5EC"));
        g.FillPath(mint, badge);
        using var board = new Pen(Hex("096B56"), 1.5f);
        g.DrawRectangle(board, 145, 258, 18, 18);
        for (int i = 6; i <= 12; i += 6)
        {
            g.DrawLine(board, 145 + i, 258, 145 + i, 276);
            g.DrawLine(board, 145, 258 + i, 163, 258 + i);
        }
        g.TranslateTransform(15, 0);
        Center($"Cỡ bàn   {boardSize} × {boardSize}", 266, 17, "096B56");
    }
}