# THIẾT KẾ GIAO DIỆN VÀ LUỒNG KHÁN GIẢ (SCRUM-07)

Dự án **UDM_16** — Game Caro trực tuyến

Tài liệu mô tả thiết kế giao diện xem trận dành cho khán giả, luồng vào xem – rời phòng, quyền chỉ xem và các trạng thái hiển thị. Nội dung cũng tóm tắt phục vụ báo cáo / slide thuyết trình cho hạng mục **SCRUM-07** (Sprint 1, Tuần 1).

---

## 1. Phạm vi hiện thực trong SCRUM-07

Công việc Tuần 1 của module **Khán giả và đồng bộ chế độ xem**: dựng màn hình xem, bàn cờ chỉ đọc và hiển thị trạng thái xem bằng **dữ liệu mẫu**, chưa kết nối Server.

| Tệp | Vai trò |
| --- | --- |
| `Code/Client/Views/SpectatorView.cs` | Màn hình khán giả: bàn cờ chỉ đọc, vai trò, người chơi, lượt, đồng hồ, trạng thái xem, nút **Rời phòng**. |
| `Code/Client/Views/MatchListView.cs` | Danh sách trận đang diễn ra bằng dữ liệu mẫu, chọn trận để vào xem (PR riêng). |

Ba hàm chính trong `SpectatorView.cs`:

| Hàm | Vai trò |
| --- | --- |
| `InitializeSpectatorView()` | Dựng toàn bộ giao diện: bàn cờ, nhãn thông tin, đồng hồ (`Timer` 1 giây), nút **Rời phòng**. |
| `SetReadOnlyBoard(bool)` | Bật/tắt chế độ chỉ đọc cho bàn cờ. Khán giả luôn gọi với `true`: mọi click lên bàn cờ chỉ kích hoạt thông báo bị chặn. |
| `ShowWatchStatus(message, state)` | Hiển thị trạng thái xem, đổi màu theo `WatchState`. |

**Ghi chú thiết kế:**

- Hỗ trợ bốn cỡ bàn: **13×13, 15×15, 19×19, 22×22**. Cỡ ô tự co theo cỡ bàn để bàn lớn vẫn vừa màn hình (13 và 15: 32 px; 19: 28 px; 22: 24 px).
- Bàn cờ trong `SpectatorView.cs` (`SpectatorBoardPanel`) chỉ là bản **tạm** để chạy được màn hình xem. Khi `BoardControl.cs` của thành viên phụ trách Client WinForms hoàn thành, sẽ thay bằng control đó, chỉ cần giữ `ReadOnlyMode`, `BlockedClick` và `SetCells()`.
- Dữ liệu mẫu (`SampleWatchData`) nằm cuối `SpectatorView.cs`, sẽ xóa khi có `WatchService` lấy dữ liệu thật.
- **Chưa làm ở Tuần 1:** kết nối Server, nhận cập nhật nước đi và đồng hồ theo thời gian thực, báo Server khi khán giả rời phòng (thuộc các tuần sau).

---

## 2. Wireframe và bố cục giao diện

### 2.1. Danh sách trận (`MatchListView`)

```text
+--------------------------------------------------------------------------+
| Danh sách trận đang diễn ra                                              |
+--------------------------------------------------------------------------+
| Mã trận | Người chơi X | Người chơi O | Bàn cờ | Số nước | Khán giả | TT  |
|---------+--------------+--------------+--------+---------+----------+-----|
| M001    | ngoc         | nam          | 15x15  | 12      | 2        | ... |
| M002    | minh         | nhut         | 15x15  | 12      | 0        | ... |
| M003    | nghiep       | thinh        | 15x15  | 12      | 5        | ... |
+--------------------------------------------------------------------------+
| Cỡ bàn cờ: [ 15 v ]   [ Xem trận ]   [ Làm mới ]                         |
| Có 3 trận bàn 15x15 đang diễn ra.                                        |
+--------------------------------------------------------------------------+
```

Chọn một dòng rồi bấm **Xem trận** (hoặc nhấp đúp) để mở `SpectatorView`. Ô chọn cỡ bàn chỉ phục vụ thử dữ liệu mẫu; về sau cỡ bàn lấy từ thông tin của từng trận.

### 2.2. Màn hình xem trận (`SpectatorView`)

```text
+------------------------------------------------------------------+
| Xem trận M001 - bàn 15x15                                        |
+-----------------------------------------+------------------------+
|  +-----------------------------------+  | Vai trò: KHÁN GIẢ      |
|  |                                   |  |          (chỉ xem)     |
|  |        Bàn cờ chỉ đọc             |  | X: ngoc   O: nam       |
|  |        (click bị chặn)            |  | Lượt hiện tại: X       |
|  |                                   |  | Còn lại: 20 giây       |
|  |            X O                    |  | Khán giả: 3            |
|  |             X                     |  |                        |
|  |                                   |  | Đang xem trận          |
|  |                                   |  | (chế độ chỉ xem).      |
|  +-----------------------------------+  |                        |
|                                         |  [   Rời phòng   ]     |
+-----------------------------------------+------------------------+
```

