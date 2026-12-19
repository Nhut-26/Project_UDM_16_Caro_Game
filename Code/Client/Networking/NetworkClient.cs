using CaroClient.Config;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CaroClient.Networking
{
    public class NetworkClient
    {
        // Đối tượng quản lý kết nối TCP
        private TcpClient client;

        // Kiểm tra trạng thái kết nối
        public bool IsConnected
        {
            get
            {
                return client != null && client.Connected;
            }
        }

        // Hàm kết nối đến Server
        public async Task<bool> ConnectAsync(
            ClientConfig config,
            CancellationToken cancellationToken)
        {
            // Kiểm tra cấu hình
            if (config == null)
                throw new ArgumentNullException("config");

            // Tạo đối tượng kết nối mới
            TcpClient newClient = new TcpClient();

            // Lưu đối tượng kết nối hiện tại
            client = newClient;

            try
            {
                // Bắt đầu kết nối TCP
                Task connectTask = newClient.ConnectAsync(
                    config.ServerIP,
                    config.ServerPort
                );

                // Tạo thời gian chờ và hỗ trợ hủy tác vụ
                Task timeoutTask = Task.Delay(
                    config.Timeout,
                    cancellationToken
                );

                // Chờ kết nối hoặc hết thời gian chờ
                Task completedTask = await Task.WhenAny(
                    connectTask,
                    timeoutTask
                );

                // Nếu người dùng hủy hoặc hết thời gian chờ
                if (completedTask != connectTask)
                {
                    newClient.Close();

                    // Nếu do người dùng hủy thì báo lỗi hủy
                    cancellationToken.ThrowIfCancellationRequested();

                    return false;
                }

                // Kiểm tra kết quả kết nối
                await connectTask;

                return true;
            }
            catch (OperationCanceledException)
            {
                newClient.Close();

                throw;
            }
            catch
            {
                // Nếu kết nối thất bại thì đóng kết nối
                newClient.Close();

                return false;
            }
            finally
            {
                // Nếu kết nối thất bại thì xóa đối tượng
                if (!newClient.Connected && client == newClient)
                {
                    client = null;
                }
            }
        }


        // Hàm ngắt kết nối
        public Task DisconnectAsync()
        {
            if (client != null)
            {
                client.Close();
                client = null;
            }

            return Task.FromResult(0);
        }
    }
}