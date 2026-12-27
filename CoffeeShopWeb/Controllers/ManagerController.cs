using Microsoft.AspNetCore.Mvc;
using CoffeeShopBLL;
using CoffeeShopDAL;
using CoffeeShopModel;
using System.Linq;

namespace CoffeeShopWeb.Controllers {
    public class ManagerController : Controller {
        private readonly StaffService staffService;
        private readonly StockService stockService;
        private readonly ReportService reportService;
        private readonly IIngredientRepository ingredientRepo;
        private readonly IProductRepository productRepo;
        private readonly PricingService pricingService;

        public ManagerController(StaffService staffService, StockService stockService,
                                  ReportService reportService, IIngredientRepository ingredientRepo,
                                  IProductRepository productRepo, PricingService pricingService) {
            this.staffService = staffService;
            this.stockService = stockService;
            this.reportService = reportService;
            this.ingredientRepo = ingredientRepo;
            this.productRepo = productRepo;
            this.pricingService = pricingService;
        }

        private long ManagerId => long.Parse(HttpContext.Session.GetString("StaffId")!);

        private IActionResult? RequireManager() {
            if (HttpContext.Session.GetString("Role") != "Manager")
                return RedirectToAction("Login", "Account");
            return null;
        }

        // ===== Use Case [1] Manage Staff =====
        public IActionResult Staff() {
            var guard = RequireManager(); if (guard != null) return guard;
            ViewBag.StaffList = staffService.GetAllStaff();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RegisterCashier(string fullName, string userName, string password, string? confirmPassword) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                staffService.RegisterCashier(fullName, userName, password, confirmPassword ?? string.Empty);
                TempData["Success"] = "Đăng ký tài khoản Cashier thành công.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Staff");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RegisterBarista(string fullName, string userName, string password, string? confirmPassword) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                staffService.RegisterBarista(fullName, userName, password, confirmPassword ?? string.Empty);
                TempData["Success"] = "Đăng ký tài khoản Barista thành công.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Staff");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateStaff(long staffId, string fullName, string? newPassword) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                staffService.UpdateStaffInfo(staffId, fullName, newPassword ?? string.Empty);
                TempData["Success"] = "Đã cập nhật thông tin nhân viên.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Staff");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleStaffLock(long staffId, bool currentlyActive) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                if (currentlyActive) staffService.LockStaff(staffId, ManagerId);
                else staffService.UnlockStaff(staffId);
                TempData["Success"] = "Đã cập nhật trạng thái tài khoản.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Staff");
        }

        // ===== Use Case [11] Manage Menu =====
        public IActionResult Menu() {
            var guard = RequireManager(); if (guard != null) return guard;
            var products = productRepo.GetAll();
            ViewBag.Products = products;
            ViewBag.AllIngredients = ingredientRepo.GetAll();
            ViewBag.Recipes = products.ToDictionary(p => p.GetProductID(), p => stockService.GetRecipe(p.GetProductID()));
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddDrink(string name, decimal price, string imageUrl,
                                      string size, string iceLevel, string sugarLevel,
                                      long[]? ingredientId, decimal[]? quantity, string[]? unit) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                var drink = new Drink(name, price, imageUrl ?? "", size, iceLevel, sugarLevel);
                stockService.AddProduct(ManagerId, drink, BuildRecipeLines(ingredientId, quantity, unit));
                TempData["Success"] = $"Đã thêm món '{name}' vào thực đơn.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Menu");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddFood(string name, decimal price, string imageUrl,
                                      SpicyLevels spicyLevel, string notes,
                                      long[]? ingredientId, decimal[]? quantity, string[]? unit) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                var food = new Food(name, price, imageUrl ?? "", spicyLevel, notes ?? "");
                stockService.AddProduct(ManagerId, food, BuildRecipeLines(ingredientId, quantity, unit));
                TempData["Success"] = $"Đã thêm món '{name}' vào thực đơn.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Menu");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateProduct(long productId, string name, decimal price, string? imageUrl,
                                            long[]? ingredientId, decimal[]? quantity, string[]? unit) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.UpdateProduct(productId, name, price, imageUrl ?? string.Empty,
                    BuildRecipeLines(ingredientId, quantity, unit));
                TempData["Success"] = "Đã cập nhật thông tin món và công thức.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Menu");
        }

        // Ghép 3 mảng song song (ingredientId[], quantity[], unit[]) từ form thành danh sách dòng
        // công thức; bỏ qua các dòng trống (Manager chưa chọn nguyên liệu hoặc chưa nhập số lượng).
        private static List<(long IngredientId, decimal Quantity, string Unit)> BuildRecipeLines(
                long[]? ingredientId, decimal[]? quantity, string[]? unit) {
            var lines = new List<(long, decimal, string)>();
            if (ingredientId == null) return lines;
            for (int i = 0; i < ingredientId.Length; i++) {
                if (ingredientId[i] <= 0) continue;
                decimal qty = (quantity != null && i < quantity.Length) ? quantity[i] : 0;
                if (qty <= 0) continue;
                string u = (unit != null && i < unit.Length) ? unit[i] : string.Empty;
                lines.Add((ingredientId[i], qty, u));
            }
            return lines;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleProductAvailability(long productId) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.ToggleProductAvailability(productId);
                TempData["Success"] = "Đã cập nhật trạng thái kinh doanh của món.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Menu");
        }

        // ===== Use Case [12] Manage Stock =====
        public IActionResult Stock() {
            var guard = RequireManager(); if (guard != null) return guard;
            ViewBag.LowStock = stockService.ManageStock(ManagerId);
            ViewBag.AllIngredients = ingredientRepo.GetAll();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddIngredient(string name, string supplier, string unit,
                                            decimal currentStock, decimal minimumStock) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.AddIngredient(name, supplier, unit, currentStock, minimumStock);
                TempData["Success"] = "Đã thêm nguyên liệu mới.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Stock");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateIngredient(long ingredientId, string name, string suplier,
                                               string unit, decimal minimumStock) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.UpdateIngredient(ingredientId, name, suplier, unit, minimumStock);
                TempData["Success"] = "Đã cập nhật thông tin nguyên liệu.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Stock");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ReceiveGoods(long ingredientId, decimal quantity, decimal unitPrice, string supplierName) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.ReceiveGoods(ManagerId, ingredientId, quantity, unitPrice, supplierName);
                TempData["Success"] = "Đã lập phiếu nhập kho.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Stock");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult IssueGoods(long ingredientId, decimal quantity, Reason reason) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                stockService.IssueGoods(ManagerId, ingredientId, quantity, reason);
                TempData["Success"] = "Đã lập phiếu xuất hủy kho.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Stock");
        }

        // ===== Use Case [13] View Report =====
        // groupBy: "day" | "week" | "month" cho biểu đồ doanh thu; cashierId: chỉ xem ca/đơn của 1 thu ngân.
        public IActionResult Report(DateTime? from, DateTime? to, string? groupBy, long? cashierId) {
            var guard = RequireManager(); if (guard != null) return guard;

            groupBy = groupBy is "week" or "month" ? groupBy : "day";
            if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date) {
                (from, to) = (to, from);   // người dùng chọn ngược: hoán đổi thay vì báo rỗng
                TempData["Error"] = "Ngày bắt đầu lớn hơn ngày kết thúc nên hệ thống đã đổi chỗ hai ngày cho bạn.";
            }

            // Input <input type="date"> chỉ gửi lên NGÀY (giờ luôn là 00:00:00) — phải tự cộng
            // thêm "đến cuối ngày" cho mốc "to" trong MỌI trường hợp (cả khi Manager bấm submit
            // chọn ngày cụ thể), không chỉ khi không có tham số nào được truyền lên. Nếu không,
            // mốc "to" sẽ là nửa đêm đầu ngày, loại sạch toàn bộ đơn/báo cáo phát sinh trong ngày.
            // Kẹp trong khoảng hợp lý: ngày sát DateTime.MaxValue cộng thêm sẽ tràn và trang lỗi 500.
            static DateTime Clamp(DateTime d) =>
                d.Year < 2000 ? new DateTime(2000, 1, 1) : d.Year > 2100 ? new DateTime(2100, 12, 31) : d.Date;
            DateTime f = Clamp(from ?? DateTime.Today);
            DateTime t = Clamp(to ?? DateTime.Today).AddDays(1).AddTicks(-1);

            ViewBag.From = f;
            ViewBag.To = t;
            ViewBag.GroupBy = groupBy;
            ViewBag.CashierId = cashierId;
            ViewBag.Cashiers = staffService.GetAllStaff().OfType<Cashier>().ToList();
            ViewBag.Revenue = reportService.ViewRevenue(ManagerId, f, t, cashierId);
            ViewBag.Series = reportService.GetRevenueSeries(ManagerId, f, t, groupBy, cashierId);
            ViewBag.Consumption = reportService.GetEstimatedConsumption(ManagerId, f, t, cashierId);
            ViewBag.TopSellers = reportService.GetTopSellers(ManagerId, f, t, cashierId);
            ViewBag.ShiftReports = reportService.GetAllShiftReports()
                .Where(r => r.GetShiftDate() >= f && r.GetShiftDate() <= t)
                .Where(r => cashierId == null || r.GetCashier()?.GetStaffID() == cashierId)
                .OrderByDescending(r => r.GetShiftDate())
                .ToList();
            return View();
        }

        // ===== Use Case mở rộng: Khu vực & Bàn, Phụ thu giờ nhạc sống =====
        public IActionResult Areas() {
            var guard = RequireManager(); if (guard != null) return guard;
            ViewBag.Areas = pricingService.ListAreas();
            ViewBag.Tables = pricingService.ListTables();
            ViewBag.LiveMusicSurcharge = pricingService.GetLiveMusicSurcharge();
            ViewBag.LiveMusicEnabled = pricingService.IsLiveMusicEnabled();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddArea(string name, decimal zoneSurcharge) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                pricingService.AddArea(name, zoneSurcharge);
                TempData["Success"] = "Đã thêm khu vực mới.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Areas");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateArea(long areaId, string name, decimal zoneSurcharge) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                pricingService.UpdateArea(areaId, name, zoneSurcharge);
                TempData["Success"] = "Đã cập nhật khu vực.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Areas");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddTable(string name, long areaId) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                pricingService.AddTable(name, areaId);
                TempData["Success"] = "Đã thêm bàn mới.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Areas");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateTable(long tableId, string name, long areaId) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                pricingService.UpdateTable(tableId, name, areaId);
                TempData["Success"] = "Đã cập nhật bàn.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Areas");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateLiveMusicSurcharge(decimal amount, bool enabled) {
            var guard = RequireManager(); if (guard != null) return guard;
            try {
                pricingService.UpdateLiveMusicSurcharge(amount, enabled);
                TempData["Success"] = "Đã cập nhật phụ thu giờ nhạc sống.";
            } catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Areas");
        }
    }
}
