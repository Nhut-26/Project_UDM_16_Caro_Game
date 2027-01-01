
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
            // Đăng ký lại nhận thông báo khi kết nối lại
            // -= trước để tránh đăng ký trùng nhiều lần
            networkClient.MessageReceived -= OnMessageReceived;
            networkClient.MessageReceived += OnMessageReceived;

            bool connected = await networkClient.ConnectAsync(
                config,
                cancellationTokenSource.Token);

            // Nếu kết nối thất bại thì hủy đăng ký
            if (!connected)
            {
                networkClient.MessageReceived -= OnMessageReceived;
            }

            return connected;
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

        // Yêu cầu tham gia Lobby
        public async Task<MessageEnvelope> JoinLobbyAsync(string nickname)
        {
            return await SendLobbyRequestAsync(
                "JOIN_LOBBY_REQUEST",
                new
                {
                    nickname = nickname
                });
        }

        // Yêu cầu danh sách người chơi online
        public async Task<MessageEnvelope> ListOnlineAsync()
        {
            return await SendLobbyRequestAsync(
                "LIST_ONLINE_REQUEST",
                new { });
        }

        // Yêu cầu danh sách trận đấu
        public async Task<MessageEnvelope> ListMatchesAsync()
        {
            return await SendLobbyRequestAsync(
                "LIST_MATCHES_REQUEST",
                new { });
        }

        // Yêu cầu gửi lời mời
        public async Task<MessageEnvelope> SendInviteAsync(
            string targetSessionId,
            int boardSize)
        {
            return await SendLobbyRequestAsync(
                "SEND_INVITE_REQUEST",
                new
                {
                    targetSessionId = targetSessionId,
                    boardSize = boardSize
                });
        }

        // Yêu cầu chấp nhận lời mời
        public async Task<MessageEnvelope> AcceptInviteAsync(string inviteId)
        {
            return await SendLobbyRequestAsync(
                "ACCEPT_INVITE_REQUEST",
                new
                {
                    inviteId = inviteId
                });
        }

        // Yêu cầu từ chối lời mời
        public async Task<MessageEnvelope> RejectInviteAsync(string inviteId)
        {
            return await SendLobbyRequestAsync(
                "REJECT_INVITE_REQUEST",
                new
                {
                    inviteId = inviteId
                });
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
