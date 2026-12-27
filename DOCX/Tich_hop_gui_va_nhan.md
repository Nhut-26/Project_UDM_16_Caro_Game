# LUỒNG I/O BẤT ĐỒNG BỘ VÀ TRẠNG THÁI GUI
**(SCRUM-13)**

**Dự án:** UDM 16 – Game Caro trực tuyến

Tài liệu mô tả luồng gửi/nhận dữ liệu bất đồng bộ giữa Client và Server, cách quản lý yêu cầu bằng `requestId`, xử lý Timeout và CancellationToken, cũng như việc chuyển các thao tác cập nhật giao diện về UI thread.

> **Phạm vi xác nhận:** Nội dung dựa trên cấu trúc và các đoạn code đã trao đổi. Những phần liên quan đến giao diện `LobbyView` cần được kiểm tra trực tiếp trước khi kết luận đã hoàn thành.

---

## 1. Phạm vi thực hiện

### 1.1. Mục tiêu

- Thực hiện gửi và nhận dữ liệu TCP bất đồng bộ.
- Quản lý yêu cầu gửi đến Server bằng `requestId`.
- Ghép phản hồi với yêu cầu tương ứng.
- Hỗ trợ Timeout và hủy tác vụ.
- Chuyển các thao tác cập nhật giao diện về UI thread.
- Hạn chế tình trạng giao diện bị treo khi chờ thao tác mạng.

### 1.2. Các file liên quan

| File | Vai trò |
|---|---|
| `ClientConfig.cs` | Đọc IP, Port và Timeout từ cấu hình. |
| `NetworkClient.cs` | Quản lý kết nối TCP, gửi và nhận dữ liệu bất đồng bộ. |
| `LobbyController.cs` | Tiếp nhận và chuyển các yêu cầu Lobby đến NetworkClient. |
| `App.config` | Lưu thông tin cấu hình kết nối. |
| `LobbyView.cs` | Giao diện Lobby, nơi tiếp nhận thao tác và hiển thị kết quả. |

### 1.3. Các chức năng chính

| Chức năng | Mô tả |
|---|---|
| `ConnectAsync()` | Kết nối TCP bất đồng bộ. |
| `SendRequestAsync()` | Gửi yêu cầu và chờ phản hồi tương ứng. |
| `ReceiveLoopAsync()` | Liên tục nhận dữ liệu từ Server. |
| `DispatchToUi()` | Chuyển thao tác cập nhật về UI thread. |
| `DisconnectAsync()` | Ngắt kết nối và xử lý các yêu cầu đang chờ. |
| `CreateRoomAsync()` | Gửi yêu cầu tạo phòng. |
| `JoinRoomAsync()` | Gửi yêu cầu tham gia phòng. |
| `GetRoomListAsync()` | Gửi yêu cầu lấy danh sách phòng. |

**Lưu ý:** Tên action và cấu trúc dữ liệu Lobby cần được đối chiếu với giao thức thực tế của Server.

---

## 2. Cấu trúc và kiến trúc xử lý

### 2.1. Cấu trúc thư mục

```text
CaroClient/
├── Config/
│   └── ClientConfig.cs
├── Networking/
│   └── NetworkClient.cs
├── Controllers/
│   └── LobbyController.cs
├── Views/
│   ├── LobbyView.cs
│   ├── GameView.cs
│   └── SpectatorView.cs
├── App.config
└── Program.cs
```

### 2.2. Mô tả các thành phần

| Thành phần | Chức năng |
|---|---|
| `NetworkClient` | Quản lý kết nối và giao tiếp TCP. |
| `SendRequestAsync()` | Gửi yêu cầu và chờ phản hồi. |
| `ReceiveLoopAsync()` | Nhận dữ liệu liên tục từ Server. |
| `requestId` | Phân biệt từng yêu cầu và phản hồi tương ứng. |
| `DispatchToUi()` | Đưa thao tác cập nhật về UI thread. |
| `LobbyController` | Kết nối các thao tác Lobby với NetworkClient. |
| `LobbyView` | Hiển thị thông tin và nhận thao tác từ người dùng. |

### 2.3. Sơ đồ kiến trúc

```mermaid
flowchart TD
    A["LobbyView"] --> B["LobbyController"]
    B --> C["NetworkClient"]
    C --> D["SendRequestAsync"]
    D --> E["TCP Server"]
    E --> F["ReceiveLoopAsync"]
    F --> G["Kiểm tra requestId"]
    G --> H["DispatchToUi"]
    H --> A
```

**Hình 1. Kiến trúc giao tiếp bất đồng bộ giữa Client và Server.**

---

## 3. Luồng I/O bất đồng bộ

### 3.1. Luồng gửi yêu cầu

Khi người dùng thực hiện thao tác trong Lobby, Controller tạo yêu cầu và chuyển đến NetworkClient để gửi đến Server.

Quy trình:

