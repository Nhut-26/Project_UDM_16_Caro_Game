# Project UDM_16 — Caro trực tuyến



## 1. Thông tin dự án

- **Mã đề tài:** UDM_16
- **Tên đề tài:** Game Caro trực tuyến
- **Mô tả:** Trò chơi Caro nhiều người chơi qua Server, hỗ trợ phòng đấu, đồng bộ trạng thái trận và khán giả.
- **Công nghệ dự kiến:** C#, .NET WinForms, Socket
- **Repository:** https://github.com/Nhut-26/Project_UDM_16_Caro_Game.git

## 2. Thành viên

| Họ tên | GitHub |
|---|---|
| Phan Bảo Ngọc | [@pbngoc696](https://github.com/pbngoc696) |
| Lê Trung Nam | [@trungnam27](https://github.com/trungnam27) |
| Nguyễn Văn Anh Minh | [@minh2903](https://github.com/minh2903) |
| Lê Minh Nhựt | [@Nhut-26](https://github.com/Nhut-26) |
| Nguyễn Chấn Nghiệp | [@NguyenChanNghiep](https://github.com/NguyenChanNghiep) |
| Phan Tấn Thịnh | [@ThinhIT01](https://github.com/ThinhIT01) |

## 3. Chức năng chính

- Client kết nối Server và xem danh sách người chơi trực tuyến.
- Gửi, chấp nhận hoặc từ chối lời mời thách đấu.
- Tổ chức nhiều trận đồng thời với trạng thái riêng cho từng phòng.
- Server xác thực nước đi và xử lý thắng, thua, hòa.
- Giới hạn thời gian suy nghĩ mỗi lượt; hết giờ xử lý theo luật nhóm công bố.
- Kết nối lại và tiếp tục trận trong khoảng thời gian cho phép.
- Lưu lịch sử và kết quả trận đấu.
- Xem danh sách trận đang diễn ra; tham gia phòng với vai trò khán giả.
- Đồng bộ trạng thái bàn và thời gian theo thời gian thực cho khán giả, kể cả khi vào giữa trận.
- Phân quyền khán giả chỉ xem; rời phòng không ảnh hưởng trận đấu.

## 4. Kiến trúc và giao thức

- **Mô hình:** Client–Server.
- **Thành phần:** Server quản lý kết nối, tài khoản/phiên người chơi `[CẦN CHỐT]`, phòng đấu, luật và trạng thái trận; Client hiển thị giao diện và gửi yêu cầu; Shared chứa kiểu dữ liệu/protocol dùng chung nếu phù hợp.
- **Giao thức truyền tải:** Socket `[CẦN CHỐT TCP/UDP]`.
- **Định dạng message, port, handshake, heartbeat, reconnect, timeout:** `[CẦN BỔ SUNG]`.
- Server kiểm tra mọi dữ liệu Client gửi, từ chối message sai và trả lỗi có ý nghĩa. Các tác vụ mạng không được làm treo GUI.

## 5. Cấu trúc repository

```text
Project_UDM_16_Caro_Game/
├── Code/
│   ├── Client/            # Ứng dụng WinForms phía người chơi
│   ├── Server/            # Xử lý kết nối, phòng và luật trận
│   ├── Shared/            # Protocol, DTO, enum dùng chung (nếu cần)
│   └── README.md          # Hướng dẫn build/run riêng cho mã nguồn (nếu cần)
├── DOCX/                  # Báo cáo, đặc tả, quy trình nhóm
│   └── Quy_trinh_lam_viec_nhom.md
├── Extra/                 # Tài nguyên demo, dữ liệu mẫu, log/bằng chứng phù hợp
├── PPTX/                  # Slide thuyết trình
├── .gitignore
└── README.md
```

Cấu trúc trong `Code/` là đề xuất ban đầu; điều chỉnh theo solution thực tế. Không commit thư mục build, cache dependency, file cấu hình chứa bí mật hoặc dữ liệu cá nhân.

## 6. Môi trường và cấu hình

- Hệ điều hành: `[CẦN BỔ SUNG]`
- .NET SDK/Target Framework: `.NET 11.0` (SDK `11.0.100`; Target Framework `net11.0` cho `Server`/`Shared`, `net11.0-windows` cho `Client` WinForms)
- IDE và phiên bản: `[CẦN BỔ SUNG]`
- Cấu hình IP/port: đọc từ cấu hình bên ngoài hoặc thiết lập người dùng; không hard-code theo một máy.
- Cấu hình demo: dùng dữ liệu giả lập; không lưu password, secret hay private key trong source.

## 7. Build và chạy

1. Clone repository và mở solution trong `Code/`.
2. Cấu hình địa chỉ IP, port và các tham số kết nối theo hướng dẫn nhóm.
3. Build và chạy Server ở một tiến trình.
4. Chạy ít nhất hai Client ở tiến trình/thiết bị riêng; cùng máy vẫn phải chạy Server và Client tách tiến trình.
5. Kiểm tra kết nối, mời đấu, chơi đủ một trận và kiểm tra luồng khán giả.

**Lệnh build/run chính xác:** `[CẦN BỔ SUNG khi có solution và cấu hình ổn định]`.

## 8. Kiểm thử và demo

- Functional test cho toàn bộ yêu cầu bắt buộc: đấu, nhiều phòng, hết giờ, reconnect, lịch sử, khán giả và phân quyền.
- Test dữ liệu không hợp lệ và ít nhất một tình huống mất kết nối/ngắt đột ngột.
- Stress/performance test ở ít nhất hai mức tải; công bố số Client, cấu hình máy, chỉ số và bằng chứng.
- Demo thể hiện chức năng chính và ít nhất một tình huống lỗi/mất kết nối.
- **Video demo:** `[CẦN BỔ SUNG LINK PUBLIC/UNLISTED]`.

## 9. Tài liệu

- Quy trình làm việc nhóm: [`DOCX/Quy_trinh_lam_viec_nhom.md`](DOCX/Quy_trinh_lam_viec_nhom.md)
- Báo cáo: `[CẦN BỔ SUNG]`
- Đặc tả protocol: `[CẦN BỔ SUNG]`

## 10. Giới hạn và phạm vi

- Luật Caro áp dụng (kích thước bàn, điều kiện thắng, xử lý nước bị chặn): `[CẦN CHỐT VÀ CÔNG BỐ]`.
- Cơ chế xác thực người dùng, lưu trữ, reconnect và số phòng/Client tối đa: `[CẦN BỔ SUNG]`.
- Các chức năng không thực hiện và giới hạn đã biết: `[CẦN CÔNG BỐ]`.
