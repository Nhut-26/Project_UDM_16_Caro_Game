# SƠ ĐỒ KẾT NỐI → ONLINE → LỜI MỜI (SCRUM-10)

Dự án **UDM_16 — Game Caro trực tuyến** (Sprint 2 — Tuần 2)

Tài liệu mô tả luồng chuyển trạng thái từ khi Client mở kết nối TCP với **Header 4 byte Big-Endian**, trao đổi thông điệp theo cấu trúc `MessageEnvelope`, định danh biệt danh vào sảnh chờ (`LobbyService`), gửi/nhận lời mời thách đấu có kiểm tra ràng buộc (`InviteService`), dọn dẹp lời mời hết hiệu lực và xử lý khi người chơi ngắt kết nối giữa trận.

---

## 1. Thành phần đã triển khai & cập nhật trong `SCRUM-10`

- `Code/Server/Networking/ClientSession.cs`:
  - Đọc và ghi frame nhị phân theo chuẩn **4 byte độ dài Big-Endian + Payload JSON UTF-8** (tương thích trực tiếp với `MessageFramer` của `SCRUM-04`), giữ nguyên idle timeout và khóa đồng bộ `SemaphoreSlim` khi gửi.
- `Code/Server/Lobby/LobbyService.cs`:
  - `JoinLobbyByNickname(sessionId, nickname, session)`: Gắn biệt danh với phiên TCP, từ chối biệt danh trống, vượt quá `24` ký tự, chứa ký tự điều khiển hoặc trùng biệt danh đang online.
  - `ListOnlinePlayers()` & `ListActiveMatches()`: Cấp danh sách người chơi trực tuyến và danh sách trận đang diễn ra cho màn hình khán giả.
  - `HandlePlayerDisconnected(sessionId)`: Khi người chơi ngắt kết nối trong lúc đang ở trận `Playing`, kết thúc trận khỏi danh sách đang chạy và đưa người chơi còn lại về trạng thái `Online`.
- `Code/Server/Lobby/InviteService.cs`:
  - `SendInviteAsync` / `AcceptInviteAsync` / `RejectInviteAsync`: Khóa đồng bộ đảm bảo chỉ một lời mời hợp lệ được chấp nhận, tách biệt **Response** (cùng `requestId`) và **Server Event** (`requestId = null`), đồng thời dọn dẹp các lời mời đã hoàn tất/hết hạn bằng `TryRemove()` sau thời gian lưu trữ (`_completedInviteRetention`).
- `Code/Server/Lobby/LobbyMessageHandler.cs` & `Code/Server/Program.cs`:
  - Kiểm tra `MessageEnvelope` (`version = 1`, `type`, `requestId`, `payload`), định tuyến các cặp `*_REQUEST` / `*_RESPONSE` và phát sự kiện `PLAYER_DISCONNECTED` khi có người chơi rớt mạng trong trận.

---

## 2. Sơ đồ tổng quan: Kết nối → Online → Lời mời

```mermaid
flowchart LR
    C1["Client A (TCP 4B Big-Endian)"] -->|"1. Kết nối TCP"| SS["SocketServer / ClientSession"]
    SS -->|"2. JOIN_LOBBY_REQUEST"| LMH["LobbyMessageHandler (MessageEnvelope)"]
    LMH -->|"JoinLobbyByNickname()"| LS["LobbyService"]
    LS -->|"3. JOIN_LOBBY_RESPONSE (Online)"| C1
    C1 -->|"4. LIST_ONLINE_REQUEST"| LS
    LS -->|"LIST_ONLINE_RESPONSE"| C1

    C1 -->|"5. SEND_INVITE_REQUEST"| IS["InviteService"]
    IS -->|"SEND_INVITE_RESPONSE (requestId)"| C1
    IS -->|"INVITE_RECEIVED (requestId=null)"| C2["Client B"]

    C2 -->|"6a. ACCEPT_INVITE_REQUEST"| IS
    IS -->|"RegisterActiveMatch()"| LS
    IS -->|"ACCEPT_INVITE_RESPONSE (requestId)"| C2
    IS -->|"INVITE_ACCEPTED (requestId=null)"| C1

    C2 -->|"6b. REJECT_INVITE_REQUEST"| IS
    IS -->|"REJECT_INVITE_RESPONSE (requestId)"| C2
    IS -->|"INVITE_REJECTED (requestId=null)"| C1

    C2 -.->|"7. Ngắt kết nối khi đang Playing"| LS
    LS -.->|"Kết thúc trận & đưa A về Online"| C1
    C1 -.->|"PLAYER_DISCONNECTED (requestId=null)"| C1

    C3["Client Khán giả"] -->|"8. LIST_MATCHES_REQUEST"| LS
    LS -->|"LIST_MATCHES_RESPONSE"| C3
```

---

## 3. Sơ đồ tuần tự chi tiết (`Request/Response` & `Server Event`)

