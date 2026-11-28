using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // Test riêng cho tính năng Định giá theo Khu vực & Giờ nhạc sống cuối tuần
    // (tách khỏi IntegrationTests.cs để file đó không phình to quá mức).
    public class PricingTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly IStaffRepository staffRepo;
        private readonly IProductRepository productRepo;
        private readonly IOrderRepository orderRepo;
        private readonly IIngredientRepository ingredientRepo;
        private readonly IProductIngredientRepository productIngredientRepo;
        private readonly IAreaRepository areaRepo;
        private readonly ITableRepository tableRepo;
        private readonly IPricingSettingsRepository pricingSettingsRepo;

        public PricingTests() {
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
            productIngredientRepo = new ProductIngredientRepository(context);
            areaRepo = new AreaRepository(context);
            tableRepo = new TableRepository(context);
            pricingSettingsRepo = new PricingSettingsRepository(context);
        }

        public void Dispose() {
            context.Dispose();
            connection.Dispose();
        }

        [Fact]
        public void AreaRepository_AddAndGetById_RoundTrips() {
            var area = new Area("Sân vườn", 5000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();

            Area fetched = areaRepo.GetById(area.GetAreaID());
            Assert.Equal("Sân vườn", fetched.GetName());
            Assert.Equal(5000m, fetched.GetZoneSurcharge());
        }

        [Fact]
        public void Area_UpdateInfo_RejectsNegativeSurcharge() {
            var area = new Area("Phòng lạnh", 10000m);
            Assert.Throws<ArgumentException>(() => area.UpdateInfo("Phòng lạnh", -1000m));
        }

        // Hồi quy: trước đây constructor Product không kiểm tra giá nên thêm món giá âm vẫn được lưu
        // (chỉ UpdateInfo mới kiểm tra).
        [Fact]
        public void NewProduct_RejectsNegativePrice_AndEmptyName() {
            Assert.Throws<ArgumentException>(() => new Drink("Nước thử", -1m, "", "M", "Đá vừa", "Ngọt vừa"));
            Assert.Throws<ArgumentException>(() => new Food("Món thử", -5000m, "", SpicyLevels.MILD, ""));
            Assert.Throws<ArgumentException>(() => new Drink("  ", 10000m, "", "M", "Đá vừa", "Ngọt vừa"));
            var free = new Drink("Nước miễn phí", 0m, "", "M", "Đá vừa", "Ngọt vừa"); // giá 0 vẫn hợp lệ
            Assert.Equal(0m, free.GetPrice());
        }

        [Fact]
        public void TableRepository_AddAndGetById_IncludesArea() {
            var area = new Area("Phòng lạnh", 8000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();

            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            Table fetched = tableRepo.GetById(table.GetTableID());
            Assert.Equal("Bàn 1", fetched.GetName());
            Assert.Equal(8000m, fetched.GetArea().GetZoneSurcharge());
        }

        [Fact]
        public void PricingSettingsRepository_Get_CreatesDefaultRow_WhenNoneExists() {
            PricingSettings settings = pricingSettingsRepo.Get();
            Assert.Equal(0m, settings.GetLiveMusicSurcharge());

            // Gọi lại lần 2 phải trả về CÙNG 1 dòng (singleton), không tạo thêm dòng mới
            PricingSettings settingsAgain = pricingSettingsRepo.Get();
            Assert.Equal(settings.GetId(), settingsAgain.GetId());
        }

        [Fact]
        public void PricingSettings_UpdateLiveMusicSurcharge_PersistsNewValue() {
            PricingSettings settings = pricingSettingsRepo.Get();
            settings.UpdateLiveMusicSurcharge(15000m, true);
            pricingSettingsRepo.Update(settings);
            pricingSettingsRepo.SaveChanges();

            PricingSettings reloaded = pricingSettingsRepo.Get();
            Assert.Equal(15000m, reloaded.GetLiveMusicSurcharge());
        }

        [Fact]
        public void PricingSettings_WhenDisabled_EffectiveSurchargeIsZero() {
            PricingSettings settings = pricingSettingsRepo.Get();
            settings.UpdateLiveMusicSurcharge(15000m, false);
            Assert.Equal(0m, settings.GetEffectiveLiveMusicSurcharge());
            Assert.Equal(15000m, settings.GetLiveMusicSurcharge()); // số tiền vẫn được nhớ, chỉ tạm không áp dụng

            settings.UpdateLiveMusicSurcharge(15000m, true);
            Assert.Equal(15000m, settings.GetEffectiveLiveMusicSurcharge());
        }

        // ── Boundary tests cho IsLiveMusicTime — không phụ thuộc DB, dùng ngày trong tuần
        // hiện tại để tránh hard-code 1 ngày cụ thể (tránh test "hết hạn" theo lịch). ──

        private static DateTime NextDayOfWeek(DayOfWeek day) {
            DateTime d = DateTime.Today;
            while (d.DayOfWeek != day) d = d.AddDays(1);
            return d;
        }

        [Fact]
        public void IsLiveMusicTime_SaturdayAt19h00_ReturnsTrue() {
            DateTime t = NextDayOfWeek(DayOfWeek.Saturday).AddHours(19);
            Assert.True(Order.IsLiveMusicTime(t));
        }

        [Fact]
        public void IsLiveMusicTime_SaturdayAt18h59_ReturnsFalse() {
            DateTime t = NextDayOfWeek(DayOfWeek.Saturday).AddHours(18).AddMinutes(59);
            Assert.False(Order.IsLiveMusicTime(t));
        }

        [Fact]
        public void IsLiveMusicTime_SundayAt21h59_ReturnsTrue() {
            DateTime t = NextDayOfWeek(DayOfWeek.Sunday).AddHours(21).AddMinutes(59);
            Assert.True(Order.IsLiveMusicTime(t));
        }

        [Fact]
        public void IsLiveMusicTime_SundayAt22h00_ReturnsFalse() {
            DateTime t = NextDayOfWeek(DayOfWeek.Sunday).AddHours(22);
            Assert.False(Order.IsLiveMusicTime(t));
        }

        [Fact]
        public void IsLiveMusicTime_FridayAt21h00_ReturnsFalse() {
            DateTime t = NextDayOfWeek(DayOfWeek.Friday).AddHours(21);
            Assert.False(Order.IsLiveMusicTime(t));
        }

        [Fact]
        public void ConfirmPayment_Throws_WhenTableNotAssigned() {
            var cashier = new Cashier(1, "Tran Thi B", "cashier01", "Cashier@123");
            var order = new Order(cashier);
            // Không AssignTable() — cố tình bỏ qua bước bắt buộc. Không cần thêm OrderItem vì
            // ConfirmPayment() kiểm tra "chưa gán bàn" TRƯỚC khi kiểm tra giỏ hàng rỗng.
            Assert.Throws<InvalidOperationException>(() => order.ConfirmPayment(0m));
        }

        [Fact]
        public void ProcessPayment_AddsZoneSurcharge_ButNoLiveMusic_WhenSettingIsZero() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Phòng lạnh", 10000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // PricingSettings mặc định LiveMusicSurcharge = 0 (chưa cấu hình) — thành phần nhạc
            // sống LUÔN = 0 dù giờ hiện tại có rơi vào khung nhạc sống hay không, nên test này
            // hoàn toàn không phụ thuộc thời điểm chạy test.
            pricingSettingsRepo.Get();

            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 100000m);

            Order confirmed = orderRepo.GetById(order.GetOrderID());
            Assert.Equal(30000m, confirmed.CalculateTotalAmount()); // 20000 (món) + 10000 (khu vực)
        }

        [Fact]
        public void ProcessPayment_SnapshotsSurcharges_MatchingOrderCreatedAt() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 5000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn Sân vườn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var settings = pricingSettingsRepo.Get();
            settings.UpdateLiveMusicSurcharge(15000m, true);
            pricingSettingsRepo.Update(settings);
            pricingSettingsRepo.SaveChanges();

            var drink = new Drink("Trà sữa", 20000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 100000m);

            Order confirmed = orderRepo.GetById(order.GetOrderID());
            // Tự tính kỳ vọng bằng đúng quy tắc IsLiveMusicTime tại createdAt THẬT của đơn — không
            // hard-code true/false để test không bị flaky tùy theo thời điểm chạy CI.
            decimal expectedLiveMusic = Order.IsLiveMusicTime(confirmed.GetCreatedAt()) ? 15000m : 0m;
            decimal expectedTotal = 20000m + 5000m + expectedLiveMusic;
            Assert.Equal(expectedTotal, confirmed.CalculateTotalAmount());
        }

        // Khi Manager TẮT phụ thu giờ nhạc sống, tổng tiền không được cộng khoản này dù đơn có
        // rơi đúng khung giờ Thứ 7/CN 19h-22h hay không — test này không phụ thuộc thời điểm
        // chạy CI vì kỳ vọng luôn là "không cộng" trong MỌI trường hợp khi đã tắt.
        [Fact]
        public void ProcessPayment_NoLiveMusicSurcharge_WhenManagerDisablesIt() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 5000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn Sân vườn 2", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            // Có cấu hình số tiền phụ thu (15000) nhưng TẮT — hiệu lực phải luôn = 0.
            var settings = pricingSettingsRepo.Get();
            settings.UpdateLiveMusicSurcharge(15000m, false);
            pricingSettingsRepo.Update(settings);
            pricingSettingsRepo.SaveChanges();

            var drink = new Drink("Cacao", 20000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(order.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order.GetOrderID(), 100000m);

            Order confirmed = orderRepo.GetById(order.GetOrderID());
            Assert.Equal(25000m, confirmed.CalculateTotalAmount()); // 20000 (món) + 5000 (khu vực), KHÔNG có phần nhạc sống
        }

        [Fact]
        public void PricingService_AddArea_ThenAddTable_LinksCorrectly() {
            var pricingService = new PricingService(areaRepo, tableRepo, pricingSettingsRepo);

            Area area = pricingService.AddArea("Sân vườn", 5000m);
            Table table = pricingService.AddTable("Bàn 1", area.GetAreaID());

            Assert.Equal(area.GetAreaID(), table.GetArea().GetAreaID());
            Assert.Single(pricingService.ListAreas());
            Assert.Single(pricingService.ListTables());
        }

        [Fact]
        public void PricingService_UpdateArea_ChangesSurchargeForExistingTables() {
            var pricingService = new PricingService(areaRepo, tableRepo, pricingSettingsRepo);
            Area area = pricingService.AddArea("Phòng lạnh", 5000m);
            Table table = pricingService.AddTable("Bàn 2", area.GetAreaID());

            pricingService.UpdateArea(area.GetAreaID(), "Phòng lạnh VIP", 20000m);

            Table reloaded = tableRepo.GetById(table.GetTableID());
            Assert.Equal(20000m, reloaded.GetArea().GetZoneSurcharge());
        }

        [Fact]
        public void PricingService_UpdateLiveMusicSurcharge_PersistsThroughService() {
            var pricingService = new PricingService(areaRepo, tableRepo, pricingSettingsRepo);
            pricingService.UpdateLiveMusicSurcharge(25000m, true);
            Assert.Equal(25000m, pricingService.GetLiveMusicSurcharge());
            Assert.True(pricingService.IsLiveMusicEnabled());
        }

        // Hồi quy: trong thực tế Web app, mỗi HTTP request dùng một DbContext MỚI (scoped) —
        // nếu OrderRepository không Include("table.area"), Order tải lại ở request sau sẽ có
        // GetTable() == null dù đã AssignTable() ở request tạo đơn, khiến phụ thu khu vực biến
        // mất khỏi PreviewTotalAmount/CalculateTotalAmount. Test này dựng lại đúng kịch bản đó
        // bằng cách mở một DbContext THỨ HAI trên CÙNG kết nối Sqlite in-memory.
        [Fact]
        public void Order_ReloadedFromFreshDbContext_StillHasTableAndZoneSurcharge() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Phòng lạnh", 10000m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 3", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());

            // Mở DbContext MỚI trên cùng connection Sqlite in-memory, mô phỏng request kế tiếp.
            var freshOptions = new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options;
            using var freshContext = new CoffeeShopDbContext(freshOptions);
            var freshOrderRepo = new OrderRepository(freshContext);

            Order reloaded = freshOrderRepo.GetById(order.GetOrderID());
            Assert.NotNull(reloaded.GetTable());
            Assert.Equal(10000m, reloaded.GetTable().GetArea().GetZoneSurcharge());
            Assert.Equal(10000m, reloaded.PreviewTotalAmount(0m)); // chưa có món nào, chỉ có phụ thu khu vực
        }

        [Fact]
        public void CreateOrder_SameCashier_ReopensExistingActiveOrder_OnSameTable() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Đơn đầu ĐÃ THANH TOÁN (Waiting) -> bàn đang "có người".
            Order first = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(first.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), first.GetOrderID(), 50000m);

            // Cùng Cashier chọn lại đúng bàn đó -> phải mở lại đúng đơn đang hoạt động này,
            // không tạo đơn mới đè lên (đây chính là lỗi người dùng báo cáo).
            Order second = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            Assert.Equal(first.GetOrderID(), second.GetOrderID());
        }

        // Hồi quy: trước đây hai giỏ nháp mở cùng lúc trên 1 bàn đều thanh toán được, làm bàn có
        // 2 đơn hoạt động (CreateOrder chỉ chặn khi bàn ĐÃ có đơn Waiting/Preparing).
        [Fact]
        public void ProcessPayment_Throws_WhenAnotherOrderAlreadyActiveOnSameTable() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashierA = staffService.RegisterCashier("Tran Thi B", "cashierA", "Cashier@123");
            Cashier cashierB = staffService.RegisterCashier("Le Van C", "cashierB", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Cả hai thu ngân mở giỏ nháp trên cùng bàn khi bàn còn trống
            Order orderA = orderService.CreateOrder(cashierA.GetStaffID(), table.GetTableID());
            Order orderB = orderService.CreateOrder(cashierB.GetStaffID(), table.GetTableID());
            orderService.AddItem(orderA.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.AddItem(orderB.GetOrderID(), drink.GetProductID(), 1, "");

            orderService.ProcessPayment(cashierA.GetStaffID(), orderA.GetOrderID(), 50000m);

            // B thanh toán sau khi A đã xong -> phải bị chặn, đơn B vẫn là Draft
            var ex = Assert.Throws<InvalidOperationException>(() =>
                orderService.ProcessPayment(cashierB.GetStaffID(), orderB.GetOrderID(), 50000m));
            Assert.Contains("đang có đơn hàng khác", ex.Message);
            Assert.Equal(OrderStatus.Draft, orderRepo.GetById(orderB.GetOrderID()).GetStatus());

            // Thanh toán lại chính đơn đã active của A không bị chặn nhầm bởi chính nó
            Assert.Single(orderRepo.GetActiveOrders());
        }

        // Hồi quy: trước đây RemoveItem chỉ gỡ dòng món khỏi giỏ (EF đặt OrderID = NULL) mà không xóa
        // hàng trong bảng OrderItems, để lại dòng món "mồ côi" không thuộc đơn nào.
        [Fact]
        public void RemoveItem_DeletesTheOrderItemRow_NoOrphanLeftBehind() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var cafe = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            var tea = new Drink("Trà sữa", 30000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), cafe);
            stockService.AddProduct(manager.GetStaffID(), tea);

            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(order.GetOrderID(), cafe.GetProductID(), 1, "");
            orderService.AddItem(order.GetOrderID(), tea.GetProductID(), 1, "");
            Assert.Equal(2, context.OrderItems.Count());

            long cafeLineId = orderRepo.GetById(order.GetOrderID()).GetItems()
                .First(i => i.GetProduct().GetProductID() == cafe.GetProductID()).GetOrderItemID();
            orderService.RemoveItem(order.GetOrderID(), cafeLineId);

            // Hàng trong database phải thật sự biến mất, không còn dòng nào có OrderID = NULL
            Assert.Equal(1, context.OrderItems.Count());
            Assert.Equal(0, context.OrderItems.Count(i => EF.Property<long?>(i, "OrderID") == null));
            Assert.Single(orderRepo.GetById(order.GetOrderID()).GetItems());
        }

        // Hồi quy: trước đây tạo tài khoản mới không kiểm tra độ dài mật khẩu (chỉ ResetPassword mới kiểm tra).
        [Fact]
        public void RegisterStaff_RejectsPasswordShorterThan8Characters() {
            var staffService = new StaffService(staffRepo);
            Assert.Throws<ArgumentException>(() => staffService.RegisterCashier("Ngắn", "short_c", "123"));
            Assert.Throws<ArgumentException>(() => staffService.RegisterBarista("Ngắn", "short_b", "1234567"));
            Assert.Null(staffRepo.GetByUserName("short_c")); // không được lưu dở dang
            Assert.Null(staffRepo.GetByUserName("short_b"));
            Cashier ok = staffService.RegisterCashier("Đủ dài", "long_c", "12345678"); // đúng 8 ký tự vẫn hợp lệ
            Assert.True(ok.VerifyPassword("12345678"));
        }

        [Fact]
        public void CreateOrder_DifferentCashier_Throws_WhenTableHasActiveOrder() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();

            Cashier cashierA = staffService.RegisterCashier("Tran Thi B", "cashierA", "Cashier@123");
            Cashier cashierB = staffService.RegisterCashier("Le Van C", "cashierB", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Cashier A tạo đơn và THANH TOÁN (đơn chuyển sang Waiting -> "đang hoạt động")
            Order orderA = orderService.CreateOrder(cashierA.GetStaffID(), table.GetTableID());
            orderService.AddItem(orderA.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashierA.GetStaffID(), orderA.GetOrderID(), 50000m);

            // Cashier B chọn ĐÚNG bàn đó -> phải bị chặn, không được tạo đơn mới đè lên
            Assert.Throws<InvalidOperationException>(() =>
                orderService.CreateOrder(cashierB.GetStaffID(), table.GetTableID()));
        }

        [Fact]
        public void GetActiveOrders_OnlyIncludesWaitingAndPreparing_NotDraftDoneOrCancelled() {
            var staffService = new StaffService(staffRepo);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            var stockService = new StockService(staffRepo, productRepo, ingredientRepo,
                new GoodsRepository(context), new NotificationRepository(context), productIngredientRepo);

            var manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var occupiedTable = new Table("Bàn 1", area);
            var freeTable = new Table("Bàn 2", area);
            tableRepo.Add(occupiedTable);
            tableRepo.Add(freeTable);
            tableRepo.SaveChanges();

            var drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);

            // Bàn 1: có đơn Waiting -> phải tính là "đang phục vụ"
            Order order1 = orderService.CreateOrder(cashier.GetStaffID(), occupiedTable.GetTableID());
            orderService.AddItem(order1.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), order1.GetOrderID(), 50000m);

            // Bàn 2: tạo đơn rồi hủy giỏ hàng nháp ngay (Draft bị xóa) -> KHÔNG được tính là bận
            Order order2 = orderService.CreateOrder(cashier.GetStaffID(), freeTable.GetTableID());
            orderService.DiscardDraft(cashier.GetStaffID(), order2.GetOrderID());

            var occupiedTableIds = orderService.GetActiveOrders()
                .Select(o => o.GetTable().GetTableID())
                .ToHashSet();

            Assert.Contains(occupiedTable.GetTableID(), occupiedTableIds);
            Assert.DoesNotContain(freeTable.GetTableID(), occupiedTableIds);
        }

        // Hồi quy: giống lỗi thiếu Include("table.area") đã sửa trước đó — order tải lại từ một
        // DbContext MỚI (mô phỏng request kế tiếp trong app thật) phải vẫn đọc được GetCashier()
        // mà không NullReferenceException, để CreateOrder() so sánh đúng chủ sở hữu bàn.
        [Fact]
        public void Order_ReloadedFromFreshDbContext_StillHasCashier() {
            var staffService = new StaffService(staffRepo);
            Cashier cashier = staffService.RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            var table = new Table("Bàn 1", area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();

            var orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo,
                productIngredientRepo, tableRepo, pricingSettingsRepo);
            Order order = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());

            var freshOptions = new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options;
            using var freshContext = new CoffeeShopDbContext(freshOptions);
            var freshOrderRepo = new OrderRepository(freshContext);

            Order reloaded = freshOrderRepo.GetActiveOrderByTable(table.GetTableID());
            // Order còn Draft (chưa thanh toán) nên GetActiveOrderByTable trả null ở đây — test
            // này chỉ cần xác nhận GetById() (đường tải lại chung) không NRE khi đọc GetCashier().
            Order reloadedById = freshOrderRepo.GetById(order.GetOrderID());
            Assert.NotNull(reloadedById.GetCashier());
            Assert.Equal(cashier.GetStaffID(), reloadedById.GetCashier().GetStaffID());
        }
    }
}
