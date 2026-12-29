# 2D Football Arena

Dự án là trò chơi bóng đá 2D nhìn từ trên xuống, kết hợp mô phỏng chuyển động và điều phối cầu thủ bằng AI. Người chơi có thể đá giao hữu với AI, chơi giải đấu, đấu Local PvP trên cùng bàn phím hoặc kết nối LAN. Trong trận, nhấn **F2** để mở phòng thí nghiệm, thử các mô hình mô phỏng và xem dữ liệu trận đấu.

## Yêu cầu

- Windows
- Unity Hub và Unity Editor **Unity 6 (6000.x)**
- Kết nối mạng nếu muốn chơi LAN

> Repo này lưu nội dung trong `Assets` và chưa có `ProjectSettings`, nên cần đưa thư mục `Assets` vào một Unity project mới trước khi chạy.

## Cài đặt và chạy

1. Mở Unity Hub, tạo một project **2D** mới bằng Unity 6.
2. Sao chép thư mục `Assets` của repo vào thư mục project vừa tạo. Nếu Unity đã tạo sẵn `Assets`, hãy chép nội dung bên trong vào đó và chọn gộp thư mục khi được hỏi.
3. Mở scene `Assets/Scenes/MatchScene.unity` trong Unity Editor.
4. Nhấn **Play** để vào game.

Từ màn hình chính, chọn **Friendly Match**, **League** hoặc **Versus Mode**. Trong Versus Mode, có thể chọn Local PvP hoặc LAN Multiplayer.

## Điều khiển trong trận

| Phím | Chức năng |
| --- | --- |
| `W` `A` `S` `D` | Di chuyển cầu thủ |
| `Space` | Sút bóng; giữ để tụ lực |
| `R` hoặc `I` | Chuyền bóng |
| `E` hoặc chuột phải | Dùng kỹ năng |
| `Tab` hoặc `Q` | Đổi cầu thủ đang điều khiển |
| `P` hoặc `Esc` | Tạm dừng |
| `F2` | Mở hoặc đóng phòng thí nghiệm |

## Chơi LAN

Chạy game trên hai máy cùng mạng Wi-Fi (hoặc hai phiên bản trên cùng máy). Một người chọn **Versus Mode → LAN Multiplayer → Host Room**; người còn lại chọn **Join Room**, tìm phòng hoặc nhập địa chỉ IP của máy host rồi kết nối.

Thông tin kiến trúc, kiểm thử và checklist đánh giá được trình bày trong báo cáo dự án.
