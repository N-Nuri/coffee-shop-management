using System.Linq;
using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [7] Manage Order, [9] Process Order, [10] Lock Menu Item
    public class OrderService {
        private readonly IOrderRepository orderRepo;
        private readonly IProductRepository productRepo;
        private readonly IStaffRepository staffRepo;
        private readonly IIngredientRepository ingredientRepo;
        private readonly IProductIngredientRepository productIngredientRepo;
        private readonly ITableRepository tableRepo;
        private readonly IPricingSettingsRepository pricingSettingsRepo;

        public OrderService(IOrderRepository orderRepo, IProductRepository productRepo,
                             IStaffRepository staffRepo, IIngredientRepository ingredientRepo,
                             IProductIngredientRepository productIngredientRepo,
                             ITableRepository tableRepo, IPricingSettingsRepository pricingSettingsRepo) {
            this.orderRepo = orderRepo;
            this.productRepo = productRepo;
            this.staffRepo = staffRepo;
            this.ingredientRepo = ingredientRepo;
            this.productIngredientRepo = productIngredientRepo;
            this.tableRepo = tableRepo;
            this.pricingSettingsRepo = pricingSettingsRepo;
        }

        // Cashier.CreateOrder() + persist — Bàn là bắt buộc (định giá theo khu vực).
        // Nếu bàn đã có đơn đang hoạt động (Waiting/Preparing): cùng Cashier -> mở lại đơn đó
        // thay vì tạo trùng; khác Cashier -> chặn hẳn (tránh 2 nhân viên cùng đụng vào 1 bàn).
        public Order CreateOrder(long cashierId, long tableId) {
            var cashier = (Cashier)staffRepo.GetById(cashierId);
            if (cashier == null)
                throw new InvalidOperationException("Không tìm thấy Cashier.");

            Table table = tableRepo.GetById(tableId);
            if (table == null)
                throw new InvalidOperationException("Không tìm thấy bàn đã chọn.");

            Order existing = orderRepo.GetActiveOrderByTable(tableId);
            if (existing != null) {
                if (existing.GetCashier().GetStaffID() == cashierId)
                    return existing;
                throw new InvalidOperationException(
                    $"Bàn '{table.GetName()}' đang có đơn hàng khác chưa hoàn tất, không thể tạo đơn mới.");
            }

            Order order = cashier.CreateOrder();
            order.AssignTable(table);
            orderRepo.Add(order);
            orderRepo.SaveChanges();
            return order;
        }

        // Danh sách đơn đang hoạt động (Waiting/Preparing) — dùng để đánh dấu Bàn nào đang phục
        // vụ trên màn hình chọn bàn của Cashier.
        public List<Order> GetActiveOrders() {
            return orderRepo.GetActiveOrders();
        }

        // Đơn do thu ngân nào tạo thì chỉ người đó được thêm/xóa món, thanh toán và hủy.
        public void RequireOwnOrder(long cashierId, long orderId) {
            EnsureOwner(GetExistingOrder(orderId), cashierId);
        }

        private static void EnsureOwner(Order order, long cashierId) {
            if (order.GetCashier()?.GetStaffID() != cashierId)
                throw new InvalidOperationException("Đơn hàng này do thu ngân khác tạo, bạn không thể thao tác.");
        }

        private Order GetExistingOrder(long orderId) =>
            orderRepo.GetById(orderId) ?? throw new InvalidOperationException("Không tìm thấy đơn hàng.");

        private Product GetExistingProduct(long productId) =>
            productRepo.GetById(productId) ?? throw new InvalidOperationException("Không tìm thấy món.");

        // Xem trước tổng tiền của đơn còn Draft (dùng cho Cashier trước khi thu tiền)
        public decimal PreviewTotal(long orderId) {
            Order order = orderRepo.GetById(orderId);
            if (order == null) throw new InvalidOperationException("Không tìm thấy đơn hàng.");
            var settings = pricingSettingsRepo.Get();
            return order.PreviewTotalAmount(settings.GetEffectiveLiveMusicSurcharge());
        }

        // Order.AddItem() — chỉ cho phép thêm món khi Product.IsOrderable() = true
        // (đang bán VÀ không bị Barista khóa tạm khẩn cấp). Nếu món này ĐÃ có sẵn 1 dòng trong
        // đơn (từ lần bấm "Thêm vào đơn" trước đó), gộp số lượng vào dòng đó thay vì tách dòng
        // mới — ghi chú của từng ly vẫn được giữ riêng biệt (xem OrderItem.MergeAdditionalUnits).
        public void AddItem(long orderId, long productId, int quantity, string specialNote) {
            Order order = orderRepo.GetById(orderId);
            Product product = productRepo.GetById(productId);

            if (order == null) throw new InvalidOperationException("Không tìm thấy đơn hàng.");
            if (product == null) throw new InvalidOperationException("Không tìm thấy món.");
            if (!product.IsOrderable())
                throw new InvalidOperationException("Món này hiện tại đang hết hàng, vui lòng tư vấn khách chọn món khác.");

            OrderItem existing = order.GetItems().FirstOrDefault(i => i.GetProduct().GetProductID() == productId);
            if (existing != null) {
                order.MergeItem(existing, quantity, specialNote);
                orderRepo.Update(order);
                SaveOrder();
                return;
            }

            OrderItem item = orderRepo.CreateOrderItem(product, quantity, specialNote);
            order.AddItem(item);
            orderRepo.TrackNewItem(item);

            orderRepo.Update(order);
            SaveOrder();
        }

        // Xóa 1 dòng món khỏi đơn (chỉ khi đơn còn ở trạng thái Draft — chưa thanh toán)
        public void RemoveItem(long orderId, long orderItemId) {
            Order order = orderRepo.GetById(orderId);
            if (order == null) throw new InvalidOperationException("Không tìm thấy đơn hàng.");

            OrderItem item = order.GetItems().FirstOrDefault(i => i.GetOrderItemID() == orderItemId);
            if (item == null) throw new InvalidOperationException("Không tìm thấy dòng món trong đơn hàng.");

            order.RemoveItem(item);   // kiểm tra luật (chỉ Draft) và gỡ khỏi giỏ
            orderRepo.DeleteItem(item); // xóa hẳn hàng trong database, không để lại dòng mồ côi
            orderRepo.Update(order);
            SaveOrder();
        }

        // Cashier.ProcessPayment() — trừ kho tự động theo công thức (ProductIngredient) của
        // từng món trong đơn TRƯỚC khi xác nhận thanh toán; nếu bất kỳ nguyên liệu nào không đủ
        // tồn kho thì chặn thanh toán và báo lỗi rõ thiếu nguyên liệu gì.
        public decimal ProcessPayment(long cashierId, long orderId, decimal amountReceived) {
            var cashier = (Cashier)staffRepo.GetById(cashierId);
            Order order = GetExistingOrder(orderId);
            EnsureOwner(order, cashierId);

            // Món có thể bị ngừng bán / báo hết SAU khi đã vào giỏ.
            if (order.GetStatus() == OrderStatus.Draft) {
                OrderItem unavailable = order.GetItems().FirstOrDefault(i => !i.GetProduct().IsOrderable());
                if (unavailable != null)
                    throw new InvalidOperationException(
                        $"Món '{unavailable.GetProduct().GetName()}' hiện không còn bán, vui lòng xóa khỏi giỏ trước khi thanh toán.");
            }

            // 0) Kiểm tra lại bàn ngay lúc thanh toán: CreateOrder chỉ chặn được khi bàn ĐÃ có đơn
            // đang hoạt động, còn 2 giỏ nháp tạo gần như cùng lúc trên 1 bàn thì cả hai đều qua được.
            // Nếu bàn đã có đơn khác (Waiting/Preparing) thì không cho thanh toán thêm đơn thứ hai.
            if (order.GetTable() != null) {
                Order active = orderRepo.GetActiveOrderByTable(order.GetTable().GetTableID());
                if (active != null && active.GetOrderID() != order.GetOrderID())
                    throw new InvalidOperationException(
                        $"Bàn '{order.GetTable().GetName()}' đang có đơn hàng khác chưa hoàn tất, không thể thanh toán thêm đơn thứ hai.");
            }

            // 1) Tính tổng định lượng cần trừ cho mỗi nguyên liệu, gộp qua tất cả dòng món
            var required = CalculateRequiredIngredients(order);

            // 2) Kiểm tra đủ tồn kho cho TẤT CẢ nguyên liệu trước khi trừ bất kỳ nguyên liệu nào
            foreach (var (ingredient, amount) in required.Values) {
                if (amount > ingredient.GetCurrentStock())
                    throw new InvalidOperationException(
                        $"Không đủ nguyên liệu '{ingredient.GetName()}' để pha chế đơn này " +
                        $"(cần {amount} {ingredient.GetUnit()}, còn {ingredient.GetCurrentStock()} {ingredient.GetUnit()}).");
            }

            // 3) Xác nhận thanh toán (validate đủ tiền, đổi trạng thái Order)
            var pricingSettings = pricingSettingsRepo.Get();
            decimal change = cashier.ProcessPayment(order, amountReceived, pricingSettings.GetEffectiveLiveMusicSurcharge());

            // 4) Trừ kho theo công thức
            foreach (var (ingredient, amount) in required.Values) {
                ingredient.DeductStock(amount);
                ingredientRepo.Update(ingredient);
            }

            orderRepo.Update(order);
            SaveOrderAndStock();
            return change;
        }

        // Tổng định lượng nguyên liệu mà cả đơn cần (hoặc đã dùng), gộp qua tất cả dòng món theo công
        // thức hiện hành của từng món. Dùng chung cho cả lúc trừ kho (thanh toán) và hoàn kho (hủy đơn).
        private Dictionary<long, (Ingredient Ingredient, decimal Amount)> CalculateRequiredIngredients(Order order) {
            var required = new Dictionary<long, (Ingredient Ingredient, decimal Amount)>();
            foreach (OrderItem item in order.GetItems()) {
                List<ProductIngredient> recipe = productIngredientRepo.GetByProduct(item.GetProduct().GetProductID());
                foreach (ProductIngredient line in recipe) {
                    decimal amount = line.CalculateRequiredAmount(item.GetQuantity());
                    long ingredientId = line.GetIngredient().GetIngredientID();
                    if (required.TryGetValue(ingredientId, out var existing))
                        required[ingredientId] = (existing.Ingredient, existing.Amount + amount);
                    else
                        required[ingredientId] = (line.GetIngredient(), amount);
                }
            }
            return required;
        }

        private const string ChangedElsewhere =
            "Đơn hàng hoặc tồn kho vừa được thay đổi bởi một thao tác khác. Vui lòng kiểm tra lại.";

        // Lưu thay đổi chỉ liên quan đến đơn; báo rõ nếu đơn đã bị thao tác khác đổi trạng thái trước đó.
        private void SaveOrder() {
            try {
                orderRepo.SaveChanges();
            } catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException) {
                throw new InvalidOperationException(ChangedElsewhere);
            }
        }

        // Lưu đơn + kho trong MỘT lần SaveChanges (một transaction). Có hai lớp bảo vệ khi 2 người thao tác
        // cùng một khoảnh khắc: (1) tồn kho là "concurrency token" nên nếu kho vừa bị người khác đổi thì lần
        // lưu này thất bại thay vì ghi đè lên số cũ; (2) chỉ mục duy nhất trên bàn đang hoạt động không cho
        // 2 đơn Waiting/Preparing cùng một bàn.
        private void SaveOrderAndStock() {
            try {
                orderRepo.SaveChanges();
                ingredientRepo.SaveChanges();
            } catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException) {
                throw new InvalidOperationException(ChangedElsewhere);
            } catch (Microsoft.EntityFrameworkCore.DbUpdateException) {
                throw new InvalidOperationException(
                    "Bàn này vừa có đơn hàng khác được thanh toán. Vui lòng kiểm tra lại.");
            }
        }

        // Cashier.CancelOrder() — Soft Delete (Order.status = Cancelled), chỉ khi đơn còn "Waiting"
        // và bắt buộc phải có lý do hủy (audit trail). Nguyên liệu đã trừ lúc thanh toán được CỘNG LẠI
        // vào kho theo công thức hiện hành của từng món (Order.Cancel đã bảo đảm đơn từng được thanh toán).
        public void CancelOrder(long cashierId, long orderId, string reason) {
            var cashier = (Cashier)staffRepo.GetById(cashierId);
            Order order = GetExistingOrder(orderId);
            EnsureOwner(order, cashierId);

            cashier.CancelOrder(order, reason);   // kiểm tra luật + đổi trạng thái; lỗi thì dừng, chưa hoàn kho

            foreach (var (ingredient, amount) in CalculateRequiredIngredients(order).Values) {
                ingredient.AddStock(amount);
                ingredientRepo.Update(ingredient);
            }

            orderRepo.Update(order);
            SaveOrderAndStock();
        }

        // Cashier.ViewOrderProgress() — real-time status for all orders created by this Cashier
        public List<Order> ViewOrderProgress(long cashierId) {
            return orderRepo.GetByCashier(cashierId);
        }

        // Phiên bản trạng thái cho cập nhật gần tức thời (SRS 2.4.1: trễ không quá ~1 giây): trình duyệt hỏi mỗi
        // giây và chỉ tải lại trang khi chuỗi này đổi.
        public string GetCashierStateVersion(long cashierId) => orderRepo.GetCashierFingerprint(cashierId);
        public string GetBaristaStateVersion() => orderRepo.GetBaristaFingerprint();

        // Nhãn trạng thái tiếng Việt dùng cho tìm kiếm (người dùng có thể gõ "chờ", "xong", "hủy"... hoặc tên enum).
        private static string StatusSearchText(OrderStatus status) => status switch {
            OrderStatus.Waiting => "Waiting đang chờ pha chế",
            OrderStatus.Preparing => "Preparing đang pha chế",
            OrderStatus.Done => "Done đã hoàn thành xong",
            OrderStatus.Cancelled => "Cancelled đã hủy",
            _ => status.ToString()
        };

        // Danh sách đơn trong ca có TÌM KIẾM + PHÂN TRANG (SRS 3.1.2): chỉ các đơn đã thành đơn thật (không có
        // giỏ nháp Draft), mới nhất lên đầu. Khớp theo mã đơn ("12" hoặc "#12"), tên bàn, tên khu vực hoặc trạng thái.
        public PagedResult<Order> SearchOrders(long cashierId, string? query, int page, int pageSize = 10) {
            string q = TextSearch.Normalize(query);
            bool byCodeOnly = q.StartsWith('#');   // "#12" là tìm theo mã đơn, không khớp tên bàn "Bàn 12"
            if (byCodeOnly) q = q.Substring(1).Trim();

            List<Order> matches = orderRepo.GetByCashier(cashierId)
                .Where(o => o.GetStatus() != OrderStatus.Draft)
                .Where(o => q.Length == 0
                    || o.GetOrderID().ToString().Contains(q)
                    || (!byCodeOnly && (TextSearch.Matches(o.GetTable()?.GetName(), q)
                        || TextSearch.Matches(o.GetTable()?.GetArea()?.GetName(), q)
                        || TextSearch.Matches(StatusSearchText(o.GetStatus()), q))))
                .OrderByDescending(o => o.GetCreatedAt())
                .ToList();
            return new PagedResult<Order>(matches, page, pageSize);
        }

        // Hủy bỏ 1 giỏ hàng (Draft) chưa thanh toán — XÓA CỨNG vì đây chưa từng là 1 "real order"
        // (chưa có hóa đơn/doanh thu nào ghi nhận), khác với CancelOrder() là Soft Delete cho đơn
        // đã thanh toán. Chỉ chủ sở hữu (Cashier đã tạo đơn) mới được hủy.
        public void DiscardDraft(long cashierId, long orderId) {
            Order order = orderRepo.GetById(orderId);
            if (order == null) throw new InvalidOperationException("Không tìm thấy đơn hàng.");
            EnsureOwner(order, cashierId);
            if (order.GetStatus() != OrderStatus.Draft)
                throw new InvalidOperationException("Chỉ có thể hủy giỏ hàng khi chưa thanh toán.");

            orderRepo.DeleteDraft(order);
            SaveOrder();
        }

        // ── Barista side (Use Case [9] Process Order, [10] Lock Menu Item) ──

        // FIFO: 1 hàng đợi duy nhất gồm Waiting + Preparing, sắp xếp theo thời điểm thanh toán
        // (createdAt), KHÔNG tách 2 bucket rời rồi nối lại — đảm bảo đúng nghĩa FIFO.
        public List<Order> ViewPrepList(long baristaId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            var queue = orderRepo.GetPrepQueue();

            barista.SetPrepQueue(queue);
            return barista.ViewPrepList();
        }

        public void StartPreparing(long baristaId, long orderId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            Order order = GetExistingOrder(orderId);

            barista.StartPreparing(order);

            orderRepo.Update(order);
            SaveOrder();
        }

        public void CompletePreparing(long baristaId, long orderId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            Order order = GetExistingOrder(orderId);

            barista.CompletePreparing(order);

            orderRepo.Update(order);
            SaveOrder();
        }

        // Hoàn tác đánh dấu "Done" trong vòng 5 giây (Order.UndoWindowSeconds)
        public void UndoComplete(long baristaId, long orderId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            Order order = GetExistingOrder(orderId);

            barista.UndoComplete(order);

            orderRepo.Update(order);
            SaveOrder();
        }

        public void LockMenuItem(long baristaId, long productId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            Product product = GetExistingProduct(productId);

            barista.LockMenuItem(product);

            productRepo.Update(product);
            productRepo.SaveChanges();
        }

        public void UnlockMenuItem(long baristaId, long productId) {
            var barista = (Barista)staffRepo.GetById(baristaId);
            Product product = GetExistingProduct(productId);

            barista.UnlockMenuItem(product);

            productRepo.Update(product);
            productRepo.SaveChanges();
        }
    }
}
