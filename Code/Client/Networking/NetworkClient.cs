using CaroClient.Config;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CaroClient.Networking
{
    public class NetworkClient
    {
        // Quản lý kết nối TCP
        private TcpClient? client;

        // Luồng đọc và ghi dữ liệu
        private StreamReader? reader;
        private StreamWriter? writer;

        // Quản lý vòng lặp nhận dữ liệu
        private CancellationTokenSource? receiveCts;
        private Task? receiveTask;

        // Khóa để tránh nhiều yêu cầu ghi cùng lúc
        private readonly SemaphoreSlim sendLock = new(1, 1);

        // Lưu các yêu cầu đang chờ phản hồi
        private readonly ConcurrentDictionary<
            string, TaskCompletionSource<string>> pendingRequests = new();

        // Context của giao diện
        private SynchronizationContext? uiContext;

        // Thời gian chờ phản hồi
        private int requestTimeout = 5000;

        // Sự kiện khi nhận được dữ liệu từ Server
        public event Action<string>? MessageReceived;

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

                NetworkStream stream = newClient.GetStream();

                reader = new StreamReader(
                    stream,
                    Encoding.UTF8);

                writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(false))
                {
                    AutoFlush = true
                };

                requestTimeout = config.Timeout;

                receiveCts = new CancellationTokenSource();

                // Bắt đầu nhận dữ liệu liên tục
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
                reader = null;
                writer = null;

                return false;
            }
        }

        // Gửi yêu cầu và chờ phản hồi tương ứng
        public async Task<string> SendRequestAsync(
            string requestId,
            string json,
            CancellationToken cancellationToken)
        {
            if (!IsConnected || writer == null)
                throw new InvalidOperationException(
                    "Client chưa kết nối đến Server!");

            if (string.IsNullOrWhiteSpace(requestId))
                throw new ArgumentException(
                    "Request ID không hợp lệ!",
                    nameof(requestId));

            var completion = new TaskCompletionSource<string>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            if (!pendingRequests.TryAdd(requestId, completion))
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

                await sendLock.WaitAsync(linkedCts.Token);

                try
                {
                    if (writer == null || !IsConnected)
                        throw new IOException("Kết nối Server đã bị mất!");

                    // Gửi một dòng JSON đến Server
                    await writer.WriteLineAsync(
                        json.AsMemory(),
                        linkedCts.Token);
                }
                finally
                {
                    sendLock.Release();
                }

                // Chờ phản hồi có cùng requestId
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
                pendingRequests.TryRemove(requestId, out _);
            }
        }

        // Liên tục nhận dữ liệu từ Server
        private async Task ReceiveLoopAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (reader == null)
                        break;

                    // Mỗi thông điệp là một dòng JSON
                    string? message =
                        await reader.ReadLineAsync(cancellationToken);

                    if (message == null)
                        break;

                    // Tìm requestId trong phản hồi
                    try
                    {
                        using JsonDocument document =
                            JsonDocument.Parse(message);

                        if (document.RootElement.TryGetProperty(
                            "requestId", out JsonElement idElement))
                        {
                            string? requestId = idElement.GetString();

                            if (requestId != null &&
                                pendingRequests.TryGetValue(
                                    requestId, out var completion))
                            {
                                completion.TrySetResult(message);
                            }
                        }
                    }
                    catch (JsonException)
                    {
                        // Dữ liệu không phải JSON hợp lệ
                    }

                    // Thông báo dữ liệu mới cho giao diện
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
            catch (IOException)
            {
                // Kết nối TCP bị gián đoạn
            }
            catch (ObjectDisposedException)
            {
                // Luồng đã được đóng
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    // Báo lỗi cho các yêu cầu đang chờ
                    foreach (var item in pendingRequests)
                    {
                        item.Value.TrySetException(
                            new IOException("Kết nối Server đã bị mất!"));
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

            reader?.Dispose();
            writer?.Dispose();

            client?.Dispose();

            receiveCts?.Dispose();

            client = null;
            reader = null;
            writer = null;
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