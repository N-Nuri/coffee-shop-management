using Microsoft.AspNetCore.Mvc;
using CoffeeShopBLL;
using CoffeeShopDAL;
using CoffeeShopModel;

namespace CoffeeShopWeb.Controllers {
    public class CashierController : Controller {
        private readonly OrderService orderService;
        private readonly ReportService reportService;
        private readonly IProductRepository productRepo;
        private readonly ITableRepository tableRepo;
        private readonly IPricingSettingsRepository pricingSettingsRepo;

        public CashierController(OrderService orderService, ReportService reportService,
                                  IProductRepository productRepo, ITableRepository tableRepo,
                                  IPricingSettingsRepository pricingSettingsRepo) {
            this.orderService = orderService;
            this.reportService = reportService;
            this.productRepo = productRepo;
            this.tableRepo = tableRepo;
            this.pricingSettingsRepo = pricingSettingsRepo;
        }

        private long CashierId => long.Parse(HttpContext.Session.GetString("StaffId")!);

        private IActionResult? RequireCashier() {
            if (HttpContext.Session.GetString("Role") != "Cashier")
                return RedirectToAction("Login", "Account");
            return null;
        }

        // Màn hình chọn bàn — bấm vào 1 Bàn để tạo/mở đơn.
        public IActionResult Index() {
            var guard = RequireCashier(); if (guard != null) return guard;

            ViewBag.Tables = tableRepo.GetAll();
            ViewBag.OccupiedTableIds = orderService.GetActiveOrders()
                .Where(o => o.GetTable() != null)
                .Select(o => o.GetTable().GetTableID())
                .ToHashSet();
            SetPoll();
            return View();
        }

        // Cập nhật gần tức thời: trang chọn bàn / đơn hàng trong ca hỏi endpoint này mỗi giây và chỉ tải lại
        // khi "phiên bản trạng thái" đổi (thay cho việc tự tải lại mù mỗi 3 giây).
        private void SetPoll() {
            ViewBag.PollUrl = Url.Action("State", "Cashier");
            ViewBag.PollVersion = orderService.GetCashierStateVersion(CashierId);
        }

        [HttpGet]
        public IActionResult State() {
            if (HttpContext.Session.GetString("Role") != "Cashier") return Unauthorized();
            return Json(new { v = orderService.GetCashierStateVersion(CashierId) });
        }

        // Use Case [7] Manage Order — danh sách đơn trong ca, tách riêng khỏi màn hình chọn bàn.
        // CHỈ hiển thị các đơn đã thực sự "ra đời" (đã thanh toán hoặc đã hủy) — giỏ hàng Draft
        // (chưa gọi món / chưa thanh toán) không được tính là 1 đơn hàng nên không hiện ở đây.
        // Có tìm kiếm (mã đơn, bàn, khu vực, trạng thái) và phân trang Next/Previous, 10 đơn mỗi trang.
        public IActionResult Orders(string? q, int page = 1) {
            var guard = RequireCashier(); if (guard != null) return guard;

            ViewBag.Paged = orderService.SearchOrders(CashierId, q, page, 10);
            ViewBag.Query = q ?? string.Empty;
            SetPoll();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateOrder(long tableId) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                Order order = orderService.CreateOrder(CashierId, tableId);
                return RedirectToAction("Detail", new { orderId = order.GetOrderID() });
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Index");
            }
        }

        public IActionResult Detail(long orderId) {
            var guard = RequireCashier(); if (guard != null) return guard;

            var orders = orderService.ViewOrderProgress(CashierId);
            var order = orders.FirstOrDefault(o => o.GetOrderID() == orderId);
            if (order == null) return NotFound();

            ViewBag.Order = order;
            ViewBag.Products = productRepo.GetAvailable();
            ViewBag.PreviewTotal = order.GetStatus() == OrderStatus.Draft
                ? orderService.PreviewTotal(orderId)
                : order.CalculateTotalAmount();

            var settings = pricingSettingsRepo.Get();
            ViewBag.LiveMusicApplicableNow = settings.IsLiveMusicEnabled() && Order.IsLiveMusicTime(DateTime.Now);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddItem(long orderId, long productId, int quantity, string? specialNote,
                                      string? size, string? iceLevel, string? sugarLevel, string[]? toppings) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                // Size / đá / đường / topping chỉ áp dụng cho đồ uống; món ăn thì bỏ qua các lựa chọn này.
                var product = productRepo.GetById(productId);
                if (product is not Drink) { size = iceLevel = sugarLevel = null; toppings = null; }

                string note = OrderOptions.BuildNote(size, iceLevel, sugarLevel, toppings, specialNote);
                orderService.RequireOwnOrder(CashierId, orderId);
                orderService.AddItem(orderId, productId, quantity, note);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Detail", new { orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Pay(long orderId, decimal amountReceived) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                decimal change = orderService.ProcessPayment(CashierId, orderId, amountReceived);
                TempData["Success"] = $"Thanh toán thành công. Tiền thừa trả khách: {change:N0} đ";
                return RedirectToAction("Orders");
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Detail", new { orderId });
            }
        }

        // Hủy bỏ giỏ hàng nháp (chưa thanh toán) — xóa cứng, không phải Soft Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DiscardDraft(long orderId) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                orderService.DiscardDraft(CashierId, orderId);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveItem(long orderId, long orderItemId) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                orderService.RequireOwnOrder(CashierId, orderId);
                orderService.RemoveItem(orderId, orderItemId);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Detail", new { orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Cancel(long orderId, string reason) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                orderService.CancelOrder(CashierId, orderId, reason);
                TempData["Success"] = "Đơn hàng đã được hủy (Soft Delete).";
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Orders");
        }

        // Use Case [8] Cash Out Report — hiển thị số tiền hệ thống tính được TRƯỚC khi Cashier
        // nhập tiền mặt thực tế, để có số đối chiếu.
        [HttpGet]
        public IActionResult CashOut() {
            var guard = RequireCashier(); if (guard != null) return guard;
            LoadCashOutScreen();
            return View();
        }

        private void LoadCashOutScreen() {
            ViewBag.Summary = reportService.PreviewShiftSummary(CashierId);
            ViewBag.LastReportId = reportService.GetLastReportId(CashierId);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CashOut(decimal actualCash, string? note, long? lastReportId) {
            var guard = RequireCashier(); if (guard != null) return guard;
            try {
                ShiftReport report = reportService.GenerateShiftReport(CashierId, actualCash, note ?? string.Empty, lastReportId);
                ViewBag.Report = report;
                return View("CashOutResult", report);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                // Nạp lại ViewBag.Summary giống hệt GET CashOut() — view CashOut.cshtml cần biến
                // này để hiển thị lại bảng số liệu; thiếu nó sẽ NullReferenceException khi render
                // (@summary.TotalInvoices) thay vì hiện đúng thông báo lỗi cho Thu ngân.
                LoadCashOutScreen();
                return View();
            }
        }
    }
}
