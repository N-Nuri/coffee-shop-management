using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [8] Cash Out Report, [13] View Report
    public class ReportService {
        private readonly IStaffRepository staffRepo;
        private readonly IOrderRepository orderRepo;
        private readonly IShiftReportRepository shiftReportRepo;
        private readonly IProductIngredientRepository productIngredientRepo;

        public ReportService(IStaffRepository staffRepo, IOrderRepository orderRepo,
                              IShiftReportRepository shiftReportRepo,
                              IProductIngredientRepository productIngredientRepo) {
            this.staffRepo = staffRepo;
            this.orderRepo = orderRepo;
            this.shiftReportRepo = shiftReportRepo;
            this.productIngredientRepo = productIngredientRepo;
        }

        // Các đơn thuộc "ca hiện tại" của Cashier — được tạo (xác nhận thanh toán) SAU lần kết ca
        // gần nhất của họ. Dùng chung cho cả xem trước (preview) và kết ca thật, đảm bảo 1 đơn
        // không bao giờ bị tính vào 2 lần kết ca khác nhau.
        // LƯU Ý: phải tính CẢ đơn đã Cancelled (Soft Delete) vào đây, không chỉ IsRealOrder() —
        // nếu không, "Số hóa đơn đã hủy" trên báo cáo kết ca sẽ luôn ra 0 vì đơn Cancelled đã bị
        // lọc mất ngay từ bước này, dù đúng ra vẫn phải xuất hiện trong ca để lưu vết đối soát
        // (SRS 2.4.3). Chỉ có Draft (giỏ hàng nháp, chưa từng là 1 đơn thật) mới bị loại.
        private List<Order> GetCurrentShiftOrders(long cashierId) {
            ShiftReport? lastReport = shiftReportRepo.GetLastByCashier(cashierId);
            DateTime since = lastReport?.GetShiftDate() ?? DateTime.MinValue;

            return orderRepo.GetByCashier(cashierId)
                .Where(o => (o.IsRealOrder() || o.GetStatus() == OrderStatus.Cancelled)
                         && o.GetCreatedAt() > since)
                .ToList();
        }

        // Xem trước số liệu kết ca TRƯỚC KHI Cashier nhập tiền mặt thực tế — để có số đối chiếu.
        // Không tạo ShiftReport, không ghi gì vào DB (read-only).
        public ShiftSummary PreviewShiftSummary(long cashierId) {
            List<Order> shiftOrders = GetCurrentShiftOrders(cashierId);

            decimal systemCash = shiftOrders
                .Where(o => o.GetStatus() != OrderStatus.Cancelled)
                .Sum(o => o.CalculateTotalAmount());
            int totalInvoices = shiftOrders.Count(o => o.GetStatus() != OrderStatus.Cancelled);
            int cancelledInvoices = shiftOrders.Count(o => o.GetStatus() == OrderStatus.Cancelled);
            bool hasUnfinished = shiftOrders.Any(o =>
                o.GetStatus() == OrderStatus.Waiting || o.GetStatus() == OrderStatus.Preparing);

            return new ShiftSummary(systemCash, totalInvoices, cancelledInvoices, hasUnfinished);
        }

        // Cashier.GenerateShiftReport() — ShiftReport tự tính difference giữa actualCash và systemCash.
        // Mỗi đơn hàng chỉ được tính vào ĐÚNG 1 lần kết ca: chỉ lấy các đơn được tạo SAU lần kết ca
        // gần nhất của Cashier này (nếu chưa kết ca lần nào thì lấy toàn bộ lịch sử của họ).
        // expectedLastReportId: phiếu kết ca gần nhất mà màn hình kết ca đã thấy (0 = chưa có). Gửi lại cùng một
        // màn hình (bấm đúp, quay lại rồi gửi) sẽ lệch với database nên không tạo phiếu thứ hai.
        public ShiftReport GenerateShiftReport(long cashierId, decimal actualCash, string note,
                                               long? expectedLastReportId = null) {
            lock (CashOutLock)   // hai request cùng lúc phải lần lượt đọc rồi ghi; app chạy một tiến trình
                return CloseShift(cashierId, actualCash, note, expectedLastReportId);
        }

        private static readonly object CashOutLock = new();

        public long GetLastReportId(long cashierId) => shiftReportRepo.GetLastByCashier(cashierId)?.GetReportID() ?? 0;

        private ShiftReport CloseShift(long cashierId, decimal actualCash, string note, long? expectedLastReportId) {
            if (expectedLastReportId != null && expectedLastReportId != GetLastReportId(cashierId))
                throw new InvalidOperationException("Ca này đã được kết rồi. Xem số liệu ca mới trước khi kết tiếp.");

            var cashier = (Cashier)staffRepo.GetById(cashierId);
            List<Order> shiftOrders = GetCurrentShiftOrders(cashierId);

            // Không cho kết ca khi vẫn còn đơn chưa xử lý xong trong ca — tránh bỏ sót doanh thu
            // hoặc tính nhầm đơn dở dang sang ca sau.
            bool hasUnfinished = shiftOrders.Any(o =>
                o.GetStatus() == OrderStatus.Waiting || o.GetStatus() == OrderStatus.Preparing);
            if (hasUnfinished)
                throw new InvalidOperationException(
                    "Vẫn còn đơn hàng đang chờ pha chế/đang pha chế trong ca, vui lòng xử lý xong trước khi kết ca.");

            ShiftReport report = BuildShiftReport(cashier, shiftOrders, actualCash, note);

            shiftReportRepo.Add(report);
            shiftReportRepo.SaveChanges();
            return report;
        }

        private ShiftReport BuildShiftReport(Cashier cashier, List<Order> shiftOrders,
                                              decimal actualCash, string note) {
            ShiftReport report = new ShiftReport(cashier, shiftOrders);
            report.RecordActualCash(actualCash);
            report.Confirm(note);
            return report;
        }

        // Manager.ViewReport() — tổng doanh thu trong khoảng thời gian.
        // cashierId != null: chỉ tính các đơn của thu ngân đó (lọc theo nhân viên, SRS 3.1.4).
        public decimal ViewRevenue(long managerId, DateTime from, DateTime to, long? cashierId = null) {
            var manager = (Manager)staffRepo.GetById(managerId);
            List<Order> ordersInRange = FilterByCashier(orderRepo.GetInRange(from, to), cashierId);

            manager.SetAllOrders(ordersInRange);
            return manager.ViewReport(from, to);
        }

        // Manager.GetOrdersInRange() — phục vụ thống kê Top Sellers
        public List<Order> GetOrdersInRange(long managerId, DateTime from, DateTime to, long? cashierId = null) {
            var manager = (Manager)staffRepo.GetById(managerId);
            List<Order> ordersInRange = FilterByCashier(orderRepo.GetInRange(from, to), cashierId);

            manager.SetAllOrders(ordersInRange);
            return manager.GetOrdersInRange(from, to);
        }

        private static List<Order> FilterByCashier(List<Order> orders, long? cashierId) =>
            cashierId == null ? orders : orders.Where(o => o.GetCashier()?.GetStaffID() == cashierId).ToList();

        // Manager xem toàn bộ báo cáo kết ca mà Cashier đã tạo (quan hệ "views" trong Class Diagram)
        public List<ShiftReport> GetAllShiftReports() {
            return shiftReportRepo.GetAll();
        }

        // ── Biểu đồ doanh thu theo ngày / tuần / tháng (SRS 3.1.4, 4.1.13) ─────────────────────────────────
        // groupBy: "day" | "week" (tuần bắt đầu Thứ 2) | "month". Trả về MỌI mốc trong khoảng (kể cả mốc doanh
        // thu 0) để biểu đồ liền mạch; tối đa 366 mốc để một khoảng quá dài không làm treo trang.
        public List<RevenuePoint> GetRevenueSeries(long managerId, DateTime from, DateTime to,
                                                   string groupBy = "day", long? cashierId = null) {
            List<Order> real = GetOrdersInRange(managerId, from, to, cashierId).Where(o => o.IsRealOrder()).ToList();

            DateTime BucketStart(DateTime d) => groupBy switch {
                "month" => new DateTime(d.Year, d.Month, 1),
                "week" => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7)),   // về Thứ 2 của tuần đó
                _ => d.Date
            };
            DateTime Next(DateTime start) => groupBy switch {
                "month" => start.AddMonths(1),
                "week" => start.AddDays(7),
                _ => start.AddDays(1)
            };
            string Label(DateTime start) => groupBy switch {
                "month" => start.ToString("MM/yyyy"),
                "week" => start.ToString("dd/MM") + " - " + start.AddDays(6).ToString("dd/MM"),
                _ => start.ToString("dd/MM")
            };

            var points = new List<RevenuePoint>();
            for (DateTime start = BucketStart(from); start <= to && points.Count < 366; start = Next(start)) {
                DateTime end = Next(start);
                var inBucket = real.Where(o => o.GetCreatedAt() >= start && o.GetCreatedAt() < end).ToList();
                points.Add(new RevenuePoint(Label(start), start, inBucket.Sum(o => o.CalculateTotalAmount()), inBucket.Count));
            }
            return points;
        }

        // ── Nguyên liệu tiêu hao ƯỚC TÍNH (SRS 3.1.4) ───────────────────────────────────────────────────────
        // = số ly đã bán (đơn thật: Waiting/Preparing/Done, KHÔNG tính đơn hủy vì kho đã được hoàn) × định
        // lượng công thức hiện hành của từng món. Là con số ước tính để đối chiếu với tồn kho thực tế.
        public List<IngredientUsage> GetEstimatedConsumption(long managerId, DateTime from, DateTime to, long? cashierId = null) {
            var used = new Dictionary<long, (Ingredient Ingredient, decimal Amount)>();
            var recipeCache = new Dictionary<long, List<ProductIngredient>>();

            foreach (Order o in GetOrdersInRange(managerId, from, to, cashierId).Where(o => o.IsRealOrder())) {
                foreach (OrderItem item in o.GetItems()) {
                    long productId = item.GetProduct().GetProductID();
                    if (!recipeCache.TryGetValue(productId, out var recipe))
                        recipeCache[productId] = recipe = productIngredientRepo.GetByProduct(productId);
                    foreach (ProductIngredient line in recipe) {
                        long ingredientId = line.GetIngredient().GetIngredientID();
                        decimal amount = line.CalculateRequiredAmount(item.GetQuantity());
                        used[ingredientId] = used.TryGetValue(ingredientId, out var e)
                            ? (e.Ingredient, e.Amount + amount) : (line.GetIngredient(), amount);
                    }
                }
            }
            return used.Values
                .Select(u => new IngredientUsage(u.Ingredient, u.Amount))
                .OrderByDescending(u => u.Used).ThenBy(u => u.Ingredient.GetName())
                .ToList();
        }

        // Top Sellers: nhóm theo Product, sắp xếp theo tổng số lượng bán ra
        public List<(Product Product, int TotalSold)> GetTopSellers(long managerId, DateTime from, DateTime to, long? cashierId = null) {
            List<Order> orders = GetOrdersInRange(managerId, from, to, cashierId);

            return orders
                .Where(o => o.IsRealOrder())
                .SelectMany(o => o.GetItems())
                .GroupBy(item => item.GetProduct())
                .Select(g => (Product: g.Key, TotalSold: g.Sum(i => i.GetQuantity())))
                .OrderByDescending(x => x.TotalSold)
                .ToList();
        }
    }
}
