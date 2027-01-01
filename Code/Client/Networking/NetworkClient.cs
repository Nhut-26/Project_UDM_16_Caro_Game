
using CaroClient.Config;
using Shared.Protocol;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CaroClient.Networking
{
    public class NetworkClient
    {
        // Quản lý kết nối TCP
        private TcpClient? client;
        private NetworkStream? stream;

        // Quản lý vòng lặp nhận dữ liệu
        private CancellationTokenSource? receiveCts;
        private Task? receiveTask;

        // Khóa để tránh nhiều yêu cầu ghi cùng lúc
        private readonly SemaphoreSlim sendLock = new(1, 1);

        // Lưu các yêu cầu đang chờ phản hồi
        private readonly ConcurrentDictionary<
            string, TaskCompletionSource<MessageEnvelope>> pendingRequests = new();

        // Context của giao diện
        private SynchronizationContext? uiContext;

        // Thời gian chờ phản hồi
        private int requestTimeout = 5000;

        // Cấu hình JSON giống MessageFramer
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        // Sự kiện khi nhận được thông điệp từ Server
        public event Action<MessageEnvelope>? MessageReceived;

        // Sự kiện khi kết nối bị mất
        public event Action? ConnectionLost;

        // Kiểm tra trạng thái kết nối
        public bool IsConnected
        {
            get
            {
                return client != null && client.Connected;
            }
        }

        // Lưu UI context, gọi hàm này từ UI thread
        public void SetUiContext()
        {
            uiContext = SynchronizationContext.Current;
        }

        // Chuyển xử lý về UI thread
        private void DispatchToUi(Action action)
        {
            if (uiContext == null)
            {
                action();
                return;
            }

            uiContext.Post(_ => action(), null);
        }

        // Kết nối đến Server
        public async Task<bool> ConnectAsync(
            ClientConfig config,
            CancellationToken cancellationToken)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (IsConnected)
                return true;

            await DisconnectAsync();

            TcpClient newClient = new TcpClient();

            try
            {
                using CancellationTokenSource timeoutCts =
                    new CancellationTokenSource(config.Timeout);

                using CancellationTokenSource linkedCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken,
                        timeoutCts.Token);

                await newClient.ConnectAsync(
                    config.ServerIP,
                    config.ServerPort,
                    linkedCts.Token);

                client = newClient;
                stream = newClient.GetStream();

                requestTimeout = config.Timeout;

                receiveCts = new CancellationTokenSource();

                // Bắt đầu nhận frame liên tục
                receiveTask = ReceiveLoopAsync(receiveCts.Token);

                return true;
            }
            catch (OperationCanceledException)
            {
                newClient.Close();

                if (cancellationToken.IsCancellationRequested)
                    throw;

                return false;
            }
            catch (Exception)
            {
                newClient.Close();

                client = null;
                stream = null;

                return false;
            }
        }

        // Gửi MessageEnvelope và chờ phản hồi tương ứng
        public async Task<MessageEnvelope> SendRequestAsync(
            MessageEnvelope request,
            CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (!IsConnected || stream == null)
                throw new InvalidOperationException(
                    "Client chưa kết nối đến Server!");

            // Kiểm tra cấu trúc thông điệp theo SCRUM-4
            MessageFramer.ValidateEnvelope(request);

            if (string.IsNullOrWhiteSpace(request.RequestId))
                throw new ArgumentException(
                    "Request ID không hợp lệ!",
                    nameof(request));

            var completion =
                new TaskCompletionSource<MessageEnvelope>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            if (!pendingRequests.TryAdd(request.RequestId, completion))
                throw new InvalidOperationException(
                    "Request ID đang được sử dụng!");

            try
            {
                using CancellationTokenSource timeoutCts =
                    new CancellationTokenSource(requestTimeout);

                using CancellationTokenSource linkedCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken,
                        timeoutCts.Token);

                // Đóng gói MessageEnvelope thành frame
                byte[] frame = MessageFramer.EncodeFrame(request);

                await sendLock.WaitAsync(linkedCts.Token);

                try
                {
                    if (stream == null || !IsConnected)
                        throw new IOException(
                            "Kết nối Server đã bị mất!");

                    // Gửi toàn bộ frame qua TCP
                    await stream.WriteAsync(
                        frame.AsMemory(),
                        linkedCts.Token);
                }
                finally
                {
                    sendLock.Release();
                }

                // Chờ phản hồi có cùng RequestId
                return await completion.Task.WaitAsync(
                    linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw;

                throw new TimeoutException(
                    "Server không phản hồi trong thời gian quy định!");
            }
            finally
            {
                pendingRequests.TryRemove(request.RequestId, out _);
            }
        }

        // Đọc chính xác số byte cần thiết từ NetworkStream
        private async Task ReadExactlyAsync(
            NetworkStream networkStream,
            Memory<byte> buffer,
            CancellationToken cancellationToken)
        {
            await networkStream.ReadExactlyAsync(
                buffer,
                cancellationToken);
        }

        // Liên tục nhận frame từ Server
        private async Task ReceiveLoopAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (stream == null)
                        break;

                    // Bước 1: Đọc header 4 byte
                    byte[] header = new byte[MessageFramer.HeaderSize];

                    await ReadExactlyAsync(
                        stream,
                        header.AsMemory(),
                        cancellationToken);

                    // Bước 2: Giải mã độ dài body Big-Endian
                    int bodyLength = MessageFramer.DecodeHeader(header);

                    // Bước 3: Đọc đúng số byte body
                    byte[] body = new byte[bodyLength];

                    await ReadExactlyAsync(
                        stream,
                        body.AsMemory(),
                        cancellationToken);

                    // Bước 4: Chuyển JSON thành MessageEnvelope
                    MessageEnvelope? message =
                        JsonSerializer.Deserialize<MessageEnvelope>(
                            body,
                            JsonOptions);

                    if (message == null)
                        throw new InvalidDataException(
                            ProtocolErrorCodes.InvalidEnvelope);

                    // Bước 5: Kiểm tra envelope theo SCRUM-4
                    MessageFramer.ValidateEnvelope(message);

                    // Bước 6: Ghép phản hồi với request đang chờ
                    if (!string.IsNullOrWhiteSpace(message.RequestId) &&
                        pendingRequests.TryGetValue(
                            message.RequestId,
                            out var completion))
                    {
                        completion.TrySetResult(message);
                    }

                    // Bước 7: Thông báo thông điệp cho giao diện
                    DispatchToUi(() =>
                    {
                        MessageReceived?.Invoke(message);
                    });
                }
            }
            catch (OperationCanceledException)
            {
                // Vòng lặp đã được yêu cầu dừng
            }
            catch (Exception)
            {
                // Lỗi đọc frame, JSON hoặc kết nối TCP
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    // Báo lỗi cho các yêu cầu đang chờ
                    foreach (var item in pendingRequests)
                    {
                        item.Value.TrySetException(
                            new IOException(
                                "Kết nối Server đã bị mất!"));
                    }

                    DispatchToUi(() =>
                    {
                        ConnectionLost?.Invoke();
                    });
                }
            }
        }

        // Ngắt kết nối
        public async Task DisconnectAsync()
        {
            receiveCts?.Cancel();

            // Đóng TCP để giải phóng thao tác đọc đang chờ
            client?.Close();

            if (receiveTask != null)
            {
                try
                {
                    await receiveTask;
                }
                catch (OperationCanceledException)
                {
                    // Bỏ qua khi chủ động ngắt kết nối
                }
            }

            stream?.Dispose();
            client?.Dispose();
            receiveCts?.Dispose();

            client = null;
            stream = null;
            receiveCts = null;
            receiveTask = null;

            // Hủy các yêu cầu đang chờ
            foreach (var item in pendingRequests)
            {
                item.Value.TrySetException(
                    new IOException("Client đã ngắt kết nối!"));
            }

            pendingRequests.Clear();
        }
    }
}
