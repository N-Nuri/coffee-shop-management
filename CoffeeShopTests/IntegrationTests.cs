using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // End-to-end test exercising Model -> DAL -> BLL together against a real
    // (in-memory) SQLite database, proving the architecture actually works.
    public class IntegrationTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly IStaffRepository staffRepo;
        private readonly IProductRepository productRepo;
        private readonly IOrderRepository orderRepo;
        private readonly IIngredientRepository ingredientRepo;
        private readonly IGoodsRepository goodsRepo;
        private readonly IShiftReportRepository shiftReportRepo;
        private readonly INotificationRepository notificationRepo;
        private readonly IProductIngredientRepository productIngredientRepo;
        private readonly ITableRepository tableRepo;
        private readonly IPricingSettingsRepository pricingSettingsRepo;
        private Table defaultTable = null!;

        public IntegrationTests() {
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<CoffeeShopDbContext>()
                .UseSqlite(connection)
                .Options;

            context = new CoffeeShopDbContext(options);
            context.Database.EnsureCreated();

            staffRepo = new StaffRepository(context);
            productRepo = new ProductRepository(context);
            orderRepo = new OrderRepository(context);
            ingredientRepo = new IngredientRepository(context);
            goodsRepo = new GoodsRepository(context);
            shiftReportRepo = new ShiftReportRepository(context);
            notificationRepo = new NotificationRepository(context);
            productIngredientRepo = new ProductIngredientRepository(context);
            tableRepo = new TableRepository(context);
            pricingSettingsRepo = new PricingSettingsRepository(context);

            // Bàn mặc định dùng chung cho mọi test hiện có trong file này — các test này kiểm
            // tra luồng nghiệp vụ gốc (không phải luồng định giá), nên chỉ cần 1 Bàn hợp lệ để
            // CreateOrder() không bị chặn bởi ràng buộc "phải chọn bàn".
            var areaRepo = new AreaRepository(context);
            var area = new Area("Khu vực mặc định", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            defaultTable = new Table("Bàn mặc định", area);
            tableRepo.Add(defaultTable);
            tableRepo.SaveChanges();
        }

        public void Dispose() {
            context.Dispose();
            connection.Dispose();
        }

        [Fact]
        public void FullFlow_RegisterStaff_CreateOrder_ProcessPayment_GenerateShiftReport() {
            var staffService = new StaffService(staffRepo);
            var authService = new AuthService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);
            var reportService = new ReportService(staffRepo, orderRepo, shiftReportRepo, productIngredientRepo);

            // 1. Manager đăng ký tài khoản Cashier + Barista (Use Case Manage Staff)
            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");
            Barista barista = staffService.RegisterBarista("Le Van C", "barista01", "Barista@123");

            // 2. Đăng nhập (Use Case Login)
            Staff loggedIn = authService.Login("cashier01", "Cashier@123");
            Assert.Equal(cashier.GetStaffID(), loggedIn.GetStaffID());

            // 3. Manager thêm sản phẩm vào thực đơn (Use Case Manage Menu)
            var drink = new Drink("Cà phê sữa", 25000m, "ca-phe-sua.png", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // 4. Cashier tạo đơn hàng và thêm món (Use Case Manage Order)
            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 2, "Ít đá");

            decimal total = orderRepo.GetById(order.GetOrderID()).CalculateTotalAmount();
            Assert.Equal(50000m, total);

            // 5. Thanh toán (Use Case Manage Order - ProcessPayment)
            decimal change = orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 100000m);
            Assert.Equal(50000m, change);

            // 6. Barista xử lý đơn hàng (Use Case Process Order)
            orderService.StartPreparing(barista.GetStaffID(), order.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), order.GetOrderID());

            Order finalOrder = orderRepo.GetById(order.GetOrderID());
            Assert.Equal(OrderStatus.Done, finalOrder.GetStatus());

            // 7. Cashier kết ca (Use Case Cash Out Report)
            ShiftReport report = reportService.GenerateShiftReport(cashier.GetStaffID(), 50000m, "Khớp két");
            Assert.Equal(0m, report.GetDifference());
        }

        [Fact]
        public void UndoComplete_WithinWindow_RevertsToPreparing() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");
            Barista barista = staffService.RegisterBarista("Le Van C", "barista01", "Barista@123");

            var drink = new Drink("Trà sữa", 30000m, "tra-sua.png", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 30000m);

            orderService.StartPreparing(barista.GetStaffID(), order.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), order.GetOrderID());
            Assert.Equal(OrderStatus.Done, orderRepo.GetById(order.GetOrderID()).GetStatus());

            orderService.UndoComplete(barista.GetStaffID(), order.GetOrderID());
            Assert.Equal(OrderStatus.Preparing, orderRepo.GetById(order.GetOrderID()).GetStatus());
        }

        [Fact]
        public void EmergencyTempLock_IsBlocked_WhenManagerHasDiscontinuedProduct() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Barista barista = staffService.RegisterBarista("Le Van C", "barista01", "Barista@123");

            var drink = new Drink("Cà phê đen", 20000m, "ca-phe-den.png", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Manager ngừng kinh doanh món này (vĩnh viễn)
            stockService.ToggleProductAvailability(drink.GetProductID());
            Assert.False(productRepo.GetById(drink.GetProductID()).IsAvailable());

            // Barista không được phép khóa/mở khóa tạm món đã bị Manager ngừng kinh doanh
            Assert.Throws<InvalidOperationException>(() =>
                orderService.LockMenuItem(barista.GetStaffID(), drink.GetProductID()));
        }

        [Fact]
        public void CancelOrder_OnlyAllowed_WhileWaiting() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");
            Barista barista = staffService.RegisterBarista("Le Van C", "barista01", "Barista@123");

            var drink = new Drink("Cacao", 28000m, "cacao.png", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 30000m);
            orderService.StartPreparing(barista.GetStaffID(), order.GetOrderID());

            // Đơn đã chuyển sang Preparing thì Cashier không còn được hủy nữa
            Assert.Throws<InvalidOperationException>(() =>
                orderService.CancelOrder(cashier.GetStaffID(), order.GetOrderID(), "Khách đổi ý"));
        }

        [Fact]
        public void StockFlow_ReceiveGoods_IncreasesStock_IssueGoods_DecreasesStock() {
            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            var ingredient = new Ingredient("Cà phê hạt", "ABC Coffee Supplier", "kg", 10m, 5m);
            ingredientRepo.Add(ingredient);
            ingredientRepo.SaveChanges();

            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            stockService.ReceiveGoods(manager.GetStaffID(), ingredient.GetIngredientID(), 20m, 150000m, "ABC Coffee Supplier");
            Assert.Equal(30m, ingredientRepo.GetById(ingredient.GetIngredientID()).GetCurrentStock());

            stockService.IssueGoods(manager.GetStaffID(), ingredient.GetIngredientID(), 5m, Reason.EXPIRED);
            Assert.Equal(25m, ingredientRepo.GetById(ingredient.GetIngredientID()).GetCurrentStock());
        }

        [Fact]
        public void Login_WithWrongPassword_ThrowsException() {
            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            var authService = new AuthService(staffRepo);

            Assert.Throws<InvalidOperationException>(() =>
                authService.Login("manager01", "WrongPassword"));
        }

        [Fact]
        public void ProcessPayment_DeductsStock_AccordingToRecipe() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var ingredient = new Ingredient("Cà phê hạt", "ABC Coffee Supplier", "kg", 10m, 2m);
            ingredientRepo.Add(ingredient);
            ingredientRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "ca-phe-den.png", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Công thức: 1 ly Cà phê đen cần 0.05kg cà phê hạt
            stockService.SetRecipe(drink.GetProductID(), new List<(long, decimal, string)> {
                (ingredient.GetIngredientID(), 0.05m, "kg")
            });

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 3, ""); // 3 ly => cần 0.15kg
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 100000m);

            Assert.Equal(9.85m, ingredientRepo.GetById(ingredient.GetIngredientID()).GetCurrentStock());
        }

        [Fact]
        public void ProcessPayment_Blocked_WhenIngredientStockInsufficient() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var ingredient = new Ingredient("Trân châu", "Gia Lai Food", "kg", 1m, 0.5m);
            ingredientRepo.Add(ingredient);
            ingredientRepo.SaveChanges();

            var drink = new Drink("Trà sữa trân châu", 35000m, "tra-sua.png", "M", "Ít đá", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Công thức: 1 ly cần 0.5kg trân châu => 3 ly cần 1.5kg, nhưng kho chỉ còn 1kg
            stockService.SetRecipe(drink.GetProductID(), new List<(long, decimal, string)> {
                (ingredient.GetIngredientID(), 0.5m, "kg")
            });

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 3, "");

            Assert.Throws<InvalidOperationException>(() =>
                orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 200000m));

            // Tồn kho không bị trừ khi thanh toán bị chặn
            Assert.Equal(1m, ingredientRepo.GetById(ingredient.GetIngredientID()).GetCurrentStock());
        }

        [Fact]
        public void GenerateShiftReport_DoesNotDoubleCount_OrdersAlreadyClosedInPreviousShift() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);
            var reportService = new ReportService(staffRepo, orderRepo, shiftReportRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");
            Barista barista = staffService.RegisterBarista("Le Van C", "barista01", "Barista@123");

            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);
            var drink = new Drink("Nước suối", 10000m, "nuoc-suoi.png", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 10000m);
            orderService.StartPreparing(barista.GetStaffID(), order.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), order.GetOrderID());

            // Kết ca lần 1: phải tính đúng 10,000đ của đơn vừa tạo
            ShiftReport firstReport = reportService.GenerateShiftReport(cashier.GetStaffID(), 10000m, "");
            Assert.Equal(10000m, firstReport.GetSystemCash());

            // Kết ca lần 2 NGAY SAU ĐÓ mà không có đơn mới nào: KHÔNG được tính lại đơn cũ
            ShiftReport secondReport = reportService.GenerateShiftReport(cashier.GetStaffID(), 0m, "");
            Assert.Equal(0m, secondReport.GetSystemCash());
        }

        [Fact]
        public void DiscardDraft_RemovesOrder_AndIsNoLongerRetrievable() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, productIngredientRepo, tableRepo, pricingSettingsRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            long orderId = order.GetOrderID();

            orderService.DiscardDraft(cashier.GetStaffID(), orderId);

            Assert.Null(orderRepo.GetById(orderId));
        }

        [Fact]
        public void RegisterCashier_WithDuplicateUserName_ThrowsException() {
            var staffService = new StaffService(staffRepo);
            staffService.RegisterCashier("Nguyen Van A", "cashier01", "Password@123");

            Assert.Throws<InvalidOperationException>(() =>
                staffService.RegisterCashier("Tran Thi B", "cashier01", "Password@456"));
        }

        // Bấm "Thêm vào đơn" nhiều lần riêng biệt cho CÙNG 1 món (mỗi lần 1 ghi chú khác nhau)
        // phải gộp vào ĐÚNG 1 dòng OrderItem, cộng dồn số lượng, không tách thành nhiều dòng.
        [Fact]
        public void AddItem_SameProductAddedTwiceSeparately_MergesIntoSingleLineWithPerCupNotes() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var drink = new Drink("Nước cam", 30000m, "cam-tuoi.png", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());

            // Bấm "Thêm vào đơn" 2 lần riêng biệt cho cùng món Nước cam, ghi chú khác nhau
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "ít đá");

            Order reloaded = orderRepo.GetById(order.GetOrderID());
            Assert.Single(reloaded.GetItems()); // chỉ 1 dòng, không tách 2
            OrderItem line = reloaded.GetItems()[0];
            Assert.Equal(2, line.GetQuantity());
            Assert.Contains("Ly 1: (không ghi chú)", line.GetSpecialNote());
            Assert.Contains("Ly 2: ít đá", line.GetSpecialNote());
            Assert.Equal(60000m, line.CalculateItemPrice());
        }

        // Hồi quy: PreviewShiftSummary() phải đếm đúng "Số hóa đơn đã hủy" — trước đây
        // GetCurrentShiftOrders() lọc theo IsRealOrder() (chỉ Waiting/Preparing/Done), vô tình
        // loại bỏ luôn đơn Cancelled ngay từ đầu nên CancelledInvoices luôn ra 0 dù đã hủy đơn thật.
        [Fact]
        public void PreviewShiftSummary_CountsCancelledInvoices_NotJustZero() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo, goodsRepo, notificationRepo, productIngredientRepo);
            var reportService = new ReportService(staffRepo, orderRepo, shiftReportRepo, productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var drink = new Drink("Cà phê đen", 20000m, "ca-phe-den.png", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Đơn 1: thanh toán bình thường
            Order order1 = orderService.CreateOrder(cashier.GetStaffID(), defaultTable.GetTableID());
            orderService.AddItem(order1.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order1.GetOrderID(), 50000m);

            // Đơn 2: thanh toán rồi HỦY (Soft Delete) trước khi Barista xử lý — dùng bàn KHÁC
            // đơn 1, vì đơn 1 vẫn đang "Waiting" nên tạo đơn mới trên CÙNG bàn sẽ tự mở lại đơn 1
            // (đúng theo quy tắc chặn tạo trùng đơn/bàn), không tạo được đơn 2 thật sự.
            var table2 = new Table("Bàn phụ (test)", defaultTable.GetArea());
            tableRepo.Add(table2);
            tableRepo.SaveChanges();
            Order order2 = orderService.CreateOrder(cashier.GetStaffID(), table2.GetTableID());
            orderService.AddItem(order2.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order2.GetOrderID(), 50000m);
            orderService.CancelOrder(cashier.GetStaffID(), order2.GetOrderID(), "Khách đổi ý");

            ShiftSummary summary = reportService.PreviewShiftSummary(cashier.GetStaffID());

            Assert.Equal(1, summary.TotalInvoices);       // chỉ đơn 1 tính vào doanh thu
            Assert.Equal(1, summary.CancelledInvoices);   // đơn 2 phải được đếm là đã hủy
            Assert.Equal(20000m, summary.SystemCash);     // doanh thu không tính đơn đã hủy
        }
    }
}
