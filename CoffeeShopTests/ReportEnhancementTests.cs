using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // SRS 3.1.4 / 4.1.13: doanh thu theo ngày/tuần/tháng (biểu đồ), lọc theo nhân viên,
    // báo cáo nguyên liệu tiêu hao ước tính.
    public class ReportEnhancementTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly OrderRepository orderRepo;
        private readonly IngredientRepository ingredientRepo;
        private readonly OrderService orderService;
        private readonly StockService stockService;
        private readonly ReportService reportService;
        private readonly Manager manager;
        private readonly Cashier cashierA, cashierB;
        private readonly Barista barista;
        private readonly List<Table> tables = new();

        public ReportEnhancementTests() {
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();

            var staffRepo = new StaffRepository(context);
            orderRepo = new OrderRepository(context);
            var productRepo = new ProductRepository(context);
            ingredientRepo = new IngredientRepository(context);
            var recipeRepo = new ProductIngredientRepository(context);
            var tableRepo = new TableRepository(context);
            orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, recipeRepo, tableRepo, new PricingSettingsRepository(context));
            stockService = new StockService(staffRepo, productRepo, ingredientRepo, new GoodsRepository(context), new NotificationRepository(context), recipeRepo);
            reportService = new ReportService(staffRepo, orderRepo, new ShiftReportRepository(context), recipeRepo);

            manager = new Manager(1, "Quản lý", "admin", "Admin@123");
            staffRepo.Add(manager); staffRepo.SaveChanges();
            var staffService = new StaffService(staffRepo);
            cashierA = staffService.RegisterCashier("Thu ngân A", "cashierA", "Cashier@123");
            cashierB = staffService.RegisterCashier("Thu ngân B", "cashierB", "Cashier@123");
            barista = staffService.RegisterBarista("Pha chế", "barista01", "Barista@123");

            var area = new Area("Sân vườn", 0m);
            new AreaRepository(context).Add(area); context.SaveChanges();
            for (int i = 1; i <= 8; i++) { var t = new Table("Bàn " + i, area); tableRepo.Add(t); tables.Add(t); }
            tableRepo.SaveChanges();
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        private Drink Drink(string name, decimal price, params (Ingredient ing, decimal qty)[] recipe) {
            var d = new Drink(name, price, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), d);
            if (recipe.Length > 0)
                stockService.SetRecipe(d.GetProductID(), recipe.Select(r => (r.ing.GetIngredientID(), r.qty, "kg")).ToList());
            return d;
        }

        private Ingredient Ing(string name, decimal stock) {
            var i = new Ingredient(name, "NCC", "kg", stock, 1m);
            ingredientRepo.Add(i); ingredientRepo.SaveChanges();
            return i;
        }

        private Order Sell(Cashier by, Table table, Drink drink, int qty) {
            Order o = orderService.CreateOrder(by.GetStaffID(), table.GetTableID());
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), qty, "");
            orderService.ProcessPayment(by.GetStaffID(), o.GetOrderID(), 10_000_000m);
            return o;
        }

        // Đổi ngày tạo của một đơn trong database để dựng dữ liệu nhiều ngày
        private void Backdate(Order o, DateTime when) {
            context.Entry(orderRepo.GetById(o.GetOrderID())).Property("createdAt").CurrentValue = when;
            context.SaveChanges();
        }

        private static readonly DateTime Mon = new(2026, 11, 2);   // Thứ 2

        // ───────── Doanh thu theo ngày / tuần / tháng ─────────

        [Fact]
        public void RevenueSeries_ByDay_HasEveryDayInRange_IncludingZeroDays_AndSumsPerDay() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddHours(9));            // T2: 20.000
            Backdate(Sell(cashierA, tables[1], d, 2), Mon.AddHours(15));           // T2: 40.000
            Backdate(Sell(cashierA, tables[2], d, 1), Mon.AddDays(2).AddHours(8)); // T4: 20.000

            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon, Mon.AddDays(4).AddHours(23), "day");

            Assert.Equal(5, s.Count);                                  // T2..T6, kể cả ngày không có đơn
            Assert.Equal(new decimal[] { 60000m, 0m, 20000m, 0m, 0m }, s.Select(p => p.Revenue).ToArray());
            Assert.Equal(new[] { 2, 0, 1, 0, 0 }, s.Select(p => p.OrderCount).ToArray());
            Assert.Equal("02/11", s[0].Label);
        }

        [Fact]
        public void RevenueSeries_ByWeek_StartsOnMonday_AndGroupsSevenDays() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddDays(1));             // tuần 1 (T3)
            Backdate(Sell(cashierA, tables[1], d, 1), Mon.AddDays(6));             // tuần 1 (CN)
            Backdate(Sell(cashierA, tables[2], d, 3), Mon.AddDays(7));             // tuần 2 (T2)

            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon, Mon.AddDays(13).AddHours(23), "week");

            Assert.Equal(2, s.Count);
            Assert.Equal(40000m, s[0].Revenue);
            Assert.Equal(60000m, s[1].Revenue);
            Assert.Equal("02/11 - 08/11", s[0].Label);
            Assert.Equal(DayOfWeek.Monday, s[0].Start.DayOfWeek);
        }

        [Fact]
        public void RevenueSeries_ByWeek_RangeStartingMidWeek_AlignsFirstBucketToMonday() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddDays(3));             // Thứ 5
            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon.AddDays(3), Mon.AddDays(3).AddHours(23), "week");
            Assert.Single(s);
            Assert.Equal(Mon, s[0].Start);                                         // mốc đầu lùi về Thứ 2
            Assert.Equal(20000m, s[0].Revenue);
        }

        [Fact]
        public void RevenueSeries_ByMonth_GroupsAcrossMonths() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), new DateTime(2026, 10, 30, 9, 0, 0));
            Backdate(Sell(cashierA, tables[1], d, 1), new DateTime(2026, 10, 31, 20, 0, 0));
            Backdate(Sell(cashierA, tables[2], d, 5), new DateTime(2026, 11, 2, 9, 0, 0));

            var s = reportService.GetRevenueSeries(manager.GetStaffID(), new DateTime(2026, 10, 1), new DateTime(2026, 11, 30, 23, 59, 59), "month");

            Assert.Equal(new[] { "10/2026", "11/2026" }, s.Select(p => p.Label).ToArray());
            Assert.Equal(new[] { 40000m, 100000m }, s.Select(p => p.Revenue).ToArray());
        }

        [Fact]
        public void RevenueSeries_UnknownGroupBy_FallsBackToDay() {
            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon, Mon.AddDays(2).AddHours(23), "banana");
            Assert.Equal(3, s.Count);
        }

        [Fact]
        public void RevenueSeries_NoOrders_IsAFlatZeroSeries() {
            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon, Mon.AddDays(2).AddHours(23), "day");
            Assert.Equal(3, s.Count);
            Assert.All(s, p => { Assert.Equal(0m, p.Revenue); Assert.Equal(0, p.OrderCount); });
        }

        [Fact]
        public void RevenueSeries_CancelledOrders_AreNotCounted_ButPaidOnesAre() {
            var d = Drink("Cà phê", 20000m);
            Order keep = Sell(cashierA, tables[0], d, 1);
            Order cancel = Sell(cashierA, tables[1], d, 5);
            orderService.CancelOrder(cashierA.GetStaffID(), cancel.GetOrderID(), "Khách đổi ý");
            Backdate(keep, Mon.AddHours(9)); Backdate(cancel, Mon.AddHours(10));

            var s = reportService.GetRevenueSeries(manager.GetStaffID(), Mon, Mon.AddHours(23), "day");
            Assert.Equal(20000m, s[0].Revenue);
            Assert.Equal(1, s[0].OrderCount);
        }

        [Fact]
        public void RevenueSeries_HugeRange_IsCappedAt366Buckets() {
            var s = reportService.GetRevenueSeries(manager.GetStaffID(), new DateTime(2000, 1, 1), new DateTime(2026, 1, 1), "day");
            Assert.Equal(366, s.Count);
        }

        [Fact]
        public void RevenueSeries_SeriesTotal_EqualsViewRevenue() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddHours(9));
            Backdate(Sell(cashierB, tables[1], d, 2), Mon.AddDays(1).AddHours(9));
            DateTime to = Mon.AddDays(3).AddHours(23);
            Assert.Equal(reportService.ViewRevenue(manager.GetStaffID(), Mon, to),
                         reportService.GetRevenueSeries(manager.GetStaffID(), Mon, to, "day").Sum(p => p.Revenue));
        }

        // ───────── Lọc theo nhân viên ─────────

        [Fact]
        public void CashierFilter_AffectsRevenue_Series_TopSellers_AndConsumption() {
            var ing = Ing("Cà phê hạt", 100m);
            var d = Drink("Cà phê", 20000m, (ing, 0.05m));
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddHours(9));            // A: 20.000, 1 ly
            Backdate(Sell(cashierB, tables[1], d, 4), Mon.AddHours(10));           // B: 80.000, 4 ly
            DateTime to = Mon.AddHours(23);
            long m = manager.GetStaffID();

            Assert.Equal(100000m, reportService.ViewRevenue(m, Mon, to));
            Assert.Equal(20000m, reportService.ViewRevenue(m, Mon, to, cashierA.GetStaffID()));
            Assert.Equal(80000m, reportService.ViewRevenue(m, Mon, to, cashierB.GetStaffID()));

            Assert.Equal(80000m, reportService.GetRevenueSeries(m, Mon, to, "day", cashierB.GetStaffID())[0].Revenue);
            Assert.Equal(1, reportService.GetTopSellers(m, Mon, to, cashierA.GetStaffID())[0].TotalSold);
            Assert.Equal(4, reportService.GetTopSellers(m, Mon, to, cashierB.GetStaffID())[0].TotalSold);
            Assert.Equal(0.05m, reportService.GetEstimatedConsumption(m, Mon, to, cashierA.GetStaffID())[0].Used);
            Assert.Equal(0.25m, reportService.GetEstimatedConsumption(m, Mon, to)[0].Used);
        }

        [Fact]
        public void CashierFilter_ForCashierWithNoOrders_GivesEmptyResults() {
            var d = Drink("Cà phê", 20000m);
            Backdate(Sell(cashierA, tables[0], d, 1), Mon.AddHours(9));
            long m = manager.GetStaffID();
            Assert.Equal(0m, reportService.ViewRevenue(m, Mon, Mon.AddHours(23), cashierB.GetStaffID()));
            Assert.Empty(reportService.GetTopSellers(m, Mon, Mon.AddHours(23), cashierB.GetStaffID()));
            Assert.Empty(reportService.GetEstimatedConsumption(m, Mon, Mon.AddHours(23), cashierB.GetStaffID()));
        }

        // ───────── Nguyên liệu tiêu hao ước tính ─────────

        [Fact]
        public void Consumption_SumsRecipeTimesQuantity_AcrossOrdersAndProducts_SortedByUsage() {
            var coffee = Ing("Cà phê hạt", 100m);
            var milk = Ing("Sữa", 100m);
            var sugar = Ing("Đường", 100m);
            var latte = Drink("Cà phê sữa", 25000m, (coffee, 0.03m), (milk, 0.05m), (sugar, 0.01m));
            var black = Drink("Cà phê đen", 20000m, (coffee, 0.03m));

            Backdate(Sell(cashierA, tables[0], latte, 2), Mon.AddHours(9));        // 0,06 / 0,10 / 0,02
            Backdate(Sell(cashierA, tables[1], black, 3), Mon.AddHours(10));       // 0,09 cà phê
            var usage = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23));

            // Cà phê 0,06 + 0,09 = 0,15 > Sữa 0,10 > Đường 0,02 (xếp giảm dần theo lượng tiêu hao)
            Assert.Equal(new[] { "Cà phê hạt", "Sữa", "Đường" }, usage.Select(u => u.Ingredient.GetName()).ToArray());
        }

        [Fact]
        public void Consumption_ExactAmounts() {
            var coffee = Ing("Cà phê hạt", 100m);
            var milk = Ing("Sữa", 100m);
            var latte = Drink("Cà phê sữa", 25000m, (coffee, 0.03m), (milk, 0.05m));
            var black = Drink("Cà phê đen", 20000m, (coffee, 0.03m));
            Backdate(Sell(cashierA, tables[0], latte, 2), Mon.AddHours(9));
            Backdate(Sell(cashierA, tables[1], black, 3), Mon.AddHours(10));

            var usage = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23))
                .ToDictionary(u => u.Ingredient.GetName(), u => u.Used);

            Assert.Equal(0.03m * 2 + 0.03m * 3, usage["Cà phê hạt"]);   // 0,15
            Assert.Equal(0.05m * 2, usage["Sữa"]);                       // 0,10
        }

        [Fact]
        public void Consumption_OrderedByUsageDescending() {
            var a = Ing("A nhiều", 100m); var b = Ing("B ít", 100m);
            var drink = Drink("Món", 20000m, (a, 0.5m), (b, 0.1m));
            Backdate(Sell(cashierA, tables[0], drink, 2), Mon.AddHours(9));
            var usage = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23));
            Assert.Equal("A nhiều", usage[0].Ingredient.GetName());
            Assert.True(usage[0].Used > usage[1].Used);
        }

        [Fact]
        public void Consumption_ExcludesCancelledOrders_BecauseStockWasRestored() {
            var ing = Ing("Cà phê hạt", 100m);
            var d = Drink("Cà phê đen", 20000m, (ing, 0.05m));
            Order kept = Sell(cashierA, tables[0], d, 2);       // 0,10
            Order cancelled = Sell(cashierA, tables[1], d, 10); // 0,50 — bị hủy, kho đã hoàn
            orderService.CancelOrder(cashierA.GetStaffID(), cancelled.GetOrderID(), "Nhầm");
            Backdate(kept, Mon.AddHours(9)); Backdate(cancelled, Mon.AddHours(10));

            var usage = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23));
            Assert.Single(usage);
            Assert.Equal(0.10m, usage[0].Used);
        }

        [Fact]
        public void Consumption_ProductsWithoutRecipe_ContributeNothing_AndNoOrdersGivesEmpty() {
            var noRecipe = Drink("Nước cam", 30000m);
            Backdate(Sell(cashierA, tables[0], noRecipe, 3), Mon.AddHours(9));
            Assert.Empty(reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23)));
            Assert.Empty(reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon.AddDays(30), Mon.AddDays(31)));
        }

        [Fact]
        public void Consumption_OnlyOrdersInsideTheRange() {
            var ing = Ing("Cà phê hạt", 100m);
            var d = Drink("Cà phê đen", 20000m, (ing, 0.05m));
            Backdate(Sell(cashierA, tables[0], d, 2), Mon.AddHours(9));
            Backdate(Sell(cashierA, tables[1], d, 4), Mon.AddDays(10));            // ngoài khoảng
            var usage = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23));
            Assert.Equal(0.10m, Assert.Single(usage).Used);
        }

        [Fact]
        public void Consumption_ShowsCurrentStock_ForComparison() {
            var ing = Ing("Cà phê hạt", 10m);
            var d = Drink("Cà phê đen", 20000m, (ing, 0.5m));
            Backdate(Sell(cashierA, tables[0], d, 2), Mon.AddHours(9));            // trừ 1,0 -> còn 9,0
            var u = reportService.GetEstimatedConsumption(manager.GetStaffID(), Mon, Mon.AddHours(23)).Single();
            Assert.Equal(1.0m, u.Used);
            Assert.Equal(9.0m, ingredientRepo.GetById(ing.GetIngredientID()).GetCurrentStock());
            Assert.Equal(9.0m, u.CurrentStock);
        }
    }
}
