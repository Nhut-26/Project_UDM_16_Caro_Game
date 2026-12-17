# SƠ ĐỒ KIẾN TRÚC CLIENT–SERVER VÀ VÒNG ĐỜI PHIÊN KẾT NỐI (SCRUM-03)

Dự án **UDM_16 — Game Caro trực tuyến**

Tài liệu mô tả kiến trúc tầng kết nối TCP phía Server, vòng đời của một phiên kết nối độc lập (`ClientSession`), cơ chế cấu hình – ghi log an toàn và nội dung tóm tắt phục vụ báo cáo / slide thuyết trình cho hạng mục **SCRUM-03**.

---

## 1. Phạm vi hiện thực trong SCRUM-03

- **Môi trường & Framework:** C#, `.NET 11.0` (`net11.0`), mô hình TCP Socket bất đồng bộ (`TcpListener` / `TcpClient` / `NetworkStream`).
- **Các thành phần đã triển khai trong `Code/Server/`:**
  - `Configuration/ServerOptions.cs` & `appsettings.json`: Đọc và kiểm tra hợp lệ `BindIp`, `Port`, `SessionTimeoutSeconds`, `MaxMessageBytes` từ file cấu hình ngoài; hỗ trợ ghi đè qua biến môi trường (`CARO_*`) và tham số dòng lệnh (`--ip`, `--port`, `--timeout`, `--config`).
  - `Logging/ServerLogger.cs`: Ghi nhận sự kiện `SERVER`, `CONNECT`, `DISCONNECT`, `ERROR` an toàn đa luồng, loại bỏ ký tự điều khiển xuống dòng và tự động che (`[REDACTED]`) các trường nhạy cảm (`password`, `token`, `secret`, `Bearer`, `Authorization`, ...).
  - `Networking/SocketServer.cs`: Lắng nghe kết nối TCP (`StartAsync`), chấp nhận nhiều kết nối đồng thời (`AcceptClientsAsync`), quản lý danh sách phiên độc lập bằng `ConcurrentDictionary` và đóng an toàn từng phiên hoặc toàn bộ Server (`CloseSessionAsync`, `StopAsync`).
  - `Networking/ClientSession.cs`: Quản lý vòng đời một phiên kết nối độc lập, đọc dữ liệu bất đồng bộ theo frame dòng UTF-8 có giới hạn kích thước và idle timeout (`RunAsync`), gửi dữ liệu đồng bộ khóa luồng (`SendLineAsync`), và đóng kết nối đúng một lần duy nhất (`CloseSessionAsync`).

---

## 2. Sơ đồ kiến trúc Client–Server

Sơ đồ dưới đây thể hiện mô hình giao tiếp TCP tách tiến trình giữa các Client và `SocketServer`, cùng điểm ghép nối (`messageHandler`) chuẩn bị cho các dịch vụ nghiệp vụ ở các tuần tiếp theo:

```mermaid
flowchart LR
    subgraph Clients["Các tiến trình Client độc lập"]
        C1["Client Process 1 (Người chơi A)"]
        C2["Client Process 2 (Người chơi B)"]
        C3["Client Process N (Người chơi / Khán giả)"]
    end

    subgraph ServerProcess["Tiến trình Server (Code/Server - net11.0)"]
        CFG["ServerOptions (appsettings.json / ENV / CLI)"]
        LOG["ServerLogger (Lọc dữ liệu nhạy cảm)"]

        subgraph Networking["Tầng mạng bất đồng bộ (SCRUM-03)"]
            SS["SocketServer (StartAsync / AcceptClientsAsync)"]
            DICT["ConcurrentDictionary (Quản lý phiên đang mở)"]
            S1["ClientSession 1 (RunAsync / CloseSessionAsync)"]
            S2["ClientSession 2 (RunAsync / CloseSessionAsync)"]
            SN["ClientSession N (RunAsync / CloseSessionAsync)"]
        end

        subgraph NextModules["Định hướng tầng nghiệp vụ (Các tuần tiếp theo)"]
            LOBBY["LobbyService (Danh sách online & Lời mời)"]
            ROOM["RoomDispatcher (Định tuyến phòng & Khán giả)"]
            HIST["HistoryService (Lưu lịch sử & Kết quả)"]
        end
    end

    C1 <-->|"TCP Socket"| SS
    C2 <-->|"TCP Socket"| SS
    C3 <-->|"TCP Socket"| SS

    CFG --> SS
    SS --> DICT
    DICT --> S1
    DICT --> S2
    DICT --> SN

    SS --> LOG
    S1 --> LOG
    S2 --> LOG
    SN --> LOG

    S1 -.->|"Frame UTF-8 (messageHandler)"| LOBBY
    S2 -.->|"Frame UTF-8 (messageHandler)"| ROOM
    ROOM -.-> HIST
```

