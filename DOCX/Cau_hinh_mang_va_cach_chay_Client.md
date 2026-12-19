# CẤU HÌNH MẠNG VÀ CÁCH CHẠY CLIENT
**(SCRUM-XX)**

**Dự án:** UDM 16 – Game Caro trực tuyến

Tài liệu mô tả phần cấu hình mạng và thiết lập kết nối TCP của Client trong dự án Caro Game. Nội dung tập trung vào việc đọc thông tin kết nối từ file cấu hình, xây dựng lớp kết nối bất đồng bộ, hỗ trợ Timeout và hủy tác vụ, đồng thời hướng dẫn chuẩn bị và khởi chạy Client.

---

## 1. Phạm vi thực hiện

### 1.1. Mục tiêu

Xây dựng các thành phần cơ bản để Client có thể kết nối đến Server thông qua giao thức TCP.

Các mục tiêu chính:

- Đọc địa chỉ IP, Port và Timeout từ file `App.config`.
- Xây dựng lớp quản lý kết nối TCP bằng `TcpClient`.
- Thực hiện kết nối bất đồng bộ bằng `async/await`.
- Hỗ trợ Timeout và hủy tác vụ bằng `CancellationToken`.
- Cung cấp chức năng ngắt kết nối TCP.
- Chuẩn bị chức năng kiểm tra kết nối từ giao diện Client.

### 1.2. Các file thực hiện

| File | Vai trò |
|---|---|
| `ClientConfig.cs` | Khai báo và đọc thông tin cấu hình mạng. |
| `NetworkClient.cs` | Quản lý kết nối TCP, Timeout và hủy tác vụ. |
| `App.config` | Lưu thông tin IP, Port và Timeout. |

### 1.3. Phạm vi chức năng

| Chức năng | Mô tả |
|---|---|
| `LoadClientConfig()` | Đọc và kiểm tra thông tin cấu hình. |
| `ConnectAsync()` | Kết nối TCP bất đồng bộ đến Server. |
| `DisconnectAsync()` | Đóng kết nối TCP. |
| `IsConnected` | Kiểm tra trạng thái kết nối hiện tại. |

---

## 2. Cấu hình mạng

### 2.1. Cấu trúc thư mục

```text
CaroClient/
│
├── Config/
│   └── ClientConfig.cs
│
├── Networking/
│   └── NetworkClient.cs
│
├── App.config
│
├── Form1.cs
└── Program.cs
```

### 2.2. Cấu hình trong App.config

File `App.config` được sử dụng để lưu thông tin kết nối đến Server.

```xml
<?xml version="1.0" encoding="utf-8" ?>
<configuration>
    <appSettings>

        <!-- Địa chỉ IP của Server -->
        <add key="ServerIP" value="127.0.0.1"/>

        <!-- Port của Server -->
        <add key="ServerPort" value="5000"/>

        <!-- Thời gian chờ 5 giây -->
        <add key="Timeout" value="5000"/>

    </appSettings>
</configuration>
```

**Bảng 1. Ý nghĩa các thông số cấu hình**

| Thông số | Giá trị hiện tại | Ý nghĩa |
|---|---|---|
| `ServerIP` | `127.0.0.1` | Địa chỉ IP của máy chủ. |
| `ServerPort` | `5000` | Cổng TCP mà Client sử dụng để kết nối. |
| `Timeout` | `5000` | Thời gian chờ kết nối tối đa, tính bằng mili giây. |

**Lưu ý:**
- `127.0.0.1` chỉ phù hợp khi Server chạy trên cùng máy tính.
- Nếu Client kết nối đến máy tính khác, cần thay bằng IP của máy Server.
- Port phải thống nhất với cấu hình lắng nghe của Server.
- Timeout hiện tại được đặt là 5000 ms, tương đương 5 giây.

### 2.3. Lớp ClientConfig

Lớp `ClientConfig` thuộc namespace `CaroClient.Config`, chịu trách nhiệm lưu trữ và đọc thông tin cấu hình mạng.

