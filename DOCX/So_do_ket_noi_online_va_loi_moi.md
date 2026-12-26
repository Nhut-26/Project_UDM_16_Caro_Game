# SƠ ĐỒ KẾT NỐI → ONLINE → LỜI MỜI (SCRUM-10)

Dự án **UDM_16 — Game Caro trực tuyến** (Sprint 2 — Tuần 2)

Tài liệu mô tả luồng chuyển trạng thái từ khi Client mở kết nối TCP, định danh biệt danh vào sảnh chờ (`LobbyService`), gửi/nhận lời mời thách đấu có kiểm tra ràng buộc (`InviteService`), cho đến khi tạo trận và cấp danh sách trận đang chạy cho màn hình khán giả.

---

## 1. Thành phần đã triển khai trong `SCRUM-10`

- `Code/Server/Lobby/LobbyService.cs`:
  - `JoinLobbyByNickname(sessionId, nickname, session)`: Gắn biệt danh với phiên TCP, từ chối biệt danh trống, vượt quá `24` ký tự, chứa ký tự điều khiển hoặc trùng biệt danh đang online.
  - `ListOnlinePlayers()`: Trả về danh sách người chơi trực tuyến (`SessionId`, `Nickname`, `Status`, `JoinedAt`).
  - `ListActiveMatches()`: Trả về danh sách trận đang diễn ra (`MatchId`, người chơi X/O, `BoardSize`, `Status`, `SpectatorCount`, `StartedAt`) cho màn hình khán giả.
- `Code/Server/Lobby/InviteService.cs`:
  - `SendInviteAsync(...)` / `SendInvite(...)`: Kiểm tra người gửi online, chặn tự mời, kiểm tra người đích online, kiểm tra cỡ bàn hợp lệ (`13, 15, 19, 22`), chặn gửi trùng lời mời đang chờ, tạo lời mời có `ExpiresAt` và gửi thông báo cho 2 phía.
  - `AcceptInviteAsync(...)` / `AcceptInvite(...)`: Khóa đồng bộ đảm bảo chỉ một lời mời hợp lệ được chấp nhận, kiểm tra đúng người nhận, hết hạn và nhận trùng; đăng ký trận mới vào `LobbyService`, chuyển trạng thái 2 người chơi sang `InMatch`, hủy lời mời chờ khác liên quan và gửi thông báo `INVITE_ACCEPTED`.
  - `RejectInviteAsync(...)` / `RejectInvite(...)`: Kiểm tra quyền người nhận, hết hạn, nhận trùng và gửi thông báo `INVITE_REJECTED` cho cả 2 phía.
- `Code/Server/Lobby/LobbyMessageHandler.cs` & `Code/Server/Program.cs`:
  - Định tuyến thông điệp JSON qua TCP Socket (`JOIN_LOBBY`, `LIST_ONLINE`, `LIST_MATCHES`, `SEND_INVITE`, `ACCEPT_INVITE`, `REJECT_INVITE`) và tự động dọn lời mời/trạng thái online khi phiên ngắt kết nối.

---

## 2. Sơ đồ tổng quan: Kết nối → Online → Lời mời

```mermaid
flowchart LR
    C1["Client A (TCP Socket)"] -->|"1. Kết nối TCP"| SS["SocketServer / ClientSession"]
    SS -->|"2. JOIN_LOBBY (nickname)"| LMH["LobbyMessageHandler"]
    LMH -->|"JoinLobbyByNickname()"| LS["LobbyService"]
    LS -->|"3. Trạng thái Online + JOIN_LOBBY_OK"| C1
    C1 -->|"4. LIST_ONLINE"| LS
    LS -->|"ONLINE_PLAYERS"| C1

    C1 -->|"5. SEND_INVITE (targetSessionId, boardSize)"| IS["InviteService"]
    IS -->|"INVITE_SENT"| C1
    IS -->|"INVITE_RECEIVED"| C2["Client B (TCP Socket)"]

    C2 -->|"6a. ACCEPT_INVITE (inviteId)"| IS
    IS -->|"RegisterActiveMatch()"| LS
    IS -->|"INVITE_ACCEPTED (matchId)"| C1
    IS -->|"INVITE_ACCEPTED (matchId)"| C2

    C2 -->|"6b. REJECT_INVITE (inviteId)"| IS
    IS -->|"INVITE_REJECTED"| C1
    IS -->|"INVITE_REJECTED"| C2

    C3["Client Khán giả"] -->|"7. LIST_MATCHES"| LS
    LS -->|"ACTIVE_MATCHES"| C3
```

