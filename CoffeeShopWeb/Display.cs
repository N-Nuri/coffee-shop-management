using CoffeeShopModel;

namespace CoffeeShopWeb {
    // Chữ hiện ra cho người dùng thay cho tên enum / tên lớp trong code.
    public static class Display {
        public static string Status(OrderStatus status) => status switch {
            OrderStatus.Draft => "Giỏ nháp",
            OrderStatus.Waiting => "Chờ pha chế",
            OrderStatus.Preparing => "Đang pha chế",
            OrderStatus.Done => "Hoàn thành",
            OrderStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        public static string Role(string? role) => role switch {
            "Manager" => "Quản lý",
            "Cashier" => "Thu ngân",
            "Barista" => "Pha chế",
            _ => role ?? ""
        };

        public static string ProductType(string type) => type switch {
            "Drink" => "Đồ uống",
            "Food" => "Đồ ăn",
            _ => type
        };
    }
}
