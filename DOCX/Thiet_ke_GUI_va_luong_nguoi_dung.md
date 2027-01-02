# THIẾT KẾ GIAO DIỆN VÀ LUỒNG NGƯỜI DÙNG (SCRUM-2)

Dự án **UDM_16 — Game Caro trực tuyến**

Người chơi nhập biệt danh, chọn cỡ bàn tại sảnh rồi mở bàn cờ mẫu. Tài liệu mô tả cách hai màn hình phản hồi khi người chơi nhập thiếu thông tin, chờ kết nối, vào bàn hoặc thử lại sau lỗi.

---

## 1. Phạm vi hiện thực trong SCRUM-2

Ứng dụng Client sử dụng C# và Windows Forms trên .NET 10 (`net10.0-windows`). Trong thư mục `Code/Client/` của bản kiểm thử, ba tệp đảm nhiệm các công việc sau.

| Tệp | Vai trò |
| --- | --- |
| `Program.cs` | Khởi động ứng dụng và mở sảnh. |
| `LobbyView.cs` | Nhận biệt danh, cỡ bàn và hiển thị trạng thái kết nối mẫu. |
| `GameView.cs` | Vẽ lưới, quân mẫu, hiển thị lượt X và đếm ngược 30 giây. |

> SCRUM-2 dùng dữ liệu mẫu để duyệt bố cục. Trạng thái “Đã kết nối” do Client mô phỏng. Phiên bản này chưa trao đổi dữ liệu qua socket, xử lý nước đi hoặc phân định thắng thua.

---

## 2. Wireframe và bố cục giao diện

### 2.1. Sảnh (`LobbyView`)

```text
┌──────────────────────┬──────────────────────────────┐
│                      │             Caro             │
│    ┌─┬─┬─┬─┬─┐       │ Biệt danh                    │
│    │ │ │ │ │ │       │ [ Nhập biệt danh           ] │
│    │ │X│O│ │ │       │                              │
│    │ │ │X│ │ │       │ Cỡ bàn cờ                    │
│    │ │O│ │X│ │       │ [ 15 × 15                ▾ ] │
│    │ │ │ │ │ │       │ ☐ Giả lập lỗi kết nối        │
│    └─┴─┴─┴─┴─┘       │ [       Vào bàn mẫu        ] │
│       Sảnh Caro      │ Chưa kết nối                 │
└──────────────────────┴──────────────────────────────┘
```

Cột trái chiếm 46% chiều rộng của khung và hiển thị bàn 5 × 5 để minh họa. Cột phải chiếm 54%, đặt các thao tác theo thứ tự từ trên xuống. Khi chọn cỡ bàn khác, hình minh họa bên trái vẫn giữ nguyên.

- **Biệt danh** cho phép nhập tối đa 24 ký tự. Nếu tên chỉ gồm khoảng trắng, sảnh nhắc nhập lại và đưa con trỏ về ô tên.
- **Cỡ bàn cờ** gồm 13 × 13, 15 × 15, 19 × 19 và 22 × 22. Sảnh chọn sẵn 15 × 15.
- **Giả lập lỗi kết nối** giúp kiểm tra tình huống thất bại. Người chơi bấm **Vào bàn mẫu** hoặc nhấn Enter để bắt đầu.

### 2.2. Bàn cờ và đồng hồ (`GameView`)

```text
┌──────────────────────────────────────────┐
│ Bàn Caro 15 × 15                  00:30  │
│ Minh (X) · An (O) · Lượt X               │
│             ┌─────────────┐              │
│             │    · · ·    │              │
│             │    · X ·    │              │
│             │    O X O    │              │
│             │    · · ·    │              │
│             └─────────────┘              │
│ [ Về sảnh ]                              │
└──────────────────────────────────────────┘
```

Wireframe chỉ minh họa vùng giữa bàn. Khi mở cửa sổ, `GameView` nhận biệt danh và số ô mỗi cạnh từ sảnh. Bàn cờ lấy kích thước theo cạnh ngắn hơn của vùng vẽ để các ô vẫn vuông khi thay đổi kích thước cửa sổ.

Đồng hồ ở góc trên bên phải bắt đầu từ **00:30** khi bàn xuất hiện. `Stopwatch` đo thời gian đã trôi qua, còn `Timer` cập nhật số giây trên màn hình. Khi đồng hồ về **00:00**, dòng thông tin lượt báo hết giờ. Người chơi có thể bấm **Về sảnh** hoặc Esc ngay cả khi đồng hồ còn chạy.

---

## 3. Luồng người dùng và trạng thái kết nối

### 3.1. Sơ đồ thao tác

Sơ đồ dưới đây mô tả quá trình người chơi từ khi mở ứng dụng,
nhập biệt danh, lựa chọn kích thước bàn cờ cho đến khi vào bàn.
Trong trường hợp thông tin không hợp lệ hoặc kết nối thất bại,
người chơi có thể thực hiện lại thao tác.

<p align="center">
  <img src="../Extra/SCRUM-02/LuongNguoiDung.svg"
       alt="Sơ đồ luồng người dùng"
       width="650">
</p>

<p align="center">
  <em>Hình 1. Sơ đồ luồng thao tác của người chơi.</em>
</p>

### 3.2. Phản hồi của sảnh

