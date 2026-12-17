## 1. Thông tin Task
- **Mã task:** `SCRUM-XX`
- **Nhánh nguồn → Nhánh đích:** `feature/SCRUM-XX-mo-ta-ngan` → `dev` (hoặc `docs/SCRUM-XX-mo-ta-ngan` → `dev`)
- **Người thực hiện:** @github-username
- **Phạm vi thành phần:** `Client` / `Server` / `Shared` / `DOCX`

## 2. Mục tiêu của Task
- Mô tả ngắn gọn bài toán hoặc yêu cầu chức năng của task cần giải quyết trong tuần.

## 3. Tóm tắt các thay đổi chính
- `Đường/dẫn/file_1`: Mô tả ngắn hành vi thêm mới hoặc chỉnh sửa.
- `Đường/dẫn/file_2`: Mô tả ngắn hành vi thêm mới hoặc chỉnh sửa.

## 4. Thay đổi Protocol / Cấu hình / API dùng chung (nếu có)
- Nêu rõ thay đổi về biến cấu hình, định dạng gói tin, chữ ký hàm dùng chung hoặc ghi `Không ảnh hưởng đến API/Protocol hiện tại`.

## 5. Cách kiểm tra
### Các bước chạy kiểm tra:
1. Bước 1...
2. Bước 2...

## 6. Checklist trước khi gửi Review
- [ ] Nhánh công việc được tạo từ `dev` mới nhất (`git pull origin dev`).
- [ ] Commit message rõ nghĩa, đúng quy ước `<type>(<scope>): <mô tả> [SCRUM-XX]`, dùng tài khoản Git cá nhân.
- [ ] Đã build/chạy kiểm tra phần bị ảnh hưởng; giao tiếp mạng chạy qua Socket thực tế (không giả lập bằng lời gọi hàm nội bộ).
- [ ] Đã kiểm tra xử lý lỗi, timeout, ngắt kết nối và giải phóng tài nguyên Socket/Stream liên quan.
- [ ] Không chứa comment thừa theo quy tắc mã nguồn, không lộ secret/dữ liệu nhạy cảm, không dính file build (`bin/`, `obj/`) hay file ngoài phạm vi.
- [ ] Đã cập nhật tài liệu liên quan (nếu thay đổi ảnh hưởng môi trường/kiến trúc).
- [ ] Hướng PR vào nhánh `dev` và chờ Trưởng nhóm review & merge (không tự merge).