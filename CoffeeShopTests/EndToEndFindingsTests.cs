using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;
using Xunit.Abstractions;

namespace CoffeeShopTests {

    // Các lỗi tìm được khi test đầu-cuối toàn bộ chức năng. Mỗi test in ra dữ liệu đầu vào, kết quả mong đợi
    // và kết quả thực tế.
    public class EndToEndFindingsTests : IDisposable {
        private readonly ITestOutputHelper output;
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly StaffRepository staffRepo;
        private readonly OrderRepository orderRepo;
        private readonly ProductRepository productRepo;
        private readonly IngredientRepository ingredientRepo;
        private readonly ProductIngredientRepository recipeRepo;
        private readonly OrderService orderService;
        private readonly StockService stockService;
        private readonly StaffService staffService;
        private readonly ReportService reportService;
        private readonly AuthService authService;
        private readonly Manager manager;
        private readonly Cashier cashierA, cashierB;
        private readonly Barista barista;
        private readonly Ingredient beans;
        private readonly Drink coffee;
        private readonly Table table1, table2;

        public EndToEndFindingsTests(ITestOutputHelper output) {
            this.output = output;
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();

            staffRepo = new StaffRepository(context);
            orderRepo = new OrderRepository(context);
            productRepo = new ProductRepository(context);
            ingredientRepo = new IngredientRepository(context);
            recipeRepo = new ProductIngredientRepository(context);
            var tableRepo = new TableRepository(context);
            orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, recipeRepo,
                tableRepo, new PricingSettingsRepository(context));
            stockService = new StockService(staffRepo, productRepo, ingredientRepo, new GoodsRepository(context),
                new NotificationRepository(context), recipeRepo);
            staffService = new StaffService(staffRepo);
            reportService = new ReportService(staffRepo, orderRepo, new ShiftReportRepository(context), recipeRepo);
            authService = new AuthService(staffRepo);

            manager = new Manager(1, "Quản lý", "admin", "Admin@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            cashierA = staffService.RegisterCashier("Thu ngân A", "cashierA", "Cashier@123");
            cashierB = staffService.RegisterCashier("Thu ngân B", "cashierB", "Cashier@123");
            barista = staffService.RegisterBarista("Pha chế", "barista01", "Barista@123");

            var areaRepo = new AreaRepository(context);
            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            table1 = new Table("Bàn 1", area);
            table2 = new Table("Bàn 2", area);
            tableRepo.Add(table1);
            tableRepo.Add(table2);
            tableRepo.SaveChanges();

            beans = stockService.AddIngredient("Cà phê hạt", "NCC", "kg", 10m, 1m);
            coffee = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), coffee);
            stockService.SetRecipe(coffee.GetProductID(), new() { (beans.GetIngredientID(), 0.03m, "kg") });
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        private Order Draft(Cashier by, Table table, int quantity = 1) {
            Order o = orderService.CreateOrder(by.GetStaffID(), table.GetTableID());
            orderService.AddItem(o.GetOrderID(), coffee.GetProductID(), quantity, "");
            return o;
        }

        private decimal Stock() => ingredientRepo.GetById(beans.GetIngredientID()).GetCurrentStock();

        private OrderStatus Status(Order o) => orderRepo.GetById(o.GetOrderID()).GetStatus();

        private Exception? Run(string input, string expected, Action action) {
            var error = Record.Exception(action);
            output.WriteLine($"Đầu vào : {input}");
            output.WriteLine($"Mong đợi: {expected}");
            output.WriteLine($"Thực tế : {(error == null ? "không báo lỗi" : $"{error.GetType().Name}: {error.Message}")}");
            return error;
        }

        private void Print(string input, object expected, object actual) {
            output.WriteLine($"Đầu vào : {input}");
            output.WriteLine($"Mong đợi: {expected}");
            output.WriteLine($"Thực tế : {actual}");
        }

        // ───────── Đơn của thu ngân nào, người đó xử lý ─────────

        [Fact]
        public void ProcessPayment_OfAnotherCashiersDraft_IsRejected_AndStockUntouched() {
            Order o = Draft(cashierA, table1);
            var error = Run("thu ngân B thanh toán giỏ của thu ngân A", "bị từ chối, đơn vẫn Draft, kho 10",
                () => orderService.ProcessPayment(cashierB.GetStaffID(), o.GetOrderID(), 100000m));
            output.WriteLine($"Đơn: {Status(o)}, kho: {Stock()}");
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(OrderStatus.Draft, Status(o));
            Assert.Equal(10m, Stock());
        }

