# QUY TRÌNH LÀM VIỆC NHÓM

Dự án UDM_16 — Game Caro trực tuyến

Bản dự thảo để thống nhất cách phối hợp, quản lý nhánh, commit và kiểm tra thay đổi trong repository của nhóm.

## 1. Phạm vi và nguyên tắc

Áp dụng cho mọi thành viên làm việc trên repository Project_UDM_16_Caro_Game. Mỗi người dùng tài khoản Git cá nhân để commit phần việc do mình thực hiện. Nhánh tích hợp là dev; nhánh main chỉ nhận phiên bản đã được nhóm xác nhận ổn định hoặc phục vụ phát hành/demo.

- Mỗi công việc cần có mã task/SCRUM-XX và người phụ trách; thống nhất phạm vi, tiêu chí hoàn thành và phụ thuộc trước khi sửa.

- Chia thay đổi theo nhiệm vụ nhỏ, tránh nhiều người sửa cùng một file hoặc trộn tính năng không liên quan trong một nhánh.

- Trao đổi sớm khi bị chặn, phát hiện lỗi giao thức hoặc cần thay đổi API dùng chung; cập nhật tiến độ để tránh tích hợp bất ngờ.

## 2. Quy ước nhánh

Mọi nhánh công việc được tạo từ dev mới nhất. Dùng tiền tố `feature/` cho thay đổi mã nguồn và `docs/` cho tài liệu, theo mẫu:

```text
docs/SCRUM-XX-task
```

Thay SCRUM-XX bằng mã công việc thực tế, task bằng mô tả ngắn, không dấu, phân tách bằng dấu gạch nối. Ví dụ:

```text
docs/SCRUM-12-update-readme
```

Ví dụ trên là nhánh tài liệu. Với thay đổi mã nguồn, dùng `feature/SCRUM-XX-task`, ví dụ `feature/SCRUM-18-validate-move`. Không commit trực tiếp lên dev hoặc main.

### Tạo nhánh mới từ dev

```text
git switch dev
```

```text
git pull origin dev
```

```text
git switch -c "docs/SCRUM-XX-task"
```

Luôn kiểm tra đang ở đúng repository và nhánh trước khi bắt đầu. Nếu dev có thay đổi mới trong lúc làm, đồng bộ dev rồi cập nhật nhánh công việc trước khi mở PR hoặc trước khi tích hợp.

### Đồng bộ nhánh đang làm

```text
git fetch origin
```

```text
git switch dev
```

```text
git pull origin dev
```

```text
git switch "docs/SCRUM-XX-task"
```

```text
git merge dev
```

Nếu nhóm thống nhất dùng rebase thay merge thì áp dụng nhất quán; không tự ý rewrite lịch sử nhánh đã được người khác dùng chung.

## 3. Quy trình làm việc và Pull Request

1. Cập nhật dev từ origin trước khi tạo nhánh mới.

1. Tạo nhánh đúng quy ước và chỉ triển khai phạm vi task đã nhận.

1. Commit thường xuyên theo từng thay đổi có ý nghĩa; kiểm tra diff, file được stage và trạng thái build/chạy phù hợp.

1. Push nhánh công việc lên remote, không push công việc lên dev:

```text
git push -u origin "docs/SCRUM-XX-task"
```

1. Mở Pull Request từ nhánh công việc vào dev. Ghi mã task, mục tiêu, nội dung thay đổi, cách kiểm tra và ảnh/log nếu giao diện hoặc lỗi cần minh họa.

1. Ít nhất một thành viên khác xem xét thay đổi trước khi merge. Tác giả xử lý góp ý và cập nhật PR.

1. Chỉ merge sau khi phần việc chạy được, xung đột đã xử lý và reviewer đồng ý. Xóa nhánh sau khi merge nếu không còn cần dùng.

## 4. Quy ước commit

Commit message ngắn, mô tả hành động và nội dung cụ thể; có thể gắn mã task. Không dùng các message chung chung như “update”, “fix”, “final”.

Mẫu đề xuất:

```text
<type>(<scope>): <mô tả ở dạng hành động> [SCRUM-XX]
```

Ví dụ:

docs(readme): add project setup and demo sections [SCRUM-12]

