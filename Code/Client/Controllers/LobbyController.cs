
using CaroClient.Config;
using CaroClient.Networking;
using Shared.Protocol;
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
        private CancellationTokenSource cancellationTokenSource = new();

        // Thông báo khi nhận dữ liệu từ Server
        public event Action<MessageEnvelope>? LobbyMessageReceived;

        // Khởi tạo LobbyController
        public LobbyController(NetworkClient networkClient)
        {
            this.networkClient = networkClient
                ?? throw new ArgumentNullException(nameof(networkClient));

            // Đăng ký nhận thông báo từ NetworkClient
            this.networkClient.MessageReceived += OnMessageReceived;
        }

        // Nhận thông báo từ NetworkClient
        private void OnMessageReceived(MessageEnvelope message)
        {
            LobbyMessageReceived?.Invoke(message);
        }

        // Kết nối đến Server
        public async Task<bool> ConnectToServerAsync(ClientConfig config)
        {
            return await networkClient.ConnectAsync(
                config,
                cancellationTokenSource.Token);
        }

        // Tạo và gửi yêu cầu theo cấu trúc MessageEnvelope của SCRUM-4
        private async Task<MessageEnvelope> SendLobbyRequestAsync(
            string messageType,
            object payload)
        {
            // Tạo mã định danh riêng cho mỗi yêu cầu
            string requestId = Guid.NewGuid().ToString();

            // Chuyển payload thành JsonElement
            JsonElement jsonPayload =
                JsonSerializer.SerializeToElement(payload);

            // Tạo MessageEnvelope theo protocol SCRUM-4
            var request = new MessageEnvelope
            {
                Version = 1,
                Type = messageType,
                RequestId = requestId,
                Payload = jsonPayload
            };

            // Gửi yêu cầu và chờ phản hồi tương ứng
            return await networkClient.SendRequestAsync(
                request,
                cancellationTokenSource.Token);
        }

        // Yêu cầu tạo phòng
        public async Task<MessageEnvelope> CreateRoomAsync()
        {
            return await SendLobbyRequestAsync(
                ProtocolMessageTypes.CreateRoomRequest,
                new { });
        }

        // Yêu cầu tham gia phòng
        public async Task<MessageEnvelope> JoinRoomAsync(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                throw new ArgumentException(
                    "Mã phòng không được để trống!",
                    nameof(roomId));
            }

            return await SendLobbyRequestAsync(
                ProtocolMessageTypes.JoinRoomRequest,
                new
                {
                    roomId = roomId.Trim()
                });
        }

        // Ngắt kết nối và giải phóng tài nguyên
        public async Task DisconnectAsync()
        {
            // Hủy các tác vụ đang chờ
            cancellationTokenSource.Cancel();

            // Hủy đăng ký nhận thông báo
            networkClient.MessageReceived -= OnMessageReceived;

            // Ngắt kết nối TCP
            await networkClient.DisconnectAsync();

            // Giải phóng token
            cancellationTokenSource.Dispose();

            // Tạo token mới để có thể kết nối lại
            cancellationTokenSource = new CancellationTokenSource();
        }
    }
}