| Trạng thái | Khi nào xuất hiện | Người chơi thấy gì? |
| --- | --- | --- |
| Chưa kết nối | Vừa mở sảnh hoặc đóng bàn | Chữ xám, các ô nhập sẵn sàng. |
| Đang kết nối | Tên hợp lệ | Chữ nâu trong khoảng 1,5 giây. Nút bị khóa để tránh mở nhiều bàn. |
| Đã kết nối | Không bật giả lập lỗi | Chữ xanh trong khoảng 1 giây trước khi mở bàn. |
| Kết nối thất bại | Bật giả lập lỗi | Thông báo đỏ, nút đổi thành **Thử lại**. |

Lỗi biệt danh xảy ra trước bước chờ. Khi tên trống, ứng dụng vẫn ở sảnh và chưa bắt đầu mô phỏng kết nối.

---

## 4. Sơ đồ tuần tự khi mở bàn và quay lại

```mermaid
sequenceDiagram
    actor P as Người chơi
    participant L as LobbyView
    participant G as GameView
    P->>L: Nhập Minh, chọn 15 × 15 và vào bàn
    L->>L: Kiểm tra tên và khóa thao tác
    Note over L: Chờ mô phỏng 1,5 giây
    alt Bật giả lập lỗi
        L-->>P: Báo lỗi và cho phép thử lại
    else Kết nối mẫu thành công
        L-->>P: Hiện Đã kết nối trong 1 giây
        L->>G: Truyền Minh và 15, mở bằng ShowDialog
        G-->>P: Hiện bàn và đồng hồ
        P->>G: Bấm Về sảnh
        G-->>L: Đóng cửa sổ bàn cờ
        L-->>P: Giữ Minh và 15 × 15, hiện Chưa kết nối
    end
```

---

## 5. Minh chứng kiểm thử giao diện

Bản kiểm thử dùng hai form từ commit `4eea4b6`. Chương trình kiểm thử riêng thao tác trên các điều khiển WinForms và ghi lại các bước đã qua. Có thể chạy lại thủ công bằng cách mở `client.csproj`, nhấn F5 rồi làm theo bảng dưới đây.

| Mã | Thao tác | Kết quả quan sát |
| --- | --- | --- |
| TC01 | Mở sảnh, để trống tên và bấm vào bàn | Sảnh nhắc nhập biệt danh. |
| TC02 | Nhập Minh, bật giả lập lỗi rồi vào bàn | Nút bị khóa khi chờ. Khi báo lỗi, nút cho phép thử lại. |
| TC03 | Bỏ chọn giả lập lỗi rồi thử lại | Sảnh báo thành công và mở bàn. |
| TC04 | Lần lượt chọn 13, 15, 19 và 22 ô mỗi cạnh | Tiêu đề của từng bàn khớp với lựa chọn. Đồng hồ bắt đầu đếm. |
| TC05 | Chờ hết lượt trên bàn 15 × 15 | Đồng hồ dừng ở 00:00. |
| TC06 | Bấm Về sảnh sau mỗi lần mở bàn | Nút vào bàn hoạt động lại và trạng thái trở về Chưa kết nối. |

### 5.1. Nhật ký chạy thử

Mỗi dòng dưới đây là một mốc kiểm tra đã qua. `timeout` ghi nhận đồng hồ lượt chơi về 0. Các dòng `return` ghi nhận việc quay về sảnh.

```text
blank
waiting
error
connected
size 13 × 13
timer
return
connected
size 15 × 15
timer
timeout
return
connected
size 19 × 19
timer
return
connected
size 22 × 22
timer
return
```

---

### 5.2. Ảnh giao diện khi chạy thử

Ảnh ghi bằng DrawToBitmap trên các form đang chạy. Viền cửa sổ có thể khác khi mở trực tiếp.

**Hình 1. Sảnh ban đầu**

![Sảnh ban đầu](../Extra/SCRUM-02/01-Sanh.png)

**Hình 2. Cảnh báo tên trống**

![Cảnh báo tên trống](../Extra/SCRUM-02/02-Trong.png)

**Hình 3. Kết nối thất bại**

![Kết nối thất bại](../Extra/SCRUM-02/03-Loi.png)

**Hình 4. Đang kết nối**

![Đang kết nối](../Extra/SCRUM-02/04-Cho.png)

**Hình 5. Đã kết nối**

![Đã kết nối](../Extra/SCRUM-02/05-ThanhCong.png)

**Hình 6. Bàn 13 × 13**

![Bàn 13 × 13](../Extra/SCRUM-02/06-Ban-13.png)

**Hình 7. Bàn 15 × 15**

![Bàn 15 × 15](../Extra/SCRUM-02/06-Ban-15.png)

**Hình 8. Bàn 19 × 19**

![Bàn 19 × 19](../Extra/SCRUM-02/06-Ban-19.png)

**Hình 9. Bàn 22 × 22**

![Bàn 22 × 22](../Extra/SCRUM-02/06-Ban-22.png)

**Hình 10. Hết giờ**

![Hết giờ](../Extra/SCRUM-02/07-HetGio.png)

**Hình 11. Quay về sảnh**

![Quay về sảnh](../Extra/SCRUM-02/08-VeSanh.png)

---
