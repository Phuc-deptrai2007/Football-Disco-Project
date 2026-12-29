using System;

namespace DiscoFootball.Core.Domain
{
    public class GameException : Exception
    {
        public string UserMessage { get; }

        public GameException(string userMessage, string technicalMessage, Exception inner = null)
            : base(technicalMessage, inner)
        {
            UserMessage = userMessage;
        }
    }

    public class InvalidStepSizeException : GameException
    {
        public float ProvidedStep { get; }

        public InvalidStepSizeException(float dt)
            : base(
                $"Bước thời gian h = {dt} không hợp lệ (yêu cầu 0 < h <= 0.25s).",
                $"Invalid integration step size dt={dt}. Must satisfy 0 < dt <= 0.25.")
        {
            ProvidedStep = dt;
        }
    }

    public class NumericalInstabilityException : GameException
    {
        public NumericalInstabilityException(string technicalMessage)
            : base(
                "Phát hiện bất ổn định số học (NaN/Infinity hoặc chia 0). Mô phỏng đã chặn an toàn.",
                technicalMessage)
        {
        }
    }

    public class OutOfDomainParameterException : GameException
    {
        public string ParameterName { get; }

        public OutOfDomainParameterException(string paramName, float actualValue, string expectedRange)
            : base(
                $"Tham số '{paramName}' = {actualValue} nằm ngoài miền hợp lệ ({expectedRange}).",
                $"Parameter '{paramName}'={actualValue} out of domain ({expectedRange}).")
        {
            ParameterName = paramName;
        }
    }

    public class NonConvergenceException : GameException
    {
        public int MaxIterations { get; }
        public float FinalResidual { get; }

        public NonConvergenceException(string algorithmName, int maxIter, float residual)
            : base(
                $"Thuật toán '{algorithmName}' không hội tụ sau {maxIter} bước lặp (sai số dư = {residual:E3}).",
                $"{algorithmName} failed to converge within {maxIter} iterations; residual={residual}.")
        {
            MaxIterations = maxIter;
            FinalResidual = residual;
        }
    }

    public class SaveCorruptedException : GameException
    {
        public SaveCorruptedException(string technicalMessage, Exception inner = null)
            : base("Tệp lưu game (savegame.json) bị hỏng hoặc sai định dạng. Vui lòng tạo trận mới.", technicalMessage, inner) { }
    }

    public class ConfigLoadException : GameException
    {
        public ConfigLoadException(string fileName, string technicalMessage, Exception inner = null)
            : base($"Không thể tải tệp cấu hình '{fileName}'. Đang dùng thông số mặc định.", technicalMessage, inner) { }
    }

    public class InvalidMatchStateException : GameException
    {
        public InvalidMatchStateException(string technicalMessage)
            : base("Chuyển trạng thái trận đấu không hợp lệ. Hệ thống đã chặn an toàn.", technicalMessage) { }
    }

    public class StorageIOException : GameException
    {
        public string FilePath { get; }

        public StorageIOException(string filePath, string technicalMessage, Exception inner = null)
            : base($"Không thể ghi/đọc tệp lưu trữ '{filePath}'. Vui lòng kiểm tra quyền truy cập ổ đĩa.", technicalMessage, inner)
        {
            FilePath = filePath;
        }
    }

    public class NetworkConnectionException : GameException
    {
        public string EndPoint { get; }

        public NetworkConnectionException(string endPoint, string technicalMessage, Exception inner = null)
            : base($"Kết nối LAN tới '{endPoint}' gặp lỗi hoặc gói tin không hợp lệ. Vui lòng kiểm tra IP/Port và tường lửa.", technicalMessage, inner)
        {
            EndPoint = string.IsNullOrWhiteSpace(endPoint) ? "LAN" : endPoint;
        }
    }
}