1. Người dùng thao tác trên `LobbyView`.
2. `LobbyController` tiếp nhận yêu cầu.
3. Tạo `requestId` để định danh yêu cầu.
4. Chuyển dữ liệu thành JSON.
5. Gọi `SendRequestAsync()`.
6. NetworkClient gửi dữ liệu qua TCP.
7. Chờ phản hồi tương ứng từ Server.

```mermaid
flowchart TD
    A([Bắt đầu]) --> B["Người dùng thao tác Lobby"]
    B --> C["LobbyController tạo requestId"]
    C --> D["Chuyển dữ liệu thành JSON"]
    D --> E["SendRequestAsync()"]
    E --> F["Gửi dữ liệu qua TCP"]
    F --> G["Chờ phản hồi Server"]
    G --> H([Kết thúc])
```

**Hình 2. Luồng gửi yêu cầu bất đồng bộ.**

### 3.2. Luồng nhận dữ liệu

`ReceiveLoopAsync()` chịu trách nhiệm liên tục theo dõi dữ liệu được gửi về từ Server.

Quy trình:

1. Đọc dữ liệu từ luồng TCP.
2. Kiểm tra dữ liệu nhận được.
3. Phân tích thông tin phản hồi.
4. Lấy `requestId` tương ứng.
5. Tìm yêu cầu đang chờ trong danh sách quản lý.
6. Hoàn thành tác vụ chờ phản hồi.
7. Chuyển các sự kiện cần thiết về UI thread.

```mermaid
flowchart TD
    A([Bắt đầu]) --> B["ReceiveLoopAsync()"]
    B --> C["Nhận dữ liệu từ TCP"]
    C --> D{"Có dữ liệu?"}
    D -->|Có| E["Phân tích phản hồi"]
    E --> F["Lấy requestId"]
    F --> G["Tìm yêu cầu đang chờ"]
    G --> H["Hoàn thành tác vụ tương ứng"]
    H --> I["DispatchToUi() nếu cần"]
    I --> B
    D -->|Không| J["Xử lý kết thúc kết nối"]
    J --> K([Kết thúc])
```

**Hình 3. Luồng nhận và xử lý phản hồi từ Server.**

### 3.3. Quản lý `requestId`

Mỗi yêu cầu gửi đi được gắn một `requestId` riêng nhằm:
- Phân biệt các yêu cầu gửi đồng thời.
- Ghép phản hồi với yêu cầu tương ứng.
- Tránh xử lý nhầm kết quả giữa các yêu cầu.
- Hỗ trợ quản lý Timeout và hủy tác vụ.

### 3.4. Timeout và CancellationToken

| Thành phần | Chức năng |
|---|---|
| `CancellationToken` | Hỗ trợ hủy thao tác đang thực hiện. |
| `CancellationTokenSource` | Tạo và quản lý yêu cầu hủy. |
| `Task.Delay()` | Theo dõi khoảng thời gian chờ. |
| `TimeoutException` | Thông báo khi quá thời gian chờ phản hồi. |
| `TaskCompletionSource` | Đại diện cho tác vụ chờ phản hồi tương ứng. |

Khi hết thời gian chờ, yêu cầu cần được xử lý và loại khỏi danh sách chờ để tránh tồn đọng.

---

## 4. Quản lý trạng thái GUI

### 4.1. Mục tiêu

Trong ứng dụng Windows Forms, các thao tác mạng có thể mất thời gian do phụ thuộc vào Server và đường truyền. Xử lý I/O bất đồng bộ giúp giao diện tiếp tục phản hồi trong lúc chờ dữ liệu.

| Trạng thái | Biểu hiện trên giao diện |
|---|---|
| Đang kết nối | Hiển thị thông báo đang kết nối. |
| Đã kết nối | Hiển thị trạng thái kết nối thành công. |
| Đang gửi yêu cầu | Hiển thị thông báo đang xử lý. |
| Thành công | Hiển thị kết quả nhận được từ Server. |
| Timeout | Thông báo yêu cầu đã quá thời gian chờ. |
| Mất kết nối | Thông báo kết nối với Server bị gián đoạn. |
| Đã ngắt kết nối | Cập nhật trạng thái Client sau khi ngắt kết nối. |

### 4.2. `DispatchToUi()`

Windows Forms sử dụng UI thread để xử lý các thao tác liên quan đến giao diện.

`DispatchToUi()` có nhiệm vụ chuyển thao tác cập nhật giao diện về đúng UI thread thông qua `SynchronizationContext`. Điều này giúp tránh việc cập nhật trực tiếp các thành phần giao diện từ luồng nhận dữ liệu mạng.

### 4.3. Nguyên tắc xử lý GUI

Khi tích hợp với `LobbyView`, cần đảm bảo:

- Không thực hiện thao tác mạng đồng bộ trên UI thread.
- Sử dụng `await` để chờ tác vụ bất đồng bộ.
- Không khóa toàn bộ giao diện trong lúc chờ Server.
- Hiển thị trạng thái đang xử lý khi gửi yêu cầu.
- Cho phép cập nhật giao diện khi nhận được kết quả.
- Xử lý Timeout, lỗi kết nối và mất kết nối bằng thông báo phù hợp.
- Đảm bảo các thao tác cập nhật Control được thực hiện trên UI thread.