---

## 3. Sơ đồ vòng đời phiên kết nối (`ClientSession`)

### 3.1. Sơ đồ trạng thái (State Diagram)

```mermaid
stateDiagram-v2
    [*] --> Listening: SocketServer.StartAsync()
    Listening --> Initializing: AcceptTcpClientAsync() nhận kết nối TCP mới

    state "Vòng đời một ClientSession độc lập" as SessionLifecycle {
        Initializing --> Active: Gán SessionId, lưu ConcurrentDictionary, ghi log CONNECT
        Active --> Active: Đọc byte -> tách frame UTF-8 (<= MaxMessageBytes) & cập nhật LastActivityAt
        Active --> Closing: Client đóng kết nối (EOF / 0 byte)
        Active --> Closing: Hết thời gian chờ (SessionTimeout) -> ghi log ERROR TIMEOUT
        Active --> Closing: Vượt MaxMessageBytes hoặc lỗi IOException / SocketException
        Active --> Closing: Server gọi CloseSessionAsync() hoặc StopAsync()
        Closing --> Closed: Interlocked đảm bảo đóng 1 lần -> hủy token, Shutdown Socket, đóng Stream/TcpClient
    }

    Closed --> [*]: Gỡ khỏi ConcurrentDictionary & ghi log DISCONNECT
```

### 3.2. Chi tiết các pha trong vòng đời phiên

| Pha | Hàm / Thành phần chính | Hoạt động xử lý & đảm bảo an toàn |
|---|---|---|
| **1. Khởi tạo & Chấp nhận** | `SocketServer.StartAsync()`<br>`SocketServer.AcceptClientsAsync()` | Nạp `BindIp`/`Port`, mở `TcpListener`. Khi có kết nối đến, bật `NoDelay`, sinh `SessionId` duy nhất, chụp sẵn `RemoteEndPoint`, lưu vào `_activeSessions`, ghi log `[INFO] [CONNECT]` và khởi chạy task nền riêng cho phiên để không làm nghẽn vòng lặp chấp nhận kết nối mới. |
| **2. Hoạt động bất đồng bộ** | `ClientSession.RunAsync()`<br>`ClientSession.SendLineAsync()` | Mỗi lần chờ đọc (`ReadAsync`) được gắn `CancellationTokenSource` có thời hạn `SessionTimeout`. Dữ liệu được gom theo dòng `\n` (UTF-8) trong vùng đệm giới hạn `MaxMessageBytes` nhằm chống tràn bộ nhớ và xử lý đúng trường hợp phân mảnh/gộp gói TCP. Ghi dữ liệu ra stream được đồng bộ bằng `SemaphoreSlim`. |
| **3. Kích hoạt đóng phiên** | `ClientSession.CloseSessionAsync()` | Có thể được gọi từ nhiều nguồn: Client chủ động đóng (`bytesRead == 0`), quá hạn `SessionTimeout`, gói tin vượt `MaxMessageBytes`, lỗi mạng đột ngột (`IOException`/`SocketException`), hoặc Server tắt (`StopAsync`). Biến trạng thái nguyên tử (`Interlocked.CompareExchange`) đảm bảo logic đóng chỉ thực thi **đúng một lần duy nhất**. |
| **4. Giải phóng & Ghi nhận** | `ClientSession.CloseSessionAsync()`<br>`SocketServer.HandleSessionClosedAsync()` | Hủy token nội bộ của phiên, gọi `Socket.Shutdown(SocketShutdown.Both)` an toàn, đóng `NetworkStream` và `TcpClient`, gỡ phiên khỏi `_activeSessions` và ghi log `[INFO] [DISCONNECT]` kèm lý do đóng và số phiên còn lại. Phiên khác vẫn tiếp tục chạy độc lập. |

---

## 4. Sơ đồ tuần tự: Hai phiên kết nối độc lập từ hai tiến trình riêng

