using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // SRS 3.1.2: Thu ngân chọn kích cỡ, mức đá, mức đường, topping khi gọi đồ uống.
    public class OrderOptionsTests {
        [Fact]
        public void BuildNote_NothingSelected_ReturnsEmpty_OrJustTheFreeNote() {
            Assert.Equal("", OrderOptions.BuildNote(null, null, null, null, null));
            Assert.Equal("", OrderOptions.BuildNote("", " ", "", Array.Empty<string>(), "   "));
            Assert.Equal("ít sữa", OrderOptions.BuildNote(null, null, null, null, "  ít sữa  "));
        }

        [Fact]
        public void BuildNote_AllOptions_AreJoinedInAFixedReadableOrder() {
            string note = OrderOptions.BuildNote("L", "Ít đá", "Ít đường", new[] { "Pudding", "Trân châu" }, "ít sữa");
            // topping luôn theo thứ tự của danh sách chuẩn (không phụ thuộc thứ tự bấm)
            Assert.Equal("Size L, Ít đá, Ít đường, Topping: Trân châu, Pudding | ít sữa", note);
        }

        [Fact]
        public void BuildNote_OnlyOneOption_AndFreeNote() {
            Assert.Equal("Size M", OrderOptions.BuildNote("M", null, null, null, null));
            Assert.Equal("Không đá | không ống hút", OrderOptions.BuildNote(null, "Không đá", null, null, "không ống hút"));
            Assert.Equal("Topping: Kem cheese", OrderOptions.BuildNote(null, null, null, new[] { "Kem cheese" }, ""));
        }

        [Fact]
        public void BuildNote_DuplicateToppings_AreCollapsed_AndBlankOnesIgnored() {
            Assert.Equal("Topping: Thạch trái cây", OrderOptions.BuildNote(null, null, null, new[] { "Thạch trái cây", "Thạch trái cây", " ", "" }, null));
        }

        [Theory]
        [InlineData("XL", null, null, null)]
        [InlineData("l", null, null, null)]                       // phân biệt hoa/thường: chỉ "L" hợp lệ
        [InlineData(null, "Đá cục", null, null)]
        [InlineData(null, null, "Ngọt gắt", null)]
        [InlineData(null, null, null, "Trân châu đen")]
        public void BuildNote_ValueOutsideTheAllowedList_IsRejected(string? size, string? ice, string? sugar, string? topping) {
            var toppings = topping == null ? null : new[] { topping };
            Assert.Throws<ArgumentException>(() => OrderOptions.BuildNote(size, ice, sugar, toppings, null));
        }

        [Fact]
        public void BuildNote_FreeNoteCannotSmuggleInvalidOptions_ButIsAcceptedAsIs() {
            // ghi chú tự do không bị kiểm tra danh sách (đó là ghi chú), nhưng các ô chọn thì có
            Assert.Equal("Size XL", OrderOptions.BuildNote(null, null, null, null, "Size XL"));
        }

        [Fact]
        public void Lists_MatchTheDrinkDefaultsDocumentedInTheModel() {
            Assert.Equal(new[] { "S", "M", "L" }, OrderOptions.Sizes);
            Assert.Contains("Đá vừa", OrderOptions.IceLevels);        // mặc định của Drink
            Assert.Contains("Ngọt vừa", OrderOptions.SugarLevels);    // mặc định của Drink
            Assert.Equal(4, OrderOptions.IceLevels.Length);
            Assert.Equal(4, OrderOptions.SugarLevels.Length);
        }

        // ───── Ghép với luồng gọi món thật: ghi chú có tùy chọn vẫn gộp theo từng ly ─────

        [Fact]
        public void AddingTheSameDrinkTwice_WithDifferentOptions_MergesIntoOneLine_WithPerCupOptions() {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            using var context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();
            var staffRepo = new StaffRepository(context);
            var orderRepo = new OrderRepository(context);
            var productRepo = new ProductRepository(context);
            var tableRepo = new TableRepository(context);
            var orderService = new OrderService(orderRepo, productRepo, staffRepo, new IngredientRepository(context),
                new ProductIngredientRepository(context), tableRepo, new PricingSettingsRepository(context));
            var stockService = new StockService(staffRepo, productRepo, new IngredientRepository(context),
                new GoodsRepository(context), new NotificationRepository(context), new ProductIngredientRepository(context));
            var manager = new Manager(1, "Quản lý", "admin", "Admin@123");
            staffRepo.Add(manager); staffRepo.SaveChanges();
            var cashier = new StaffService(staffRepo).RegisterCashier("Thu ngân", "cashier01", "Cashier@123");
            var area = new Area("Sân vườn", 0m); new AreaRepository(context).Add(area); context.SaveChanges();
            var table = new Table("Bàn 1", area); tableRepo.Add(table); tableRepo.SaveChanges();
            var drink = new Drink("Cà phê sữa", 25000m, "", "M", "Đá vừa", "Ngọt vừa");
            stockService.AddProduct(manager.GetStaffID(), drink);

            Order o = orderService.CreateOrder(cashier.GetStaffID(), table.GetTableID());
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), 1, OrderOptions.BuildNote("L", "Ít đá", null, null, null));
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), 1, OrderOptions.BuildNote("S", null, "Ít đường", new[] { "Pudding" }, "ít sữa"));

            var items = orderRepo.GetById(o.GetOrderID()).GetItems();
            Assert.Single(items);                                  // vẫn MỘT dòng
            Assert.Equal(2, items[0].GetQuantity());
            string[] lines = items[0].GetSpecialNote().Split('\n');
            Assert.Equal("Ly 1: Size L, Ít đá", lines[0]);
            Assert.Equal("Ly 2: Size S, Ít đường, Topping: Pudding | ít sữa", lines[1]);
            Assert.Equal(50000m, items[0].CalculateItemPrice());   // tùy chọn không đổi giá
        }
    }
}