        [Fact]
        public void CancelOrder_OfAnotherCashier_IsRejected() {
            Order o = Draft(cashierA, table1);
            orderService.ProcessPayment(cashierA.GetStaffID(), o.GetOrderID(), 100000m);
            var error = Run("thu ngân B hủy đơn đã thanh toán của A", "bị từ chối, đơn vẫn Waiting",
                () => orderService.CancelOrder(cashierB.GetStaffID(), o.GetOrderID(), "phá"));
            output.WriteLine($"Đơn: {Status(o)}");
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(OrderStatus.Waiting, Status(o));
        }

        // ───────── Giá đã bán không đổi khi sửa thực đơn ─────────

        [Fact]
        public void ChangingAProductPrice_DoesNotRewritePaidOrdersOrRevenue() {
            Order o = Draft(cashierA, table1, 2);
            orderService.ProcessPayment(cashierA.GetStaffID(), o.GetOrderID(), 100000m);

            stockService.UpdateProduct(coffee.GetProductID(), "Cà phê đen", 99000m, "");
            context.ChangeTracker.Clear();

            decimal total = orderRepo.GetById(o.GetOrderID()).CalculateTotalAmount();
            decimal revenue = reportService.ViewRevenue(manager.GetStaffID(), DateTime.Today, DateTime.Today.AddDays(1));
            decimal systemCash = reportService.PreviewShiftSummary(cashierA.GetStaffID()).SystemCash;
            Print("bán 2 ly giá 20.000 rồi đổi giá thành 99.000", "tổng đơn = doanh thu = tiền ca = 40000",
                $"tổng đơn {total}, doanh thu {revenue}, tiền ca {systemCash}");
            Assert.Equal(40000m, total);
            Assert.Equal(40000m, revenue);
            Assert.Equal(40000m, systemCash);
        }

        [Fact]
        public void ADraftCart_IsChargedThePriceCurrentAtPayment() {
            Order o = Draft(cashierA, table1);
            stockService.UpdateProduct(coffee.GetProductID(), "Cà phê đen", 30000m, "");
            decimal change = orderService.ProcessPayment(cashierA.GetStaffID(), o.GetOrderID(), 50000m);
            Print("vào giỏ lúc giá 20.000, đổi giá 30.000 rồi mới thanh toán 50.000", "thối 20000", change);
            Assert.Equal(20000m, change);
        }

        // ───────── Món hết / ngừng bán sau khi đã vào giỏ ─────────

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Payment_IsBlocked_WhenAnItemBecameUnavailableAfterItWasAdded(bool discontinued) {
            Order o = Draft(cashierA, table1);
            if (discontinued) stockService.ToggleProductAvailability(coffee.GetProductID());
            else orderService.LockMenuItem(barista.GetStaffID(), coffee.GetProductID());

            var error = Run(discontinued ? "Quản lý ngừng bán món đang trong giỏ" : "Pha chế báo hết món đang trong giỏ",
                "không cho thanh toán, nêu tên món", () => orderService.ProcessPayment(cashierA.GetStaffID(), o.GetOrderID(), 100000m));
            Assert.IsType<InvalidOperationException>(error);
            Assert.Contains("Cà phê đen", error!.Message);
            Assert.Equal(OrderStatus.Draft, Status(o));
        }

        // ───────── Thông báo lỗi dễ hiểu thay vì lỗi nội bộ ─────────

