# LUỒNG NHẬP BIỆT DANH, CHỌN CỠ BÀN VÀ PHẢN HỒI LỜI MỜI (SCRUM-09)

Dự án **UDM_16 — Game Caro trực tuyến**

**Tuần 2 · Client WinForms · Bảo Ngọc**  
Phiên bản kiểm thử [728fe79](https://github.com/Nhut-26/Project_UDM_16_Caro_Game/commit/728fe79) trên nhánh `feature/SCRUM-09-sanh-online-va-loi-moi`.

> **Phạm vi kiểm thử** — Hai cửa sổ WinForms đã kết nối đồng thời tới Server qua TCP. Danh sách người chơi, lời mời và phản hồi vẫn dùng dữ liệu mẫu trên từng Client. Việc hai người chơi thấy biệt danh của nhau và trao đổi lời mời qua Server còn chờ kiểm thử tích hợp.

---

## 1. Luồng thao tác

![Luồng nhập biệt danh, kết nối TCP và xử lý lời mời mẫu](SCRUM-09/00-Luong-thao-tac.svg)

[LobbyView.cs](../Code/Client/Views/LobbyView.cs) quản lý màn nhập tên, kết nối và sảnh. [InviteDialog.cs](../Code/Client/Views/InviteDialog.cs) hiển thị người mời, cỡ bàn và trả lựa chọn về sảnh.

## 2. Nhập biệt danh và kết nối

### 2.1. Chọn ảnh đại diện và nhập tên

Người chơi chọn một trong sáu ảnh đại diện, nhập biệt danh tối đa 24 ký tự rồi bấm **Vào sảnh** hoặc nhấn **Enter**. Trong lần chạy này, người chơi dùng biệt danh **Ngọc**.

![Hình 1. Màn nhập biệt danh Ngọc và chọn ảnh đại diện](SCRUM-09/01-Nhap-ten.png)

### 2.2. Để trống biệt danh

`SubmitNicknameAsync()` bỏ khoảng trắng ở hai đầu. Nếu tên còn lại rỗng, Client giữ người chơi ở màn nhập tên, đánh dấu ô nhập và nhắc nhập lại trước khi mở kết nối.

![Hình 2. Viền đỏ và lời nhắc khi tên trống](SCRUM-09/02-Ten-trong.png)

### 2.3. Server chưa chạy

Khi nhập tên hợp lệ, Client đọc địa chỉ và cổng trong [App.config](../Code/Client/App.config). Trong lúc chờ, ô nhập và nút vào sảnh tạm khóa. Nếu kết nối thất bại, người chơi có thể thử lại với tên đã nhập.

![Hình 3. Client báo không kết nối được khi Server chưa chạy](SCRUM-09/03-Loi-ket-noi.png)

### 2.4. Kết nối thành công

Khi Server lắng nghe tại `127.0.0.1:5000`, Ngọc bấm **Vào sảnh** lần nữa. Client mở sảnh và hiển thị tên ở góc trên bên phải. Nhãn **Dữ liệu mẫu** dành cho danh sách người chơi. Năm tên trên giao diện được khai báo sẵn trong Client.

![Hình 4. Sảnh sau khi kết nối TCP thành công](SCRUM-09/04-Sanh.png)

## 3. Chọn đối thủ và cỡ bàn

### 3.1. Lọc người chơi sẵn sàng

Chọn **Sẵn sàng** để thu danh sách mẫu từ năm người xuống ba người. Chọn **Thịnh** rồi chọn cỡ bàn. Trong lần kiểm tra, cả bốn lựa chọn **13 × 13**, **15 × 15**, **19 × 19** và **22 × 22** đều cập nhật đúng giá trị. Hình dưới ghi lại lựa chọn cuối cùng.

![Hình 5. Chọn Thịnh và bàn 19 × 19](SCRUM-09/05-Chon-ban.png)

### 3.2. Gửi và hủy lời mời mẫu

Khi bấm **Gửi lời mời**, nút chuyển thành **Hủy lời mời**. Trong lúc chờ, người chơi không thể đổi đối thủ hoặc cỡ bàn. Bấm **Hủy lời mời** để chọn lại. Thao tác này chỉ thay đổi trạng thái trên cửa sổ hiện tại.

![Hình 6. Trạng thái chờ Thịnh phản hồi và nút hủy](SCRUM-09/06-Cho-phan-hoi.png)

## 4. Nhận và phản hồi lời mời mẫu

Để kiểm tra độc lập phía người nhận, hủy lời mời trước đó rồi chọn **Minh, bàn 15 × 15**. Trong bản Debug, nhấn **F2** để mô phỏng Thịnh mời chơi bàn **19 × 19**. Người nhận có thể xem tên và cỡ bàn trước khi quyết định.

![Hình 7. Hộp thoại hiển thị Thịnh và cỡ bàn trước khi xác nhận](SCRUM-09/07-Loi-moi.png)

### 4.1. Từ chối

Chọn **Từ chối**. Hộp thoại đóng và sảnh vẫn giữ **Minh, bàn 15 × 15**.

![Hình 8. Lựa chọn ban đầu được giữ sau khi từ chối](SCRUM-09/08-Tu-choi.png)

### 4.2. Chấp nhận

Nhấn **F2** lần nữa rồi chọn **Chấp nhận**. Sau khi đóng thông báo, khung thách đấu chuyển sang **Thịnh, bàn 19 × 19**. Hàm `AcceptSampleInvite()` cập nhật lựa chọn tại máy. Bước này chưa tạo trận trên Server.

![Hình 9. Sảnh cập nhật người chơi và cỡ bàn sau khi chấp nhận](SCRUM-09/09-Chap-nhan.png)

## 5. Rời sảnh và mất kết nối

Khi người chơi chủ động nhấn **Esc** ở sảnh, Client ngắt phiên và quay về màn nhập tên. Khi dừng Server trong lúc Ngọc còn ở sảnh, Client nhận sự kiện `ConnectionLost`, quay về màn nhập tên và báo mất kết nối. Biệt danh vẫn được giữ để thử lại.

![Hình 10. Thông báo mất kết nối khi Server dừng](SCRUM-09/10-Mat-ket-noi.png)

---

## 6. Minh chứng kết nối TCP và cách kiểm tra lại

### 6.1. Nhật ký hai kết nối đồng thời

Bản chạy thử sử dụng .NET 11 trên Windows. Công cụ kiểm thử mở hai cửa sổ Client trong cùng tiến trình, mỗi cửa sổ có một kết nối riêng đến tiến trình Server. Ảnh được xuất từ các cửa sổ WinForms trong lần chạy thử. Trích nhật ký Server bên dưới.

```text
[2026-12-27T17:18:41.573+07:00] [INFO] [SERVER] Listening on 127.0.0.1:5000 (timeout=120s, maxBytes=8192)
[2026-12-27T17:18:42.404+07:00] [INFO] [CONNECT] session=a629fa843d21 endpoint=127.0.0.1:65189 active=1
[2026-12-27T17:18:42.533+07:00] [INFO] [CONNECT] session=0e85b99415f2 endpoint=127.0.0.1:65190 active=2
[2026-12-27T17:18:42.598+07:00] [INFO] [DISCONNECT] session=0e85b99415f2 endpoint=127.0.0.1:65190 reason="Remote client disconnected" active=1
```

Hai mã phiên và hai cổng nguồn khác nhau cho thấy Server nhận hai kết nối. Khi cửa sổ thứ hai rời sảnh, số phiên giảm từ `active=2` về `active=1`. Log này xác nhận số phiên TCP. Server chưa nhận biệt danh từ hai cửa sổ.

### 6.2. Chạy lại trong Visual Studio

1. Mở PowerShell tại thư mục gốc của dự án. Chạy `dotnet run --project Code/Client/client.csproj` khi Server đang tắt để thử tên trống và lỗi kết nối.
2. Mở PowerShell thứ hai tại cùng thư mục, chạy `dotnet run --project Code/Server/Server.csproj` và chờ dòng `Listening`.
3. Quay lại Client, nhập **Ngọc** rồi bấm **Vào sảnh**. Mở thêm một Client bằng `dotnet run --no-build --project Code/Client/client.csproj` trong PowerShell thứ ba. Nhập **Minh** rồi vào sảnh.
4. Kiểm tra `active=2` ở Server. Cho Minh rời sảnh bằng **Esc** và kiểm tra `active=1`.
5. Trên Client Ngọc, thử các bước ở mục 3 và 4. Dùng cấu hình **Debug** để bật phím **F2**.
6. Nhấn **Ctrl + C** tại cửa sổ Server. Kiểm tra thông báo mất kết nối trên Client. Server mặc định đóng phiên sau 120 giây nếu không nhận dữ liệu.

### 6.3. Tiêu chí còn chờ tích hợp

- [ ] Hai Client gửi biệt danh và thấy tên nhau trong danh sách do Server trả về.
- [ ] Ngọc chọn cỡ bàn và gửi lời mời. Minh nhận đúng tên người mời và cỡ bàn mà không dùng F2.
- [ ] Thử hai lượt riêng để cả hai Client cùng nhận kết quả chấp nhận và từ chối.
- [ ] Kiểm tra thông báo khi biệt danh bị trùng, đối thủ rời sảnh hoặc lời mời hết hạn.