```mermaid
sequenceDiagram
    autonumber
    participant C1 as Client Process 1
    participant C2 as Client Process 2
    participant SS as SocketServer
    participant S1 as ClientSession #1
    participant S2 as ClientSession #2
    participant LG as ServerLogger

    Note over SS,LG: Nạp cấu hình (BindIp, Port, Timeout) & mở TcpListener
    C1->>SS: Kết nối TCP (Tiến trình 1)
    SS->>S1: Khởi tạo phiên #1 & chạy RunAsync() nền
    SS->>LG: [INFO] [CONNECT] session=#1 active=1

    C2->>SS: Kết nối TCP đồng thời (Tiến trình 2)
    SS->>S2: Khởi tạo phiên #2 & chạy RunAsync() nền
    SS->>LG: [INFO] [CONNECT] session=#2 active=2

    C1->>S1: Gửi frame UTF-8
    C2->>S2: Gửi frame UTF-8

    C1->>S1: Đóng kết nối TCP (EOF)
    S1->>S1: CloseSessionAsync("Remote client disconnected")
    S1->>SS: Callback gỡ phiên #1 khỏi _activeSessions
    SS->>LG: [INFO] [DISCONNECT] session=#1 active=1

    Note over C2,S2: Phiên #2 không bị ảnh hưởng khi phiên #1 đóng
    C2->>S2: Tiếp tục gửi frame UTF-8 bình thường
    C2->>S2: Đóng kết nối TCP (EOF)
    S2->>S2: CloseSessionAsync("Remote client disconnected")
    S2->>SS: Callback gỡ phiên #2 khỏi _activeSessions
    SS->>LG: [INFO] [DISCONNECT] session=#2 active=0
```

---

## 5. Minh chứng kiểm thử thực tế (Đa tiến trình & Timeout)

Kết quả chạy thực tế `Server.exe` (`--ip 127.0.0.1 --port 5055 --timeout 3`) ở một tiến trình riêng (`PID 28324`) và kết nối từ các tiến trình Client độc lập (`PID 3616`, `PID 22320`, `PID 2680`):

```text
[2026-12-17T21:27:04.836+07:00] [INFO] [SERVER] Configuration loaded: bind=127.0.0.1:5055 timeout=3s maxBytes=8192
[2026-12-17T21:27:04.872+07:00] [INFO] [SERVER] Listening on 127.0.0.1:5055 (timeout=3s, maxBytes=8192)
[2026-12-17T21:27:07.745+07:00] [INFO] [CONNECT] session=a3aa1c2454f8 endpoint=127.0.0.1:62605 active=1
[2026-12-17T21:27:07.759+07:00] [INFO] [CONNECT] session=9dce16565126 endpoint=127.0.0.1:62606 active=2
[2026-12-17T21:27:08.687+07:00] [INFO] [DISCONNECT] session=a3aa1c2454f8 endpoint=127.0.0.1:62605 reason="Remote client disconnected" active=1
[2026-12-17T21:27:09.492+07:00] [INFO] [DISCONNECT] session=9dce16565126 endpoint=127.0.0.1:62606 reason="Remote client disconnected" active=0
[2026-12-17T21:27:11.207+07:00] [INFO] [CONNECT] session=332bf4f2b786 endpoint=127.0.0.1:50099 active=1
[2026-12-17T21:27:14.231+07:00] [ERROR] [TIMEOUT] session=332bf4f2b786 message="Session idle timeout of 3s elapsed."
[2026-12-17T21:27:14.233+07:00] [INFO] [DISCONNECT] session=332bf4f2b786 endpoint=127.0.0.1:50099 reason="Session idle timeout exceeded" active=0
```

---

## 6. Nội dung tóm tắt gợi ý cho Slide thuyết trình

- **Slide 1 — Kiến trúc TCP Server bất đồng bộ (`SCRUM-03`):**
  - `SocketServer` sử dụng `TcpListener` bất đồng bộ (`StartAsync`, `AcceptClientsAsync`), tách riêng luồng chấp nhận kết nối và luồng xử lý từng phiên.
  - Cấu hình `BindIp`, `Port`, `SessionTimeoutSeconds` nạp từ `appsettings.json`, biến môi trường hoặc CLI (không hard-code theo máy).
  - Quản lý danh sách phiên độc lập bằng `ConcurrentDictionary<string, ClientSession>`.
- **Slide 2 — Vòng đời phiên `ClientSession` & Đóng phiên an toàn:**
  - `Initializing` → `Active` (`RunAsync` đọc frame dòng UTF-8 có giới hạn `MaxMessageBytes` & idle timeout mỗi lượt đọc) → `Closing` (`CloseSessionAsync` đảm bảo idempotent bằng `Interlocked`) → `Closed` (giải phóng `NetworkStream`/`TcpClient`, gỡ phiên khỏi Server).
- **Slide 3 — An toàn Log & Minh chứng đa tiến trình:**
  - `ServerLogger` ghi đầy đủ sự kiện `CONNECT`, `DISCONNECT`, `ERROR` và tự động che (`[REDACTED]`) dữ liệu nhạy cảm (`password`, `token`, `secret`, `Authorization`).
  - Đã kiểm chứng mở đồng thời 2 tiến trình Client độc lập (`active=2`), đóng từng phiên không ảnh hưởng phiên còn lại và tự động thu hồi phiên treo khi hết `timeout`.