        [Theory]
        [InlineData("UpdateProduct", "Không tìm thấy món")]
        [InlineData("ToggleProductAvailability", "Không tìm thấy món")]
        [InlineData("ReceiveGoods", "Không tìm thấy nguyên liệu")]
        [InlineData("IssueGoods", "Không tìm thấy nguyên liệu")]
        [InlineData("UpdateIngredient", "Không tìm thấy nguyên liệu")]
        [InlineData("StartPreparing", "Không tìm thấy đơn hàng")]
        [InlineData("CompletePreparing", "Không tìm thấy đơn hàng")]
        [InlineData("UndoComplete", "Không tìm thấy đơn hàng")]
        [InlineData("CancelOrder", "Không tìm thấy đơn hàng")]
        [InlineData("LockMenuItem", "Không tìm thấy món")]
        [InlineData("UnlockMenuItem", "Không tìm thấy món")]
        public void UnknownId_GivesAReadableMessage(string operation, string message) {
            const long missing = 999999;
            var error = Run($"{operation} với mã {missing}", $"InvalidOperationException \"{message}\"", () => {
                switch (operation) {
                    case "UpdateProduct": stockService.UpdateProduct(missing, "x", 1m, ""); break;
                    case "ToggleProductAvailability": stockService.ToggleProductAvailability(missing); break;
                    case "ReceiveGoods": stockService.ReceiveGoods(manager.GetStaffID(), missing, 1m, 1m, "x"); break;
                    case "IssueGoods": stockService.IssueGoods(manager.GetStaffID(), missing, 1m, Reason.BROKEN); break;
                    case "UpdateIngredient": stockService.UpdateIngredient(missing, "x", "x", "kg", 1m); break;
                    case "StartPreparing": orderService.StartPreparing(barista.GetStaffID(), missing); break;
                    case "CompletePreparing": orderService.CompletePreparing(barista.GetStaffID(), missing); break;
                    case "UndoComplete": orderService.UndoComplete(barista.GetStaffID(), missing); break;
                    case "CancelOrder": orderService.CancelOrder(cashierA.GetStaffID(), missing, "x"); break;
                    case "LockMenuItem": orderService.LockMenuItem(barista.GetStaffID(), missing); break;
                    case "UnlockMenuItem": orderService.UnlockMenuItem(barista.GetStaffID(), missing); break;
                }
            });
            Assert.IsType<InvalidOperationException>(error);
            Assert.Contains(message, error!.Message);
        }

