using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IOrderRepository {
        Order GetById(long orderId);
        List<Order> GetByCashier(long cashierStaffId);
        List<Order> GetByStatus(OrderStatus status);

        // Đơn đang hoạt động (Waiting hoặc Preparing) tại 1 Bàn cụ thể — dùng để chặn tạo trùng
        // đơn mới trên bàn đang có khách, bất kể Cashier nào tạo ra đơn đó.
        Order GetActiveOrderByTable(long tableId);

        // Toàn bộ đơn đang hoạt động (Waiting/Preparing) trên mọi Bàn — dùng để đánh dấu Bàn nào
        // đang phục vụ trên màn hình chọn bàn của Cashier.
        List<Order> GetActiveOrders();

        // Hàng đợi pha chế FIFO: Waiting + Preparing, MỘT truy vấn duy nhất sắp theo createdAt
        // (không tách 2 bucket rồi nối lại ở tầng Service, để đảm bảo đúng nghĩa FIFO).
        List<Order> GetPrepQueue();
        List<Order> GetInRange(DateTime from, DateTime to);
        void Add(Order order);
        void Update(Order order);

        // Xóa cứng 1 đơn còn ở trạng thái Draft (giỏ hàng chưa thanh toán) — KHÔNG áp dụng cho
        // các đơn đã trở thành "real order" (Waiting/Preparing/Done/Cancelled), những đơn đó
        // luôn phải Soft Delete để giữ lại lịch sử kiểm toán.
        void DeleteDraft(Order order);

        // Xóa hàng của 1 dòng món khỏi database (dùng khi Cashier bỏ món khỏi giỏ Draft). Chỉ gỡ
        // khỏi danh sách của Order là chưa đủ: quan hệ OrderID cho phép NULL nên EF chỉ đặt
        // OrderID = NULL và để lại dòng "mồ côi" trong bảng OrderItems.
        void DeleteItem(OrderItem item);

        void SaveChanges();

        // "Dấu vân tay" rất nhẹ của trạng thái đơn hàng mà màn hình Thu ngân đang hiển thị (đơn của chính họ +
        // mọi đơn đang hoạt động để tô màu bàn). Chuỗi đổi khi và chỉ khi có đơn đổi trạng thái / thêm / bớt;
        // trình duyệt hỏi định kỳ và chỉ tải lại trang khi chuỗi đổi (cập nhật gần tức thời, ~1 giây).
        string GetCashierFingerprint(long cashierId);

        // Tương tự cho hàng đợi pha chế của Barista (Waiting + Preparing + đơn vừa Done còn trong 5 giây hoàn tác).
        string GetBaristaFingerprint();

        // Factory for the persistence-only concrete OrderItem implementation
        OrderItem CreateOrderItem(Product product, int quantity, string specialNote);

        // Explicitly mark a newly created OrderItem as Added. Required because OrderItem's
        // ID is assigned client-side (Model uses a static counter, not a DB identity column),
        // so EF's default "non-default key => existing row" heuristic would otherwise treat
        // it as Modified when discovered through Order.orderItems navigation fixup.
        void TrackNewItem(OrderItem item);
    }
}