Bên phải bàn cờ là bảng thông tin: vai trò, hai người chơi, lượt hiện tại, đồng hồ đếm ngược, số khán giả, dòng trạng thái xem (màu theo `WatchState`) và nút **Rời phòng**.

---

## 3. Luồng khán giả và trạng thái xem

### 3.1. Sơ đồ thao tác

```mermaid
flowchart TD
    A["Mở danh sách trận"] --> B["Chọn cỡ bàn và chọn một trận"]
    B --> C["Bấm Xem trận"]
    C --> D["Nhận trạng thái trận: bàn cờ, lượt, thời gian còn lại"]
    D --> E["Hiển thị bàn cờ chỉ đọc"]
    E --> F{"Khán giả thao tác"}
    F -->|"Click lên bàn cờ"| G["Cảnh báo: Khán giả chỉ được xem"]
    G --> E
    F -->|"Đồng hồ về 0"| H["Cảnh báo: Hết giờ, chờ Server xử lý"]
    H --> E
    F -->|"Bấm Rời phòng"| I["Đóng màn hình xem"]
    I --> J["Trận vẫn tiếp tục bình thường"]
```

Khi vào giữa ván, khán giả được đồng bộ **bàn cờ, lượt hiện tại và đồng hồ** ngay từ trạng thái đầu tiên (Tuần 1: lấy từ dữ liệu mẫu).

### 3.2. Sơ đồ trạng thái xem (`WatchState`)

```mermaid
stateDiagram-v2
    [*] --> Connecting : Mở màn hình xem
    Connecting --> Watching : Đồng bộ xong
    Watching --> Warning : Click lên bàn cờ hoặc hết giờ
    Warning --> Watching : Tiếp tục xem
    Watching --> Left : Bấm Rời phòng
    Left --> [*]
```

| Trạng thái | Màu hiển thị | Thông điệp | Khi nào xảy ra |
| --- | --- | --- | --- |
| `Connecting` | Cam | Đang đồng bộ trận... | Vừa mở màn hình, đang nạp trạng thái trận. |
| `Watching` | Xanh lá | Đang xem trận (chế độ chỉ xem). | Đã đồng bộ xong, đang xem bình thường. |
| `Warning` | Đỏ | Khán giả chỉ được xem, không thể đánh. / Hết giờ - chờ Server xử lý theo luật. | Khán giả click lên bàn cờ hoặc đồng hồ về 0. |
| `Left` | Xám | Đã rời phòng. Trận vẫn tiếp tục. | Khán giả bấm **Rời phòng**. |
| `Ended` | Xám | (dành cho các tuần sau) | Trận kết thúc. Đã khai báo nhưng Tuần 1 chưa dùng. |

### 3.3. Sơ đồ vai trò và quyền

```mermaid
flowchart LR
    P["Người chơi X / O"] -->|"MOVE: ghi"| S["Server"]
    W["Khán giả"] -->|"WATCH / LEAVE: đọc"| S
    S --> R["Phòng trận: bàn cờ và đồng hồ"]
    S --> L["Danh sách trận đang diễn ra"]
```

| Hành động | Người chơi | Khán giả | Ghi chú |
| --- | --- | --- | --- |
| Xem danh sách trận | Có | Có | Chỉ đọc. |
| Xem bàn cờ, đồng hồ | Có | Có | Chỉ đọc. |
| Gửi nước đi (`MOVE`) | Có (đúng lượt) | **Không** | Server kiểm tra vai trò, từ chối mọi `MOVE` từ khán giả. |
| Thay đổi trận (đầu hàng, ...) | Có | **Không** | Chỉ người chơi. |
| Rời phòng | Có (xử lý theo luật) | Có | Khán giả rời: **trận không đổi**. |

Quyền chỉ xem được chặn **hai lớp**: giao diện không có đường ghi (`SetReadOnlyBoard`), và Server (các tuần sau) vẫn từ chối mọi `MOVE` từ khán giả vì không được tin client.

---

## 4. Sơ đồ tuần tự: vào xem và rời phòng

Phần tương tác với Server là **thiết kế dự kiến cho các tuần sau**; Tuần 1 chạy bằng dữ liệu mẫu.

