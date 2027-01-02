
using System;
using System.Threading;
using System.Threading.Tasks;
using CaroClient.Networking;
using CaroClient.Config;

namespace CaroClient.Controllers
{
    public class ReconnectController
    {
        private readonly NetworkClient networkClient;
        private readonly ClientConfig clientConfig;
        private readonly GameController gameController;

        private readonly SemaphoreSlim reconnectLock =
            new SemaphoreSlim(1, 1);

        private CancellationTokenSource? reconnectCts;

        private bool isDisposed;

        // Số lần thử kết nối lại.
        public int MaxReconnectAttempts { get; set; } = 5;

        // Thời gian chờ giữa hai lần thử.
        public int RetryDelayMilliseconds { get; set; } = 2000;

        // Trạng thái đang kết nối lại.
        public bool IsReconnecting { get; private set; }

        // Thông báo trạng thái kết nối.
        public event Action<string>? StatusChanged;

        // Thông báo kết nối lại thành công.
        public event Action? Reconnected;

        // Thông báo không thể kết nối lại.
        public event Action? ReconnectFailed;

        public ReconnectController(
            NetworkClient networkClient,
            ClientConfig clientConfig,
            GameController gameController)
        {
            this.networkClient = networkClient
                ?? throw new ArgumentNullException(nameof(networkClient));

            this.clientConfig = clientConfig
                ?? throw new ArgumentNullException(nameof(clientConfig));

            this.gameController = gameController
                ?? throw new ArgumentNullException(nameof(gameController));
        }

        // Bắt đầu quá trình kết nối lại.
        public async Task ReconnectAsync(
            CancellationToken cancellationToken = default)
        {
            if (isDisposed)
                return;

            // Chỉ cho phép một quá trình reconnect.
            if (!await reconnectLock.WaitAsync(
                    0,
                    cancellationToken))
            {
                return;
            }

            try
            {
                IsReconnecting = true;

                reconnectCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken);

                CancellationToken token = reconnectCts.Token;

                StatusChanged?.Invoke(
                    "Mất kết nối. Đang thử kết nối lại...");

                // Ngắt kết nối cũ nếu còn tồn tại.
                if (networkClient.IsConnected)
                {
                    await networkClient.DisconnectAsync();
                }

                // Thử kết nối lại nhiều lần.
                for (int attempt = 1;
                     attempt <= MaxReconnectAttempts;
                     attempt++)
                {
                    token.ThrowIfCancellationRequested();

                    try
                    {
                        StatusChanged?.Invoke(
                            $"Đang kết nối lại lần {attempt}/{MaxReconnectAttempts}...");

                        await networkClient.ConnectAsync(
                            clientConfig,
                            token);

                        if (networkClient.IsConnected)
                        {
                            StatusChanged?.Invoke(
                                "Đã kết nối lại Server!");

                            // Yêu cầu đồng bộ trạng thái bàn cờ.
                            await gameController.RequestResyncAsync(
                                token);

                            Reconnected?.Invoke();
                            return;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        StatusChanged?.Invoke(
                            $"Lần kết nối {attempt} thất bại: {ex.Message}");
                    }

                    if (attempt < MaxReconnectAttempts)
                    {
                        await Task.Delay(
                            RetryDelayMilliseconds,
                            token);
                    }
                }

                StatusChanged?.Invoke(
                    "Không thể kết nối lại Server!");

                ReconnectFailed?.Invoke();
            }
            catch (OperationCanceledException)
            {
                StatusChanged?.Invoke(
                    "Đã hủy quá trình kết nối lại.");
            }
            finally
            {
                IsReconnecting = false;

                reconnectCts?.Dispose();
                reconnectCts = null;

                reconnectLock.Release();
            }
        }

        // Hủy quá trình kết nối lại.
        public void CancelReconnect()
        {
            reconnectCts?.Cancel();
        }

        // Giải phóng tài nguyên.
        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            reconnectCts?.Cancel();
            reconnectCts?.Dispose();
            reconnectCts = null;

            reconnectLock.Dispose();
        }
    }
}