Các thuộc tính:

| Thuộc tính | Kiểu dữ liệu | Ý nghĩa |
|---|---|---|
| `ServerIP` | `string` | Địa chỉ IP của Server. |
| `ServerPort` | `int` | Cổng kết nối TCP. |
| `Timeout` | `int` | Thời gian chờ kết nối. |

**Hàm LoadClientConfig():**

Quy trình xử lý:

1. Đọc giá trị IP từ `App.config`.
2. Đọc giá trị Port.
3. Đọc giá trị Timeout.
4. Kiểm tra IP có bị bỏ trống hay không.
5. Kiểm tra Port có phải số nguyên hợp lệ từ 1 đến 65535.
6. Kiểm tra Timeout có phải số nguyên lớn hơn 0.
7. Tạo và trả về đối tượng `ClientConfig` nếu các thông tin hợp lệ.

Nếu thông tin cấu hình không hợp lệ, hàm phát sinh Exception để phần gọi hàm xử lý.

---

## 3. Sơ đồ kiến trúc Client

### 3.1. Sơ đồ các thành phần

Sơ đồ thể hiện mối quan hệ giữa file cấu hình, lớp đọc cấu hình và lớp quản lý kết nối.

```mermaid
flowchart TD
    A["App.config<br/>ServerIP - ServerPort - Timeout"]
    B["ClientConfig"]
    C["LoadClientConfig()"]
    D["NetworkClient"]
    E["ConnectAsync()"]
    F["DisconnectAsync()"]
    G["TCP Server"]

    A --> C
    C --> B
    B --> D
    D --> E
    D --> F
    E <-->|"TCP Connection"| G
```

**Hình 1. Sơ đồ kiến trúc cấu hình và kết nối Client**

### 3.2. Mô tả các thành phần

| Thành phần | Chức năng |
|---|---|
| `App.config` | Lưu các thông số cấu hình kết nối. |
| `ClientConfig` | Đọc và kiểm tra thông tin cấu hình. |
| `NetworkClient` | Quản lý đối tượng kết nối TCP. |
| `TcpClient` | Cung cấp chức năng kết nối đến Server. |
| `Server` | Tiếp nhận kết nối TCP từ Client. |

---

## 4. Sơ đồ luồng xử lý kết nối

### 4.1. Luồng đọc cấu hình

```mermaid
flowchart TD
    A([Bắt đầu]) --> B["Đọc IP, Port, Timeout"]
    B --> C{"IP có bị trống?"}
    C -->|Có| D["Phát sinh lỗi cấu hình IP"]
    C -->|Không| E{"Port hợp lệ?"}
    E -->|Không| F["Phát sinh lỗi Port"]
    E -->|Có| G{"Timeout hợp lệ?"}
    G -->|Không| H["Phát sinh lỗi Timeout"]
    G -->|Có| I["Tạo đối tượng ClientConfig"]
    I --> J([Trả về cấu hình])
    D --> K([Kết thúc])
    F --> K
    H --> K
```

**Hình 2. Luồng xử lý LoadClientConfig()**

### 4.2. Luồng kết nối TCP

```mermaid
flowchart TD
    A([Bắt đầu]) --> B["Nhận ClientConfig và CancellationToken"]
    B --> C["Tạo TcpClient"]
    C --> D["Gọi ConnectAsync(IP, Port)"]
    D --> E["Tạo Task.Delay(Timeout)"]
    E --> F["Task.WhenAny()"]
    F --> G{"Kết nối hoàn thành trước?"}
    G -->|Có| H["Await connectTask"]
    H --> I["Trả về true"]
    G -->|Không| J["Đóng kết nối"]
    J --> K{"Có yêu cầu hủy?"}
    K -->|Có| L["Phát sinh OperationCanceledException"]
    K -->|Không| M["Trả về false"]
    H --> N([Kết thúc])
    I --> N
    L --> N
    M --> N
```

**Hình 3. Luồng xử lý ConnectAsync()**

### 4.3. Luồng ngắt kết nối