```mermaid
sequenceDiagram
    autonumber
    actor K as Khán giả
    participant L as MatchListView
    participant V as SpectatorView
    participant S as Server (dự kiến)

    K->>L: Chọn cỡ bàn và chọn trận M001
    K->>L: Bấm Xem trận
    L->>V: Mở màn hình xem với trạng thái trận
    Note over L,S: Tuần sau: gửi WATCH và nhận snapshot từ Server
    V->>V: SetReadOnlyBoard(true)
    V->>K: Hiển thị bàn cờ, lượt, đồng hồ
    K->>V: Click lên bàn cờ
    V->>K: ShowWatchStatus: Khán giả chỉ được xem
    K->>V: Bấm Rời phòng
    V->>L: Đóng màn hình, trả về danh sách
    Note over V,S: Tuần sau: gửi LEAVE, Server bỏ khán giả khỏi phòng
    L->>K: Trận vẫn tiếp tục
```

---

## 5. Minh chứng kiểm thử giao diện

Các ca kiểm thử dưới đây chạy trên màn hình xem với dữ liệu mẫu. Cột **Kết quả thực tế** điền sau khi chạy thử và đối chiếu với ảnh minh chứng.

| Mã | Mục tiêu | Kết quả mong đợi | Kết quả thực tế |
| --- | --- | --- | --- |
| TC01 | Mở màn hình xem bàn 15×15 | Hiện bàn cờ, vai trò **KHÁN GIẢ**, hai người chơi, lượt X, đồng hồ 20 giây, trạng thái xanh "Đang xem trận". | Chưa kiểm thử |
| TC02 | Click lên bàn cờ | Dòng trạng thái đỏ "Khán giả chỉ được xem, không thể đánh."; bàn cờ không đổi. | Chưa kiểm thử |
| TC03 | Chờ đồng hồ về 0 | Đồng hồ dừng ở 0; trạng thái đỏ "Hết giờ - chờ Server xử lý theo luật." | Chưa kiểm thử |
| TC04 | Bấm **Rời phòng** | Hiện "Đã rời phòng. Trận vẫn tiếp tục.", màn hình xem đóng. | Chưa kiểm thử |
| TC05 | Mở lần lượt bàn 13×13, 19×19, 22×22 | Bàn cờ vừa màn hình, các nước mẫu nằm quanh giữa bàn. | Chưa kiểm thử |
| TC06 | Truyền cỡ bàn không hợp lệ (ví dụ 10) | Phát ngoại lệ `ArgumentException`: cỡ bàn chỉ được là 13, 15, 19 hoặc 22. | Chưa kiểm thử |

### 5.1. Nhật ký chạy thử

```text
(Dán nhật ký hoặc ghi chú khi chạy thử vào đây: thời điểm chạy, cỡ bàn đã thử, kết quả từng ca TC01-TC06.)
```

### 5.2. Ảnh giao diện khi chạy thử

Ảnh chụp thực tế khi chạy ứng dụng (lưu trong thư mục ảnh của tài liệu, ví dụ `DOCX/images/`):

- Hình 1. Màn hình xem trận 15×15 (TC01): *(chèn ảnh)*
- Hình 2. Cảnh báo khi click lên bàn cờ (TC02): *(chèn ảnh)*
- Hình 3. Cảnh báo hết giờ (TC03): *(chèn ảnh)*
- Hình 4. Bàn 13×13, 19×19, 22×22 (TC05): *(chèn ảnh)*

---

## 6. Nội dung tóm tắt gợi ý cho Slide thuyết trình

- **Slide 1 — Vai trò khán giả và quyền chỉ xem (`SCRUM-07`):**
  - Khán giả xem được danh sách trận, bàn cờ và đồng hồ, **không được đánh hay thay đổi trận**.
  - Quyền chỉ xem chặn hai lớp: giao diện (`SetReadOnlyBoard`) và Server từ chối mọi `MOVE` của khán giả.
  - Khán giả rời phòng, trận vẫn tiếp tục.
- **Slide 2 — Giao diện và luồng xem trận:**
  - `MatchListView`: danh sách trận, chọn trận để vào xem.
  - `SpectatorView`: bàn cờ chỉ đọc 13/15/19/22, vai trò, lượt, đồng hồ, trạng thái xem, nút **Rời phòng**.
  - Luồng: chọn trận → nhận trạng thái → xem → rời phòng.
- **Slide 3 — Trạng thái xem và minh chứng:**
  - Các trạng thái `Connecting`, `Watching`, `Warning`, `Left` với màu hiển thị khác nhau.
  - Ba hàm chính: `InitializeSpectatorView()`, `SetReadOnlyBoard()`, `ShowWatchStatus()`.
  - Ảnh chạy thử và bảng kiểm thử TC01–TC06; các tuần sau nối Server để đồng bộ thật.