---

## 3. Sơ đồ tuần tự chi tiết

```mermaid
sequenceDiagram
    autonumber
    participant A as Client A (Người mời)
    participant B as Client B (Người được mời)
    participant S as SocketServer + LobbyMessageHandler
    participant L as LobbyService
    participant I as InviteService
    participant K as Client C (Khán giả)

    A->>S: Kết nối TCP + JOIN_LOBBY("BaoNgoc")
    S->>L: JoinLobbyByNickname(sidA, "BaoNgoc")
    L-->>A: JOIN_LOBBY_OK (sidA, Online)

    B->>S: Kết nối TCP + JOIN_LOBBY("MinhNhut")
    S->>L: JoinLobbyByNickname(sidB, "MinhNhut")
    L-->>B: JOIN_LOBBY_OK (sidB, Online)

    A->>S: LIST_ONLINE
    S->>L: ListOnlinePlayers()
    L-->>A: ONLINE_PLAYERS [BaoNgoc, MinhNhut]

    A->>S: SEND_INVITE(target=sidB, boardSize=15)
    S->>I: SendInviteAsync(sidA, sidB, 15)
    I-->>B: INVITE_RECEIVED (inviteId, BaoNgoc, 15)
    I-->>A: INVITE_SENT (inviteId, MinhNhut, 15)

    B->>S: ACCEPT_INVITE(inviteId)
    S->>I: AcceptInviteAsync(inviteId, sidB)
    I->>L: SetPlayerStatus(InMatch) + RegisterActiveMatch(matchId)
    I-->>A: INVITE_ACCEPTED (matchId, 15x15)
    I-->>B: INVITE_ACCEPTED (matchId, 15x15)

    K->>S: LIST_MATCHES
    S->>L: ListActiveMatches()
    L-->>K: ACTIVE_MATCHES [matchId: BaoNgoc vs MinhNhut, 15x15]
```

---

## 4. Bảng các quy tắc kiểm tra & mã lỗi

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

- **Slide 1 — Quản lý sảnh chờ & Trạng thái Online (`LobbyService`):**
  - Gắn `SessionId` với `Nickname` ngay khi vào sảnh; từ chối tên trống, ký tự điều khiển và trùng tên.
  - Cung cấp `ListOnlinePlayers()` cho màn hình thách đấu và `ListActiveMatches()` cho màn hình khán giả.
- **Slide 2 — Xử lý lời mời thách đấu an toàn (`InviteService`):**
  - Kiểm tra chặt các ca lỗi: tự mời, người đích offline, cỡ bàn ngoài `{13, 15, 19, 22}`, gửi trùng, hết hạn TTL và nhận trùng bằng khóa đồng bộ.
  - Chỉ một lời mời hợp lệ được chấp nhận; cả 2 client nhận thông báo `INVITE_ACCEPTED` kèm `matchId` và trận mới được đăng ký ngay cho khán giả thấy.
- **Slide 3 — Kiểm chứng thực tế qua TCP Socket (`9/9` ca đạt):**
  - Chạy `Server.exe` với 3 kết nối TCP độc lập (`BaoNgoc`, `MinhNhut`, `KhanGia`), xác thực đầy đủ các ca từ chối, hết hạn 2s, nhận trùng và xem danh sách trận đang chạy.