```mermaid
sequenceDiagram
    autonumber
    participant A as Client A (Người mời)
    participant B as Client B (Người được mời)
    participant S as SocketServer + LobbyMessageHandler
    participant L as LobbyService
    participant I as InviteService
    participant K as Client C (Khán giả)

    A->>S: [4B BE] JOIN_LOBBY_REQUEST (req-2, "BaoNgoc")
    S->>L: JoinLobbyByNickname(sidA, "BaoNgoc")
    L-->>A: [4B BE] JOIN_LOBBY_RESPONSE (req-2, Online)

    B->>S: [4B BE] JOIN_LOBBY_REQUEST (req-3, "MinhNhut")
    S->>L: JoinLobbyByNickname(sidB, "MinhNhut")
    L-->>B: [4B BE] JOIN_LOBBY_RESPONSE (req-3, Online)

    A->>S: [4B BE] SEND_INVITE_REQUEST (req-14, sidB, 15)
    S->>I: SendInviteAsync(sidA, sidB, 15)
    I-->>B: [4B BE] INVITE_RECEIVED (requestId=null, inviteId)
    S-->>A: [4B BE] SEND_INVITE_RESPONSE (req-14, inviteId)

    B->>S: [4B BE] ACCEPT_INVITE_REQUEST (req-15, inviteId)
    S->>I: AcceptInviteAsync(inviteId, sidB)
    I->>L: SetPlayerStatus(InMatch) + RegisterActiveMatch(matchId)
    I-->>A: [4B BE] INVITE_ACCEPTED (requestId=null, matchId)
    S-->>B: [4B BE] ACCEPT_INVITE_RESPONSE (req-15, matchId)

    K->>S: [4B BE] LIST_MATCHES_REQUEST (req-16)
    S->>L: ListActiveMatches()
    L-->>K: [4B BE] LIST_MATCHES_RESPONSE (req-16, [matchId])

    Note over B,L: B ngắt kết nối đột ngột khi trận đang Playing
    B--xS: Đóng kết nối TCP
    S->>L: HandlePlayerDisconnected(sidB)
    L-->>A: [4B BE] PLAYER_DISCONNECTED (requestId=null, matchId)
    Note over A,L: Trận kết thúc, A được khôi phục trạng thái Online
```

---

## 4. Bảng thống nhất `Request / Response / Event` & Mã lỗi

### 4.1. Cặp Request / Response và Server Event

| Request (Client gửi, có `requestId`) | Response (Server trả người gửi, cùng `requestId`) | Server Event (Đẩy cho phía liên quan, `requestId = null`) |
|---|---|---|
| `JOIN_LOBBY_REQUEST` | `JOIN_LOBBY_RESPONSE` | — |
| `LIST_ONLINE_REQUEST` | `LIST_ONLINE_RESPONSE` | — |
| `LIST_MATCHES_REQUEST` | `LIST_MATCHES_RESPONSE` | — |
| `SEND_INVITE_REQUEST` | `SEND_INVITE_RESPONSE` | `INVITE_RECEIVED` |
| `ACCEPT_INVITE_REQUEST` | `ACCEPT_INVITE_RESPONSE` | `INVITE_ACCEPTED`, `INVITE_CANCELLED` |
| `REJECT_INVITE_REQUEST` | `REJECT_INVITE_RESPONSE` | `INVITE_REJECTED` |
| *(Ngắt kết nối trong trận)* | — | `PLAYER_DISCONNECTED` |

### 4.2. Các quy tắc kiểm tra & mã lỗi

| Tình huống kiểm tra | Điều kiện từ chối | Mã lỗi trả về |
|---|---|---|
| Biệt danh trống / khoảng trắng | `string.IsNullOrWhiteSpace(nickname)` | `EMPTY_NICKNAME` |
| Biệt danh quá dài / trùng | `> 24` ký tự hoặc đã có phiên khác dùng | `NICKNAME_TOO_LONG` / `NICKNAME_IN_USE` |
| Tự mời chính mình | `senderSessionId == targetSessionId` | `SELF_INVITE` |
| Người đích offline | Không tìm thấy `targetSessionId` trong `LobbyService` | `TARGET_OFFLINE` |
| Cỡ bàn không hợp lệ | Không thuộc `{13, 15, 19, 22}` | `INVALID_BOARD_SIZE` |
| Gửi trùng lời mời đang chờ | Đã có lời mời `Pending` cùng cặp gửi → nhận | `DUPLICATE_INVITE` |
| Lời mời hết hạn | `now >= invite.ExpiresAt` | `INVITE_EXPIRED` |
| Chấp nhận / từ chối trùng | Lời mời không còn ở trạng thái `Pending` | `INVITE_ALREADY_PROCESSED` |
| Sai người phản hồi | `responderSessionId != invite.TargetSessionId` | `NOT_INVITE_TARGET` |

---

## 5. Nội dung tóm tắt gợi ý cho Slide thuyết trình

- **Slide 1 — Giao thức đồng bộ 4 byte Big-Endian & `MessageEnvelope`:**
  - `ClientSession` đọc/ghi frame 4 byte Big-Endian khớp `MessageFramer` (`SCRUM-04`).
  - Mọi thông điệp đi qua `MessageEnvelope` (`version`, `type`, `requestId`, `payload`), đảm bảo 1 Request ↔ 1 Response cùng `requestId` và Server Event dùng `requestId = null`.
- **Slide 2 — Xử lý lời mời, dọn dẹp bộ nhớ & Ngắt kết nối trong trận:**
  - `InviteService` khóa đồng bộ chống nhận trùng, kiểm tra đủ các ca lỗi và tự dọn lời mời hết hiệu lực bằng `TryRemove()`.
  - Khi một người chơi ngắt kết nối giữa trận, Server kết thúc trận, gửi `PLAYER_DISCONNECTED` cho đối thủ và đưa đối thủ về trạng thái `Online`.
- **Slide 3 — Kiểm chứng thực tế qua TCP Socket (`7/7` nhóm kịch bản đạt):**
  - Chạy `Server.exe` với 3 kết nối TCP 4-byte Big-Endian độc lập (`BaoNgoc`, `MinhNhut`, `KhanGia`), xác thực đủ luồng mời, hết hạn 2s, nhận trùng, xem trận cho khán giả và phục hồi trạng thái khi ngắt kết nối giữa trận.