**Lưu ý:** `DispatchToUi()` chỉ giải quyết việc chuyển về UI thread. Việc bật/tắt nút, hiển thị trạng thái và thông báo lỗi phải được triển khai thêm trong `LobbyView` hoặc Controller phù hợp.

---

## 5. Cách kiểm tra chương trình

### 5.1. Kiểm tra Build

1. Mở dự án bằng Visual Studio.
2. Chọn `Build → Clean Solution`.
3. Chọn `Build → Rebuild Solution`.
4. Kiểm tra Error List.

### 5.2. Các trường hợp kiểm thử

| STT | Trường hợp | Kết quả mong đợi |
|---|---|---|
| TC01 | Gửi yêu cầu đến Server | Yêu cầu được gửi bất đồng bộ. |
| TC02 | Nhận phản hồi từ Server | Phản hồi được xử lý đúng `requestId`. |
| TC03 | Gửi nhiều yêu cầu | Các phản hồi được ghép đúng yêu cầu. |
| TC04 | Server phản hồi chậm | Yêu cầu được xử lý theo Timeout. |
| TC05 | Hủy yêu cầu | Tác vụ được hủy theo CancellationToken. |
| TC06 | Server ngắt kết nối | Client nhận biết và xử lý mất kết nối. |
| TC07 | Nhận dữ liệu trong lúc GUI hoạt động | GUI không bị treo. |
| TC08 | Cập nhật giao diện từ dữ liệu nhận được | Thao tác cập nhật được chuyển về UI thread. |
| TC09 | Gửi yêu cầu Lobby | Kết quả được hiển thị trên LobbyView. |

### 5.3. Minh chứng cần thu thập

Các hình ảnh cần bổ sung sau khi kiểm thử:

1. Kết quả Build Solution.
2. Kết quả kết nối TCP.
3. Kết quả gửi và nhận dữ liệu.
4. Kết quả xử lý `requestId`.
5. Kết quả Timeout.
6. Kết quả hủy tác vụ.
7. Giao diện vẫn phản hồi trong khi gửi/nhận dữ liệu.
8. Trạng thái GUI khi kết nối thành công, thất bại hoặc mất kết nối.

Chỉ đánh dấu các trường hợp kiểm thử đạt sau khi đã chạy thử và lưu lại kết quả thực tế.

---

## 6. Đánh giá hiện trạng

Dựa trên các đoạn code đã trao đổi trong quá trình thực hiện:

| Yêu cầu | Hiện trạng | Đánh giá |
|---|---|---|
| Kết nối TCP bất đồng bộ | `ConnectAsync()` | Đã có |
| Gửi dữ liệu bất đồng bộ | `SendRequestAsync()` | Đã có |
| Nhận dữ liệu liên tục | `ReceiveLoopAsync()` | Đã có |
| Ghép phản hồi bằng `requestId` | `TaskCompletionSource` và Dictionary | Đã có |
| Timeout và hủy tác vụ | `CancellationToken` | Có triển khai, cần kiểm thử |
| Chuyển xử lý về UI thread | `DispatchToUi()` | Có triển khai, cần kiểm tra cách khởi tạo context |
| GUI không bị treo | Cần kiểm tra cách gọi từ Form | Chưa xác nhận |
| Hiển thị trạng thái đang gửi/nhận | Chưa có đủ code View để xác nhận | Chưa xác nhận |
| Bật/tắt nút khi đang xử lý | Chưa có đủ code View để xác nhận | Chưa xác nhận |
| Hiển thị lỗi và trạng thái kết nối | Chưa có đủ code View để xác nhận | Chưa xác nhận |

**Kết luận đánh giá:** Phần I/O bất đồng bộ đã có nền tảng triển khai. Tuy nhiên, chưa đủ cơ sở để kết luận toàn bộ yêu cầu trạng thái GUI đã hoàn thành vì cần kiểm tra thêm `LobbyView.cs` và cách khởi tạo ứng dụng trong `Program.cs`.

---

## 7. Kết luận

Việc triển khai I/O bất đồng bộ giúp Client xử lý hoạt động gửi và nhận dữ liệu TCP mà không phải chờ đồng bộ trên giao diện người dùng.

Các thành phần `NetworkClient` và `LobbyController` giúp tách biệt xử lý mạng với nghiệp vụ Lobby. Cơ chế `requestId`, Timeout, CancellationToken và `DispatchToUi()` hỗ trợ quản lý yêu cầu, phản hồi và luồng cập nhật giao diện.

Để hoàn thiện yêu cầu trạng thái GUI, cần tích hợp và kiểm thử thêm các trạng thái hiển thị trong `LobbyView`, đảm bảo người dùng nhận biết được tiến trình kết nối, gửi yêu cầu và các lỗi phát sinh.
