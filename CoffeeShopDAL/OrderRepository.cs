using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class OrderRepository : IOrderRepository {
        private readonly CoffeeShopDbContext context;

        public OrderRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        private IQueryable<Order> Query() {
            return context.Orders
                .Include("orderItems.product")
                .Include("table.area")
                .Include("createdBy");
        }

        public Order GetById(long orderId) {
            return Query().FirstOrDefault(o => EF.Property<long>(o, "orderID") == orderId);
        }

        public List<Order> GetByCashier(long cashierStaffId) {
            return Query()
                .Where(o => EF.Property<long>(o, "CashierID") == cashierStaffId)
                .ToList();
        }

        public List<Order> GetByStatus(OrderStatus status) {
            return Query()
                .Where(o => EF.Property<OrderStatus>(o, "status") == status)
                .OrderBy(o => EF.Property<DateTime>(o, "createdAt"))
                .ToList();
        }

        public Order GetActiveOrderByTable(long tableId) {
            return Query()
                .Where(o => EF.Property<long?>(o, "TableID") == tableId
                         && (EF.Property<OrderStatus>(o, "status") == OrderStatus.Waiting
                             || EF.Property<OrderStatus>(o, "status") == OrderStatus.Preparing))
                .FirstOrDefault();
        }

        public List<Order> GetActiveOrders() {
            return Query()
                .Where(o => EF.Property<OrderStatus>(o, "status") == OrderStatus.Waiting
                         || EF.Property<OrderStatus>(o, "status") == OrderStatus.Preparing)
                .ToList();
        }

        public List<Order> GetPrepQueue() {
            // Waiting + Preparing (hàng đợi chính), CỘNG THÊM các đơn vừa Done trong vòng
            // UndoWindowSeconds gần nhất — để Barista còn thấy nút Undo trước khi đơn biến mất.
            DateTime undoSince = DateTime.Now.AddSeconds(-Order.UndoWindowSeconds);
            return Query()
                .Where(o => EF.Property<OrderStatus>(o, "status") == OrderStatus.Waiting
                         || EF.Property<OrderStatus>(o, "status") == OrderStatus.Preparing
                         || (EF.Property<OrderStatus>(o, "status") == OrderStatus.Done
                             && EF.Property<DateTime?>(o, "completedAt") != null
                             && EF.Property<DateTime?>(o, "completedAt") >= undoSince))
                .OrderBy(o => EF.Property<DateTime>(o, "createdAt"))
                .ToList();
        }

        public List<Order> GetInRange(DateTime from, DateTime to) {
            return Query()
                .Where(o => EF.Property<DateTime>(o, "createdAt") >= from
                         && EF.Property<DateTime>(o, "createdAt") <= to)
                .ToList();
        }

        public void Add(Order order) {
            context.Orders.Add(order);
        }

        public void Update(Order order) {
            // If already tracked by this context (typical when Get + mutate happen in the
            // same unit of work), SaveChanges() will auto-detect the changes — calling
            // Update() here would forcibly re-mark the whole graph as Modified, which
            // breaks newly-added child OrderItems (they use a client-generated, non-zero
            // ID, so EF can no longer tell they are new and tries to UPDATE instead of
            // INSERT them).
            if (context.Entry(order).State == EntityState.Detached)
                context.Orders.Update(order);
        }

        public void DeleteDraft(Order order) {
            context.Orders.Remove(order); // cascade xóa OrderItems con (đã cấu hình DeleteBehavior.Cascade)
        }

        public void DeleteItem(OrderItem item) {
            context.Entry(item).State = EntityState.Deleted;
        }

        public void SaveChanges() {
            context.SaveChanges();
        }

        // Gom theo trạng thái: số đơn + tổng mã đơn (tổng mã đổi khi tập đơn đổi, kể cả khi một đơn vào và một đơn
        // khác ra cùng lúc). Một truy vấn GROUP BY nhỏ, không nạp món/bàn nên đủ nhẹ để hỏi mỗi giây.
        private static string Fingerprint(IEnumerable<(OrderStatus Status, int Count, long IdSum)> rows) =>
            string.Join(";", rows.OrderBy(r => r.Status).Select(r => $"{r.Status}:{r.Count}:{r.IdSum}"));

        public string GetCashierFingerprint(long cashierId) {
            var rows = context.Orders
                .Where(o => EF.Property<OrderStatus>(o, "status") != OrderStatus.Draft)
                .Where(o => EF.Property<long?>(o, "CashierID") == cashierId
                         || EF.Property<OrderStatus>(o, "status") == OrderStatus.Waiting
                         || EF.Property<OrderStatus>(o, "status") == OrderStatus.Preparing)
                .GroupBy(o => EF.Property<OrderStatus>(o, "status"))
                .Select(g => new { Status = g.Key, Count = g.Count(), IdSum = g.Sum(x => EF.Property<long>(x, "orderID")) })
                .AsEnumerable()
                .Select(g => (g.Status, g.Count, g.IdSum));
            return Fingerprint(rows);
        }

        public string GetBaristaFingerprint() {
            DateTime undoSince = DateTime.Now.AddSeconds(-Order.UndoWindowSeconds);
            var rows = context.Orders
                .Where(o => EF.Property<OrderStatus>(o, "status") == OrderStatus.Waiting
                         || EF.Property<OrderStatus>(o, "status") == OrderStatus.Preparing
                         || (EF.Property<OrderStatus>(o, "status") == OrderStatus.Done
                             && EF.Property<DateTime?>(o, "completedAt") != null
                             && EF.Property<DateTime?>(o, "completedAt") >= undoSince))
                .GroupBy(o => EF.Property<OrderStatus>(o, "status"))
                .Select(g => new { Status = g.Key, Count = g.Count(), IdSum = g.Sum(x => EF.Property<long>(x, "orderID")) })
                .AsEnumerable()
                .Select(g => (g.Status, g.Count, g.IdSum));
            return Fingerprint(rows);
        }

        public OrderItem CreateOrderItem(Product product, int quantity, string specialNote) {
            return new OrderItemRecord(product, quantity, specialNote);
        }

        public void TrackNewItem(OrderItem item) {
            context.Entry(item).State = EntityState.Added;
        }
    }
}