        [Theory]
        [InlineData("", 1, 0, "Tên nguyên liệu")]
        [InlineData(null, 1, 0, "Tên nguyên liệu")]
        [InlineData("Đường", -5, 0, "âm")]
        [InlineData("Đường", 1, -1, "âm")]
        public void AddIngredient_RejectsBadInput(string? name, int stock, int minimum, string message) {
            var error = Run($"thêm nguyên liệu tên='{name}', tồn={stock}, tối thiểu={minimum}", $"lỗi chứa \"{message}\"",
                () => stockService.AddIngredient(name!, "NCC", "kg", stock, minimum));
            Assert.IsType<ArgumentException>(error);
            Assert.Contains(message, error!.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void RegisteringStaff_WithoutAFullName_IsRejectedReadably(string? fullName) {
            var cashier = Run($"thu ngân họ tên='{fullName}'", "\"Họ tên không được để trống.\"",
                () => staffService.RegisterCashier(fullName!, "noname1", "Abc@12345"));
            var other = Run($"pha chế họ tên='{fullName}'", "\"Họ tên không được để trống.\"",
                () => staffService.RegisterBarista(fullName!, "noname2", "Abc@12345"));
            Assert.Contains("Họ tên", Assert.IsType<ArgumentException>(cashier).Message);
            Assert.Contains("Họ tên", Assert.IsType<ArgumentException>(other).Message);
        }

        // ───────── Giỏ hàng của người khác ─────────

        [Fact]
        public void RequireOwnOrder_RejectsAnotherCashier_AndAllowsTheOwner() {
            Order o = Draft(cashierA, table1);
            var other = Run("thu ngân B mở quyền sửa giỏ của A", "bị từ chối",
                () => orderService.RequireOwnOrder(cashierB.GetStaffID(), o.GetOrderID()));
            var owner = Run("thu ngân A sửa giỏ của chính mình", "cho phép",
                () => orderService.RequireOwnOrder(cashierA.GetStaffID(), o.GetOrderID()));
            Assert.IsType<InvalidOperationException>(other);
            Assert.Null(owner);
        }

        // ───────── Công thức sai không để lại món dở dang ─────────

        [Fact]
        public void AddProduct_WithAnUnknownIngredientInTheRecipe_AddsNothing() {
            int before = productRepo.GetAll().Count;
            var drink = new Drink("Món lỗi", 1000m, "", "M", "Đá vừa", "Ngọt vừa");
            var error = Run("thêm món có công thức trỏ nguyên liệu 999999", "báo lỗi, số món không đổi",
                () => stockService.AddProduct(manager.GetStaffID(), drink, new() { (999999, 1m, "kg") }));
            output.WriteLine($"Số món trước {before}, sau {productRepo.GetAll().Count}");
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(before, productRepo.GetAll().Count);
        }

        [Fact]
        public void UpdateProduct_WithAnUnknownIngredientInTheRecipe_ChangesNothing() {
            var error = Run("sửa giá thành 1 kèm công thức trỏ nguyên liệu 999999", "báo lỗi, giá và công thức giữ nguyên",
                () => stockService.UpdateProduct(coffee.GetProductID(), "Cà phê đen", 1m, "", new() { (999999, 1m, "kg") }));
            context.ChangeTracker.Clear();
            var saved = productRepo.GetById(coffee.GetProductID());
            output.WriteLine($"Giá {saved.GetPrice()}, số dòng công thức {stockService.GetRecipe(coffee.GetProductID()).Count}");
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(20000m, saved.GetPrice());
            Assert.Single(stockService.GetRecipe(coffee.GetProductID()));
        }

        // ───────── Tài khoản bị khóa mất quyền ngay ─────────

        [Fact]
        public void IsStillActive_IsFalse_AsSoonAsTheAccountIsLocked() {
            bool before = authService.IsStillActive(cashierA.GetStaffID());
            staffService.LockStaff(cashierA.GetStaffID(), manager.GetStaffID());
            bool locked = authService.IsStillActive(cashierA.GetStaffID());
            bool missing = authService.IsStillActive(999999);
            Print("thu ngân A: trước khi khóa, sau khi khóa; và mã không tồn tại", "True, False, False", $"{before}, {locked}, {missing}");
            Assert.True(before);
            Assert.False(locked);
            Assert.False(missing);
        }

        // ───────── Kết ca: gửi lại cùng một biểu mẫu chỉ tính một lần ─────────

        [Fact]
        public void CashOut_SubmittedTwiceFromTheSameScreen_CreatesOneReport() {
            Order o = Draft(cashierA, table1);
            orderService.ProcessPayment(cashierA.GetStaffID(), o.GetOrderID(), 100000m);
            orderService.StartPreparing(barista.GetStaffID(), o.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), o.GetOrderID());
            long seen = reportService.GetLastReportId(cashierA.GetStaffID());

            reportService.GenerateShiftReport(cashierA.GetStaffID(), 20000m, "", seen);
            var again = Run("bấm kết ca lần 2 từ cùng màn hình", "bị từ chối, chỉ có 1 phiếu",
                () => reportService.GenerateShiftReport(cashierA.GetStaffID(), 20000m, "bấm đúp", seen));
            output.WriteLine($"Số phiếu: {reportService.GetAllShiftReports().Count}");
            Assert.IsType<InvalidOperationException>(again);
            Assert.Single(reportService.GetAllShiftReports());

            Thread.Sleep(3);
            var next = Run("mở lại màn hình rồi kết ca mới (0 đồng)", "cho phép",
                () => reportService.GenerateShiftReport(cashierA.GetStaffID(), 0m, "", reportService.GetLastReportId(cashierA.GetStaffID())));
            Assert.Null(next);
        }

        // ───────── Tìm theo mã đơn ─────────

        [Fact]
        public void SearchingByHashCode_MatchesOnlyTheOrderNumber_NotTableNames() {
            Order first = Draft(cashierA, table2);   // đơn đầu tiên, ngồi "Bàn 2"
            orderService.ProcessPayment(cashierA.GetStaffID(), first.GetOrderID(), 100000m);
            Order second = Draft(cashierA, table1);  // đơn thứ hai, ngồi "Bàn 1"
            orderService.ProcessPayment(cashierA.GetStaffID(), second.GetOrderID(), 100000m);

            string query = "#" + second.GetOrderID();
            var found = orderService.SearchOrders(cashierA.GetStaffID(), query, 1).Items.Select(o => o.GetOrderID()).ToList();
            Print($"đơn #{first.GetOrderID()} ở Bàn 2, đơn #{second.GetOrderID()} ở Bàn 1; tìm '{query}'",
                $"chỉ đơn #{second.GetOrderID()}", string.Join(", ", found.Select(i => "#" + i)));
            Assert.Equal(new[] { second.GetOrderID() }, found);
        }

        // Ai biết tên đăng nhập cũng tự đặt lại được mật khẩu (kể cả admin) nên trang "Quên mật khẩu" công khai
        // đã bỏ. Người quên mật khẩu nhờ Quản lý đặt lại ở trang Nhân sự.
        [Fact]
        public void TheAccountController_OffersNoWayToChangeAPassword() {
            var actions = typeof(CoffeeShopWeb.Controllers.AccountController)
                .GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                            | System.Reflection.BindingFlags.DeclaredOnly)
                .Select(m => m.Name).Distinct().OrderBy(n => n).ToArray();

            Print("các hành động không cần đăng nhập của AccountController", "Login, Logout", string.Join(", ", actions));
            Assert.Equal(new[] { "Login", "Logout" }, actions);
        }
    }
}
