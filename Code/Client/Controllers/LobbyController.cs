
using CaroClient.Config;
using CaroClient.Networking;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CaroClient.Controllers
{
    public class LobbyController
    {
        // Đối tượng xử lý kết nối mạng
        private readonly NetworkClient networkClient;

        // Token quản lý việc hủy tác vụ
        private readonly CancellationTokenSource
            cancellationTokenSource = new();

        // Thông báo khi nhận dữ liệu từ Server
        public event Action<string>? LobbyMessageReceived;

        // Khởi tạo LobbyController
        public LobbyController(NetworkClient networkClient)
        {
            this.networkClient = networkClient
                ?? throw new ArgumentNullException(nameof(networkClient));

            // Đăng ký nhận thông báo từ NetworkClient
            this.networkClient.MessageReceived += OnMessageReceived;
        }

        // Nhận thông báo từ NetworkClient
        private void OnMessageReceived(string message)
        {
            LobbyMessageReceived?.Invoke(message);
        }

        // Kết nối đến Server
        public async Task<bool> ConnectToServerAsync(
            ClientConfig config)
        {
            return await networkClient.ConnectAsync(
                config,
                cancellationTokenSource.Token);
        }

        // Tạo yêu cầu gửi đến Server
        private async Task<string> SendLobbyRequestAsync(
            string action,
            object? data = null)
        {
            // Tạo mã định danh riêng cho mỗi yêu cầu
            string requestId = Guid.NewGuid().ToString();

            // Tạo nội dung yêu cầu
            var request = new
            {
                requestId = requestId,
                action = action,
                data = data
            };

            // Chuyển yêu cầu thành JSON
            string json = JsonSerializer.Serialize(request);

            // Gửi yêu cầu và chờ phản hồi
            return await networkClient.SendRequestAsync(
                requestId,
                json,
                cancellationTokenSource.Token);
        }

        // Yêu cầu tạo phòng
        public async Task<string> CreateRoomAsync()
        {
            return await SendLobbyRequestAsync("CreateRoom");
        }

        // Yêu cầu tham gia phòng
        public async Task<string> JoinRoomAsync(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
                throw new ArgumentException(
                    "Mã phòng không được để trống!",
                    nameof(roomId));

            return await SendLobbyRequestAsync(
                "JoinRoom",
                new { roomId = roomId });
        }

        // Yêu cầu danh sách phòng
        public async Task<string> GetRoomListAsync()
        {
            return await SendLobbyRequestAsync("GetRoomList");
        }

        // Ngắt kết nối và giải phóng tài nguyên
        public async Task DisconnectAsync()
        {
            cancellationTokenSource.Cancel();

            networkClient.MessageReceived -= OnMessageReceived;

            await networkClient.DisconnectAsync();

            cancellationTokenSource.Dispose();
        }
    }
}
