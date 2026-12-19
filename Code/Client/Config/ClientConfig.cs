using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Configuration;
using System.Threading.Tasks;

namespace CaroClient.Config
{
    public class ClientConfig
    {
        // Địa chỉ IP của Server
        public string ServerIP { get; set; }

        // Cổng kết nối của Server
        public int ServerPort { get; set; }

        // Thời gian chờ kết nối (mili giây)
        public int Timeout { get; set; }

        // Hàm đọc cấu hình từ App.config
        public static ClientConfig LoadClientConfig()
        {
            // Đọc IP từ file cấu hình
            string ip = ConfigurationManager.AppSettings["ServerIP"];

            // Đọc Port từ file cấu hình
            string port = ConfigurationManager.AppSettings["ServerPort"];

            // Đọc Timeout từ file cấu hình
            string timeout = ConfigurationManager.AppSettings["Timeout"];

            // Kiểm tra cấu hình có bị thiếu không
            if (string.IsNullOrWhiteSpace(ip))
                throw new Exception("Chưa cấu hình địa chỉ IP Server!");

            // Kiểm tra Port có hợp lệ không
            int portNumber;
            if (!int.TryParse(port, out portNumber) ||
                portNumber < 1 || portNumber > 65535)
            {
                throw new Exception("Port không hợp lệ!");
            }

            // Kiểm tra Timeout có hợp lệ không
            int timeoutNumber;
            if (!int.TryParse(timeout, out timeoutNumber) ||
                timeoutNumber <= 0)
            {
                throw new Exception("Timeout không hợp lệ!");
            }

            // Trả về thông tin cấu hình
            return new ClientConfig
            {
                ServerIP = ip,
                ServerPort = portNumber,
                Timeout = timeoutNumber
            };
        }
    }
}