```mermaid
flowchart TD
    A([Bắt đầu]) --> B{"Client có tồn tại?"}
    B -->|Không| C["Hoàn thành Task"]
    B -->|Có| D["Đóng kết nối bằng Close()"]
    D --> E["Gán client = null"]
    E --> C
    C --> F([Kết thúc])
```

**Hình 4. Luồng xử lý DisconnectAsync()**

---

## 5. Chi tiết các hàm trong chương trình

### 5.1. LoadClientConfig()

| Nội dung | Mô tả |
|---|---|
| Lớp | `ClientConfig` |
| Kiểu trả về | `ClientConfig` |
| Tham số | Không có |
| Nguồn dữ liệu | `App.config` |
| Chức năng | Đọc và kiểm tra IP, Port, Timeout. |
| Kết quả | Trả về đối tượng cấu hình hoặc phát sinh Exception. |

### 5.2. ConnectAsync()

| Nội dung | Mô tả |
|---|---|
| Lớp | `NetworkClient` |
| Kiểu trả về | `Task<bool>` |
| Tham số 1 | `ClientConfig config` |
| Tham số 2 | `CancellationToken cancellationToken` |
| Chức năng | Thiết lập kết nối TCP bất đồng bộ. |
| Thành công | Trả về `true`. |
| Thất bại / Timeout | Trả về `false`. |
| Bị hủy | Phát sinh `OperationCanceledException`. |

Các kỹ thuật được sử dụng:

- `TcpClient`: Tạo và quản lý kết nối TCP.
- `async/await`: Thực hiện thao tác bất đồng bộ.
- `Task.Delay()`: Tạo tác vụ chờ theo thời gian Timeout.
- `Task.WhenAny()`: Xác định tác vụ nào hoàn thành trước.
- `CancellationToken`: Hỗ trợ hủy tác vụ kết nối.

**Lưu ý kỹ thuật:** Trên .NET Framework, `TcpClient.ConnectAsync()` trong code hiện tại không nhận trực tiếp `CancellationToken`. Chương trình sử dụng `Task.WhenAny()` để theo dõi thời gian chờ và đóng socket khi bị Timeout hoặc hủy.

### 5.3. DisconnectAsync()

| Nội dung | Mô tả |
|---|---|
| Lớp | `NetworkClient` |
| Kiểu trả về | `Task` |
| Tham số | Không có |
| Chức năng | Đóng kết nối TCP hiện tại. |
| Xử lý | Gọi `Close()` và gán `client = null`. |
| Kết quả | Trả về Task đã hoàn thành. |

### 5.4. IsConnected

| Nội dung | Mô tả |
|---|---|
| Lớp | `NetworkClient` |
| Kiểu dữ liệu | `bool` |
| Chức năng | Kiểm tra đối tượng TCP có tồn tại và được ghi nhận là đã kết nối hay không. |

Biểu thức kiểm tra:

```csharp
return client != null && client.Connected;
```

Lưu ý: `TcpClient.Connected` không đảm bảo Server vẫn đang hoạt động tại thời điểm kiểm tra nếu kết nối đã bị mất mà Client chưa phát hiện.

---

## 6. Cách chạy Client

### 6.1. Yêu cầu môi trường

Trước khi chạy chương trình, cần chuẩn bị:

- Visual Studio đã cài đặt workload .NET Desktop Development.
- Dự án Windows Forms App (.NET Framework).
- Các file `ClientConfig.cs`, `NetworkClient.cs`, `App.config`.
- Reference `System.Configuration` trong dự án.
- Server đã được khởi chạy nếu muốn kiểm tra kết nối thực tế.

### 6.2. Các bước chạy chương trình

**Bước 1: Mở dự án**

Mở Solution CaroClient bằng Visual Studio.

**Bước 2: Kiểm tra cấu hình**

Mở file `App.config`, kiểm tra các thông số:

- ServerIP
- ServerPort
- Timeout

**Bước 3: Build chương trình**

Chọn:

`Build → Build Solution`