feat(server): validate move before broadcasting [SCRUM-18]

fix(client): restore board state after reconnect [SCRUM-23]

- Các type thường dùng: feat, fix, docs, refactor, test, chore.

- Một commit nên thể hiện một mục đích rõ; không gom file sinh tự động hoặc thay đổi không liên quan.

- Không commit bằng tài khoản của thành viên khác; cấu hình đúng user.name và user.email của Git cá nhân.

## 5. Kiểm tra trước khi push hoặc mở PR

- Đọc lại git status và git diff; chỉ stage những file thuộc task.

- Build/chạy các phần bị ảnh hưởng; chạy kiểm thử phù hợp nếu nhóm đã có.

- Kiểm tra luồng Client–Server qua socket thực tế; không thay giao tiếp mạng cốt lõi bằng lời gọi hàm nội bộ để trình diễn.

- Kiểm tra trạng thái lỗi, timeout, ngắt kết nối và giải phóng socket/tài nguyên ở phần có liên quan.

- Với thay đổi protocol hoặc dữ liệu dùng chung, cập nhật tài liệu và báo các thành viên phụ thuộc trước khi merge.

## 6. An toàn repository và tài nguyên

- Không đưa password, token, secret, private key, thông tin đăng nhập thật hoặc dữ liệu cá nhân vào source, lịch sử Git, log hay ảnh demo.

- Không commit file build, cache dependency, file tạm hoặc output IDE; duy trì .gitignore phù hợp .NET/Visual Studio.

- Không ghi nội dung bí mật vào log. Dùng dữ liệu giả lập cho demo và báo cáo.

- Đưa IP, port và thiết lập môi trường vào cấu hình có thể thay đổi; cung cấp file mẫu không chứa bí mật khi cần.

- Không xóa, force-push hoặc ghi đè thay đổi của người khác khi chưa trao đổi với nhóm.

## 7. Phối hợp nhóm

- Chia phần việc theo thành phần (Client, Server, Shared, kiểm thử, tài liệu) và ghi rõ người phụ trách cùng người hỗ trợ.

- Thống nhất trước các kiểu message, tên sự kiện, luật Caro, xử lý hết giờ, reconnect và quyền khán giả.

- Thông báo trước khi sửa file dùng chung hoặc API; giữ PR vừa đủ nhỏ để reviewer có thể kiểm tra.

- Nếu phát sinh xung đột merge, người sửa kiểm tra kết quả sau merge và phối hợp với tác giả của phần giao nhau.

- Cập nhật README, báo cáo, test evidence và video demo khi thay đổi ảnh hưởng đến cách build, chạy, kiến trúc hoặc chức năng.

- Repository cần có tiến độ đều đặn; nhóm theo dõi công việc hàng tuần để sẵn sàng cho các mốc kiểm tra của môn học.

## 8. Checklist hoàn tất task

- ☐ Task/SCRUM-XX được ghi trong nhánh và PR.

- ☐ Nhánh được tạo từ dev mới nhất và đã push lên origin.

- ☐ Commit message cụ thể, dùng tài khoản cá nhân.

- ☐ Thay đổi đã được build/chạy hoặc kiểm tra theo phạm vi.

- ☐ Không có secret, file build/cache hay thay đổi ngoài phạm vi.

- ☐ PR hướng vào dev, có mô tả và được thành viên khác review.

- ☐ Tài liệu liên quan được cập nhật nếu cần.

## 9. Ghi chú yêu cầu dự án

Các yêu cầu chức năng đang được dùng để định hướng README và phát triển gồm: danh sách người chơi online; mời đấu; nhiều trận đồng thời; xác thực nước đi và kết quả; giới hạn lượt; reconnect; lịch sử trận; phòng khán giả đồng bộ thời gian thực; phân quyền khán giả chỉ xem và rời phòng an toàn.

Yêu cầu chung của môn học còn bao gồm mô tả kiến trúc và protocol, cấu hình IP/port, xử lý dữ liệu sai và mất kết nối, kiểm thử chức năng cùng stress/performance ở ít nhất hai mức tải, demo và báo cáo có bằng chứng. Nhóm cần công bố rõ luật Caro, cấu hình và giới hạn sản phẩm.