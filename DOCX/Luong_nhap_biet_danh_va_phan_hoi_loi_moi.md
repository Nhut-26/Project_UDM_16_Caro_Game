# Sảnh trực tuyến và phản hồi lời mời (SCRUM-09)

**UDM_16 — Game Caro trực tuyến** · Tuần 2 · Client WinForms · Phan Bảo Ngọc

Phiên bản kiểm thử [1874d35](https://github.com/Nhut-26/Project_UDM_16_Caro_Game/commit/1874d35) · Nhánh `feature/SCRUM-09-sanh-online-va-loi-moi`

Hai người chơi vào sảnh bằng biệt danh, thấy nhau trong danh sách trực tuyến và trao đổi lời mời qua TCP. Lần chạy này kiểm tra cả bốn cỡ bàn. Mỗi cỡ bàn được dùng cho một tình huống riêng.

| Cỡ bàn | Thao tác | Kết quả quan sát |
|---|---|---|
| 19 × 19 | Minh từ chối | Ngọc nhận phản hồi và có thể mời lại. |
| 13 × 13 | Minh không trả lời | Cả hai thấy thông báo hết hạn. |
| 22 × 22 | Dừng Server khi Minh đang xem lời mời | Hộp thoại đóng, cả hai về màn nhập tên. |
| 15 × 15 | Khởi động lại Server, vào lại sảnh và chấp nhận | Server ghi nhận trận, cả hai Client cập nhật trạng thái. |

## 1. Luồng thao tác

![Từ nhập tên đến quyết định của người nhận và cách trở lại sảnh khi mất kết nối](../Extra/SCRUM-09/00-Luong-thao-tac.svg)

[LobbyView.cs](../Code/Client/Views/LobbyView.cs) quản lý trạng thái sảnh. [LobbyController.cs](../Code/Client/Controllers/LobbyController.cs) gửi yêu cầu qua [NetworkClient.cs](../Code/Client/Networking/NetworkClient.cs). Client xử lý phản hồi theo `requestId` và nhận thông báo từ Server qua sự kiện. [InviteDialog.cs](../Code/Client/Views/InviteDialog.cs) hiển thị tên người mời và cỡ bàn trước khi người nhận quyết định.

## 2. Nhập biệt danh và vào sảnh

Người chơi chọn ảnh đại diện, nhập biệt danh tối đa 24 ký tự rồi bấm **Vào sảnh** hoặc nhấn **Enter**. Client bỏ khoảng trắng ở hai đầu. Nếu tên còn lại rỗng, Client nhắc nhập lại trước khi mở kết nối.

| 01 · Nhập tên Ngọc | 02 · Chỉ nhập khoảng trắng |
|---|---|
| ![Nhập biệt danh Ngọc](../Extra/SCRUM-09/01-Nhap-ten.png) | ![Client đánh dấu ô nhập và yêu cầu nhập tên](../Extra/SCRUM-09/02-Ten-trong.png) |

Khi Server chưa chạy, Client báo lỗi kết nối và cho thử lại. Sau khi Server khởi động, Ngọc vào sảnh thành công. Client thứ hai dùng cùng biệt danh nên Server từ chối. Người chơi đổi tên thành **Minh** rồi vào lại.

| 03 · Server chưa chạy | 04 · Biệt danh đã có người dùng |
|---|---|
| ![Lỗi kết nối tại Client Ngọc](../Extra/SCRUM-09/03-Loi-ket-noi.png) | ![Client thứ hai bị từ chối vì trùng tên Ngọc](../Extra/SCRUM-09/04-Trung-biet-danh.png) |

## 3. Danh sách trực tuyến

Sau khi nhận `JOIN_LOBBY_RESPONSE`, Client lưu mã phiên của mình. Sảnh lấy danh sách qua `ListOnlineAsync()` khi vừa mở và làm mới mỗi 2 giây. Mỗi cửa sổ ẩn chính người đang sử dụng, nên khi có hai người kết nối thì mỗi bên thấy **một đối thủ**.

| 05 · Ngọc thấy Minh | 06 · Minh thấy Ngọc |
|---|---|
| ![Sảnh của Ngọc có Minh trong danh sách](../Extra/SCRUM-09/05-Sanh-Ngoc.png) | ![Sảnh của Minh có Ngọc trong danh sách](../Extra/SCRUM-09/06-Sanh-Minh.png) |

Bộ lọc **Sẵn sàng** chỉ giữ người có trạng thái `Online`. Client lưu đối thủ theo mã phiên để tránh chọn nhầm khi danh sách đổi thứ tự. Ảnh đại diện của đối thủ được chọn cục bộ theo mã phiên nên có thể khác ảnh người đó chọn trên máy mình.

## 4. Gửi và phản hồi lời mời

### 4.1. Minh từ chối bàn 19 × 19

Ngọc chọn Minh và bấm **Gửi lời mời**. Client gửi `targetSessionId` và `boardSize`. Khi đang chờ, Ngọc không thể đổi đối thủ hoặc cỡ bàn. Minh nhận `INVITE_RECEIVED` và xem thông tin trước khi quyết định.

| 07 · Ngọc đang chờ phản hồi | 08 · Minh nhận lời mời từ Ngọc |
|---|---|
| ![Ngọc đã gửi lời mời bàn 19 × 19](../Extra/SCRUM-09/07-Cho-phan-hoi.png) | ![Minh thấy tên Ngọc và cỡ bàn 19 × 19](../Extra/SCRUM-09/08-Nhan-loi-moi.png) |

Minh chọn **Từ chối**. Server gửi `INVITE_REJECTED` cho Ngọc. Ở ảnh 09, nút **Gửi lời mời** đã hoạt động trở lại.

### 4.2. Lời mời bàn 13 × 13 hết hạn

Ngọc mời lại và Minh để nguyên hộp thoại. Client đối chiếu thời điểm hiện tại với `expiresAt` do Server trả về. Khi hết hạn, hộp thoại tự đóng. Hai bên cùng thấy **Lời mời đã hết hạn**. Do Client kiểm tra theo chu kỳ làm mới danh sách, thông báo có thể xuất hiện sau mốc hết hạn.

| 09 · Ngọc nhận kết quả từ chối | 10 · Lời mời tiếp theo hết hạn |
|---|---|
| ![Đối thủ đã từ chối](../Extra/SCRUM-09/09-Tu-choi.png) | ![Bàn 13 × 13 hết thời gian chờ](../Extra/SCRUM-09/10-Het-han.png) |

### 4.3. Mất kết nối khi đang nhận lời mời bàn 22 × 22

Dừng đột ngột tiến trình Server khi Minh đang xem lời mời. Hộp thoại và lớp nền tối đóng lại. Hai Client trở về màn nhập biệt danh và báo mất kết nối.

| 11 · Hộp thoại trước khi ngắt | 12 · Client Minh sau khi ngắt |
|---|---|
| ![Minh đang xem lời mời bàn 22 × 22](../Extra/SCRUM-09/11-Truoc-khi-ngat.png) | ![Mất kết nối và có thể bấm Vào sảnh để thử lại](../Extra/SCRUM-09/12-Mat-ket-noi.png) |

### 4.4. Vào lại sảnh và chấp nhận bàn 15 × 15

Khởi động lại Server, giữ nguyên hai tiến trình Client. Ngọc và Minh bấm **Vào sảnh** để tạo phiên mới. Ngọc gửi lời mời bàn 15 × 15. Minh nhận được hộp thoại và chọn **Chấp nhận**.

![13 · Minh nhận được lời mời mới sau khi vào lại sảnh](../Extra/SCRUM-09/13-Ket-noi-lai.png)

Server gửi `ACCEPT_INVITE_RESPONSE` cho Minh và `INVITE_ACCEPTED` cho Ngọc. Nhật ký ghi nhận trận `366c313585c3` với bàn 15 × 15.

| 14 · Ngọc nhận phản hồi | 15 · Minh chấp nhận |
|---|---|
| ![Ngọc thấy Đối thủ đã đồng ý](../Extra/SCRUM-09/14-Ngoc-nhan-phan-hoi.png) | ![Minh thấy Đã nhận lời mời](../Extra/SCRUM-09/15-Minh-chap-nhan.png) |

**Giới hạn của lần kiểm thử.** Trạng thái **Đã vào trận** xác nhận kết quả lời mời ở sảnh. Việc mở bàn chơi, đồng bộ nước đi và khôi phục ván đang chơi sau mất mạng nằm ngoài lần kiểm thử này. Người gửi chưa có thao tác chủ động hủy lời mời.

## 5. Môi trường và cách kiểm tra lại

- Windows build 26300, AMD Ryzen 7 H 255, .NET SDK 11.0.101, cấu hình Debug.
- Một Server và hai Client WinForms chạy trên cùng máy qua TCP. Công cụ kiểm thử gọi các hàm giao diện trên bản sao mã nguồn và xuất ảnh từ cửa sổ WinForms. Hai Client dùng tiến trình riêng, giữ nguyên PID `27332` và `27184` qua lần khởi động lại Server.
- Lần chụp dùng cổng thử nghiệm `49383`, thời hạn lời mời 5 giây và thời gian chờ phiên 120 giây. Cấu hình mặc định của repo là `127.0.0.1:5000` với thời hạn lời mời 30 giây.
- [Trích nhật ký TCP và kết quả phản hồi](../Extra/SCRUM-09/16-Nhat-ky-kiem-thu.txt). Hai phiên ban đầu được thay bằng hai mã phiên mới sau khi Server khởi động lại.

### Chạy thủ công với cổng mặc định của repo

1. Mở PowerShell tại thư mục gốc. Khi Server đang tắt, build Client và mở hai cửa sổ.

```powershell
dotnet build .\Code\Client\client.csproj
$client = ".\Code\Client\bin\Debug\net11.0-windows\client.exe"
Start-Process $client
Start-Process $client
```

2. Thử để trống tên, sau đó nhập **Ngọc** và thử kết nối. Mở PowerShell thứ hai tại cùng thư mục và chạy Server với thời hạn lời mời ngắn.

```powershell
dotnet run --project .\Code\Server\Server.csproj -- --invite-timeout 5
```

3. Chờ dòng `Listening`. Cho Ngọc vào sảnh. Ở cửa sổ còn lại, thử tên **Ngọc** rồi đổi thành **Minh**. Kiểm tra mỗi bên thấy đối thủ.
4. Lần lượt thử các cỡ bàn theo bảng đầu tài liệu. Với bàn 22 × 22, dừng Server khi hộp thoại còn mở. Chạy lại lệnh ở bước 2, giữ hai cửa sổ Client và thử bàn 15 × 15.
5. Đối chiếu kết quả trên hai màn hình với nhật ký Server. Nếu đổi cổng, cập nhật cả [App.config](../Code/Client/App.config) và [appsettings.json](../Code/Server/appsettings.json) trước khi build lại.
