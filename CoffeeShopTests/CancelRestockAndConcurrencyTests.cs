using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // Hoàn nguyên liệu khi hủy đơn + chống tranh chấp khi 2 người thao tác cùng lúc.
    public class CancelRestockAndConcurrencyTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly StaffRepository staffRepo;
        private readonly OrderRepository orderRepo;
        private readonly ProductRepository productRepo;
        private readonly IngredientRepository ingredientRepo;
        private readonly ProductIngredientRepository recipeRepo;
        private readonly TableRepository tableRepo;
        private readonly OrderService orderService;
        private readonly StockService stockService;
        private readonly Manager manager;
        private readonly Cashier cashier;
        private readonly Table table1, table2;

        public CancelRestockAndConcurrencyTests() {
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();

            staffRepo = new StaffRepository(context);
            orderRepo = new OrderRepository(context);
            productRepo = new ProductRepository(context);
            ingredientRepo = new IngredientRepository(context);
            recipeRepo = new ProductIngredientRepository(context);
            tableRepo = new TableRepository(context);
            orderService = new OrderService(orderRepo, productRepo, staffRepo, ingredientRepo, recipeRepo,
                tableRepo, new PricingSettingsRepository(context));
            stockService = new StockService(staffRepo, productRepo, ingredientRepo, new GoodsRepository(context),
                new NotificationRepository(context), recipeRepo);

            manager = new Manager(1, "Nguyen Van A", "manager01", "Manager@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            cashier = new StaffService(staffRepo).RegisterCashier("Tran Thi B", "cashier01", "Cashier@123");

            var area = new Area("Sân vườn", 0m);
            var areaRepo = new AreaRepository(context);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            table1 = new Table("Bàn 1", area);
            table2 = new Table("Bàn 2", area);
            tableRepo.Add(table1);
            tableRepo.Add(table2);
            tableRepo.SaveChanges();
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        private Ingredient NewIngredient(string name, decimal stock) {
            var ing = new Ingredient(name, "NCC", "kg", stock, 1m);
            ingredientRepo.Add(ing);
            ingredientRepo.SaveChanges();
            return ing;
        }

        private Drink NewDrinkWithRecipe(string name, params (Ingredient ing, decimal qty)[] lines) {
            var drink = new Drink(name, 20000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);
            if (lines.Length > 0)
                stockService.SetRecipe(drink.GetProductID(), lines.Select(l => (l.ing.GetIngredientID(), l.qty, "kg")).ToList());
            return drink;
        }

        private decimal Stock(Ingredient ing) => ingredientRepo.GetById(ing.GetIngredientID()).GetCurrentStock();

        private Order PaidOrder(Table table, Drink drink, int quantity) {
            Order o = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), quantity, "");
            orderService.ProcessPayment(cashier.GetStaffID(), o.GetOrderID(), 1_000_000m);
            return o;
        }

        // ───────────── Hoàn kho khi hủy đơn ─────────────

        [Fact]
        public void CancelOrder_RestoresStock_ToTheValueBeforePayment() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));

            Order o = PaidOrder(table1, drink, 3);          // trừ 0,15
            Assert.Equal(9.85m, Stock(ing));

            orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý");

            Assert.Equal(10m, Stock(ing));                  // đã hoàn đủ
            Assert.Equal(OrderStatus.Cancelled, orderRepo.GetById(o.GetOrderID()).GetStatus());
        }

        [Fact]
        public void CancelOrder_RestoresSumAcrossItems_ThatShareOneIngredient() {
            var sugar = NewIngredient("Đường", 5m);
            var milk = NewIngredient("Sữa", 8m);
            var a = NewDrinkWithRecipe("Cà phê sữa", (sugar, 0.01m), (milk, 0.05m));
            var b = NewDrinkWithRecipe("Trà sữa", (sugar, 0.015m), (milk, 0.1m));

            Order o = orderService.CreateOrder(cashier.GetStaffID(), table1.GetTableID());
            orderService.AddItem(o.GetOrderID(), a.GetProductID(), 2, "");
            orderService.AddItem(o.GetOrderID(), b.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), o.GetOrderID(), 1_000_000m);
            Assert.Equal(5m - (0.02m + 0.015m), Stock(sugar));
            Assert.Equal(8m - (0.10m + 0.10m), Stock(milk));

            orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Nhầm bàn");

            Assert.Equal(5m, Stock(sugar));
            Assert.Equal(8m, Stock(milk));
        }

        [Fact]
        public void CancelOrder_ForProductWithoutRecipe_CancelsAndLeavesStockUntouched() {
            var ing = NewIngredient("Cam", 20m);
            var noRecipe = NewDrinkWithRecipe("Nước cam");       // chưa khai báo công thức
            Order o = PaidOrder(table1, noRecipe, 2);

            orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý");

            Assert.Equal(20m, Stock(ing));
            Assert.Equal(OrderStatus.Cancelled, orderRepo.GetById(o.GetOrderID()).GetStatus());
        }

        [Fact]
        public void CancelOrder_Refused_WhenAlreadyPreparing_AndStockIsNotRestored() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            var barista = new StaffService(staffRepo).RegisterBarista("Le Van C", "barista01", "Barista@123");
            Order o = PaidOrder(table1, drink, 3);
            orderService.StartPreparing(barista.GetStaffID(), o.GetOrderID());

            Assert.Throws<InvalidOperationException>(() =>
                orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý"));

            Assert.Equal(9.85m, Stock(ing));                // đơn đang pha: nguyên liệu vẫn bị trừ
        }

        [Fact]
        public void CancelOrder_Refused_WithoutReason_AndStockIsNotRestored() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            Order o = PaidOrder(table1, drink, 3);

            Assert.Throws<ArgumentException>(() => orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "  "));

            Assert.Equal(9.85m, Stock(ing));
            Assert.Equal(OrderStatus.Waiting, orderRepo.GetById(o.GetOrderID()).GetStatus());
        }

        [Fact]
        public void CancelOrder_TwiceOnSameOrder_RestoresOnlyOnce() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            Order o = PaidOrder(table1, drink, 3);

            orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Lần 1");
            Assert.Throws<InvalidOperationException>(() =>
                orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Lần 2"));

            Assert.Equal(10m, Stock(ing));                  // không bị cộng dư lần hai
        }

        // ───────────── Chống tranh chấp ─────────────

        [Fact]
        public void IngredientStock_TwoWritersFromTheSameValue_SecondOneFailsInsteadOfOverwriting() {
            var ing = NewIngredient("Cà phê hạt", 10m);

            // Hai DbContext riêng (như 2 request của 2 thu ngân) cùng đọc tồn kho = 10
            using var ctxB = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            var repoB = new IngredientRepository(ctxB);
            Ingredient inA = ingredientRepo.GetById(ing.GetIngredientID());
            Ingredient inB = repoB.GetById(ing.GetIngredientID());

            inA.DeductStock(3m);
            ingredientRepo.SaveChanges();                   // A lưu trước: kho = 7

            inB.DeductStock(4m);                            // B vẫn tin kho là 10
            Assert.Throws<DbUpdateConcurrencyException>(() => repoB.SaveChanges());

            Assert.Equal(7m, Stock(ing));                   // không bị ghi đè thành 6
        }

        [Fact]
        public void TwoActiveOrdersOnOneTable_AreRejectedByTheDatabase() {
            var drink = NewDrinkWithRecipe("Cà phê đen");
            var cashier2 = new StaffService(staffRepo).RegisterCashier("Le Van D", "cashier02", "Cashier@123");

            // Hai giỏ nháp cùng một bàn (bàn còn trống nên cả hai đều được tạo)
            Order o1 = orderService.CreateOrder(cashier.GetStaffID(), table1.GetTableID());
            Order o2 = orderService.CreateOrder(cashier2.GetStaffID(), table1.GetTableID());
            orderService.AddItem(o1.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.AddItem(o2.GetOrderID(), drink.GetProductID(), 1, "");
            Assert.NotEqual(o1.GetOrderID(), o2.GetOrderID());

            orderService.ProcessPayment(cashier.GetStaffID(), o1.GetOrderID(), 100000m);   // o1 -> Waiting

            // Bỏ qua kiểm tra của Service để thử đúng chốt chặn ở database: ép o2 sang Waiting
            Order o2Again = orderRepo.GetById(o2.GetOrderID());
            o2Again.ConfirmPayment(0m);
            Assert.Throws<DbUpdateException>(() => orderRepo.SaveChanges());
        }

        [Fact]
        public void TwoActiveOrders_OnDifferentTables_AreAllowed_AndAfterDoneTheTableIsFreeAgain() {
            var drink = NewDrinkWithRecipe("Cà phê đen");
            var barista = new StaffService(staffRepo).RegisterBarista("Le Van C", "barista01", "Barista@123");

            Order a = PaidOrder(table1, drink, 1);
            Order b = PaidOrder(table2, drink, 1);          // bàn khác: không vi phạm chỉ mục
            Assert.Equal(2, orderRepo.GetActiveOrders().Count);

            orderService.StartPreparing(barista.GetStaffID(), a.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), a.GetOrderID());   // a -> Done, không còn "đang hoạt động"

            Order again = PaidOrder(table1, drink, 1);      // bàn 1 dùng lại được
            Assert.Equal(OrderStatus.Waiting, orderRepo.GetById(again.GetOrderID()).GetStatus());
        }

        [Fact]
        public void ProcessPayment_StillBlocksSecondCashier_ViaServiceCheck() {
            var drink = NewDrinkWithRecipe("Cà phê đen");
            var cashier2 = new StaffService(staffRepo).RegisterCashier("Le Van D", "cashier02", "Cashier@123");
            Order o1 = orderService.CreateOrder(cashier.GetStaffID(), table1.GetTableID());
            Order o2 = orderService.CreateOrder(cashier2.GetStaffID(), table1.GetTableID());
            orderService.AddItem(o1.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.AddItem(o2.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(cashier.GetStaffID(), o1.GetOrderID(), 100000m);

            var ex = Assert.Throws<InvalidOperationException>(() =>
                orderService.ProcessPayment(cashier2.GetStaffID(), o2.GetOrderID(), 100000m));
            Assert.Contains("đang có đơn hàng khác", ex.Message);
        }

        // ───────────── Hai yêu cầu đọc đơn cùng một lúc (bấm nút dồn dập) ─────────────

        // Một "yêu cầu web" thứ hai: context riêng, đã đọc đơn TRƯỚC khi yêu cầu đầu lưu xong.
        private OrderService SecondRequestThatAlreadyRead(long orderId, out CoffeeShopDbContext second) {
            second = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            var orders = new OrderRepository(second);
            var service = new OrderService(orders, new ProductRepository(second), new StaffRepository(second),
                new IngredientRepository(second), new ProductIngredientRepository(second), new TableRepository(second),
                new PricingSettingsRepository(second));
            Assert.NotNull(orders.GetById(orderId));
            return service;
        }

        private decimal SavedStock(Ingredient ing) {
            context.ChangeTracker.Clear();
            return Stock(ing);
        }

        private OrderStatus SavedStatus(long orderId) {
            context.ChangeTracker.Clear();
            return orderRepo.GetById(orderId).GetStatus();
        }

        private static void Print(string input, object expected, object actual) =>
            Console.WriteLine($"input: {input} | expected: {expected} | actual: {actual}");

        [Fact]
        public void PayingTwiceAtTheSameMoment_DeductsStockOnlyOnce() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            Order o = orderService.CreateOrder(cashier.GetStaffID(), table1.GetTableID());
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), 1, "");
            var second = SecondRequestThatAlreadyRead(o.GetOrderID(), out var secondContext);

            using (secondContext) {
                orderService.ProcessPayment(cashier.GetStaffID(), o.GetOrderID(), 100_000m);
                var error = Record.Exception(() => second.ProcessPayment(cashier.GetStaffID(), o.GetOrderID(), 100_000m));

                Print("thanh toán 2 lần cùng lúc, kho 10 kg, 1 ly 0,05", 9.95m, SavedStock(ing));
                Assert.IsType<InvalidOperationException>(error);
                Assert.Equal(9.95m, SavedStock(ing));
            }
        }

        [Fact]
        public void CancellingTwiceAtTheSameMoment_RestocksOnlyOnce() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            Order o = PaidOrder(table1, drink, 2);
            var second = SecondRequestThatAlreadyRead(o.GetOrderID(), out var secondContext);

            using (secondContext) {
                orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý");
                var error = Record.Exception(() => second.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý"));

                Print("hủy 2 lần cùng lúc đơn 2 ly, kho trước khi bán 10 kg", 10m, SavedStock(ing));
                Assert.IsType<InvalidOperationException>(error);
                Assert.Equal(10m, SavedStock(ing));
            }
        }

        [Fact]
        public void StartingAnOrderTheCashierJustCancelled_IsRefused() {
            var ing = NewIngredient("Cà phê hạt", 10m);
            var drink = NewDrinkWithRecipe("Cà phê đen", (ing, 0.05m));
            var barista = new StaffService(staffRepo).RegisterBarista("Le Van C", "barista01", "Barista@123");
            Order o = PaidOrder(table1, drink, 1);
            var second = SecondRequestThatAlreadyRead(o.GetOrderID(), out var secondContext);

            using (secondContext) {
                orderService.CancelOrder(cashier.GetStaffID(), o.GetOrderID(), "Khách đổi ý");
                var error = Record.Exception(() => second.StartPreparing(barista.GetStaffID(), o.GetOrderID()));

                Print("pha chế bấm bắt đầu đơn vừa bị hủy", OrderStatus.Cancelled, SavedStatus(o.GetOrderID()));
                Assert.IsType<InvalidOperationException>(error);
                Assert.Equal(OrderStatus.Cancelled, SavedStatus(o.GetOrderID()));
            }
        }
    }
}