Kiểm tra cửa sổ Error List để đảm bảo chương trình không có lỗi biên dịch.

**Bước 4: Chọn Startup Project**

Đặt dự án CaroClient làm Startup Project.

**Bước 5: Khởi chạy**

Nhấn nút Start hoặc phím `F5` để chạy ứng dụng Windows Forms.

**Bước 6: Kiểm tra kết nối**

Sau khi chức năng kiểm tra kết nối được tích hợp vào `Form1.cs`, sử dụng nút Test Connection để thử kết nối đến Server.

---

## 7. Kiểm thử và minh chứng

### 7.1. Các trường hợp kiểm thử

| STT | Trường hợp | Dữ liệu kiểm thử | Kết quả mong đợi |
|---|---|---|---|
| TC01 | Kết nối thành công | IP và Port đúng, Server đang chạy | Kết nối thành công. |
| TC02 | IP không hợp lệ | IP sai định dạng hoặc không thể truy cập | Kết nối thất bại. |
| TC03 | Port không có dịch vụ | Port không có Server lắng nghe | Kết nối thất bại. |
| TC04 | Server không hoạt động | Server chưa được khởi chạy | Kết nối thất bại. |
| TC05 | Timeout | Server không phản hồi trong thời gian chờ | Kết nối bị kết thúc do Timeout. |
| TC06 | Hủy tác vụ | Người dùng yêu cầu hủy khi đang kết nối | Đóng socket và phát sinh ngoại lệ hủy. |
| TC07 | Ngắt kết nối | Gọi `DisconnectAsync()` | Đóng kết nối TCP. |
| TC08 | Kiểm tra GUI | Thực hiện kết nối từ giao diện | GUI vẫn tương tác được. |

### 7.2. Minh chứng cần thu thập

Các hình ảnh cần bổ sung sau khi chạy chương trình:

1. Nội dung cấu hình trong `App.config`.
2. Kết quả Build Solution thành công.
3. Kết quả kết nối TCP thành công.
4. Kết quả kết nối thất bại khi IP hoặc Port không đúng.
5. Kết quả kiểm thử Timeout.
6. Kết quả kiểm thử hủy tác vụ.
7. Giao diện vẫn phản hồi trong quá trình kết nối.

**Trạng thái hiện tại:** Các trường hợp trên là danh sách kiểm thử cần thực hiện. Chỉ đánh dấu đạt sau khi chạy thử và lưu lại kết quả thực tế.

---

## 8. Nội dung tóm tắt cho Slide thuyết trình

**Slide 1 – Cấu hình mạng**

- Sử dụng file `App.config` để lưu IP, Port và Timeout.
- Lớp `ClientConfig` đọc và kiểm tra thông tin cấu hình.
- Hạn chế sửa trực tiếp thông số trong code.

**Slide 2 – Kết nối TCP**

- Sử dụng `TcpClient` để kết nối Server.
- Sử dụng `async/await` để thực hiện kết nối bất đồng bộ.
- Sử dụng `Task.WhenAny()` để xử lý Timeout.
- Sử dụng `CancellationToken` để hỗ trợ hủy tác vụ.

**Slide 3 – Ngắt kết nối và kiểm thử**

- `DisconnectAsync()` đóng kết nối TCP.
- Kiểm tra IP, Port đúng và sai.
- Kiểm tra Timeout và hủy tác vụ.
- Kiểm tra khả năng tương tác của giao diện khi kết nối.

---

## 9. Kết luận

Phần cấu hình mạng và kết nối Client là thành phần nền tảng trong kiến trúc Client–Server của trò chơi Caro trực tuyến.

Các lớp `ClientConfig` và `NetworkClient` giúp tách biệt việc quản lý cấu hình với việc xử lý kết nối TCP. Chương trình hỗ trợ kết nối bất đồng bộ, Timeout, hủy tác vụ và ngắt kết nối, tạo cơ sở để phát triển các chức năng giao tiếp dữ liệu giữa Client và Server trong các giai đoạn tiếp theo.
