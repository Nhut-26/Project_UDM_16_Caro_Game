using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace CaroClient.Config
{
    public class ClientConfig
    {
        // Địa chỉ IP của Server
        public string ServerIP { get; set; } = string.Empty;

        // Cổng kết nối của Server
        public int ServerPort { get; set; }

        // Thời gian chờ (mili giây)
        public int Timeout { get; set; }

        // Đọc cấu hình từ App.config
        public static ClientConfig LoadClientConfig()
        {
            string? ip = ConfigurationManager.AppSettings["ServerIP"];
            string? port = ConfigurationManager.AppSettings["ServerPort"];
            string? timeout = ConfigurationManager.AppSettings["Timeout"];

            // Kiểm tra IP
            if (string.IsNullOrWhiteSpace(ip) ||
                !IPAddress.TryParse(ip.Trim(), out _))
            {
                throw new Exception("Địa chỉ IP Server không hợp lệ!");
            }

            // Kiểm tra Port
            if (!int.TryParse(port, out int portNumber) ||
                portNumber < 1 || portNumber > 65535)
            {
                throw new Exception("Port không hợp lệ!");
            }

            // Kiểm tra Timeout
            if (!int.TryParse(timeout, out int timeoutNumber) ||
                timeoutNumber <= 0)
            {
                throw new Exception("Timeout không hợp lệ!");
            }

            return new ClientConfig
            {
                ServerIP = ip.Trim(),
                ServerPort = portNumber,
                Timeout = timeoutNumber
            };
        }
    }
}