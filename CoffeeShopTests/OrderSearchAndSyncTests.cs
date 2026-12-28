using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // SRS 3.1.2: danh sách đơn trong ca có tìm kiếm + phân trang (Next/Previous).
    // SRS 2.4.1 / 3.2: đồng bộ gần tức thời giữa Thu ngân và Pha chế (dấu vân tay trạng thái).
    public class OrderSearchAndSyncTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly OrderRepository orderRepo;
        private readonly OrderService orderService;
        private readonly Cashier cashierA, cashierB;
        private readonly Barista barista;
        private readonly Drink drink;
        private readonly List<Table> tables = new();

        public OrderSearchAndSyncTests() {
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();

            var staffRepo = new StaffRepository(context);
            orderRepo = new OrderRepository(context);
            var productRepo = new ProductRepository(context);
            var tableRepo = new TableRepository(context);
            orderService = new OrderService(orderRepo, productRepo, staffRepo, new IngredientRepository(context),
                new ProductIngredientRepository(context), tableRepo, new PricingSettingsRepository(context));
            var stockService = new StockService(staffRepo, productRepo, new IngredientRepository(context),
                new GoodsRepository(context), new NotificationRepository(context), new ProductIngredientRepository(context));

            var manager = new Manager(1, "Quản lý", "admin", "Admin@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
            var staffService = new StaffService(staffRepo);
            cashierA = staffService.RegisterCashier("Thu ngân A", "cashierA", "Cashier@123");
            cashierB = staffService.RegisterCashier("Thu ngân B", "cashierB", "Cashier@123");
            barista = staffService.RegisterBarista("Pha chế", "barista01", "Barista@123");

            var areaRepo = new AreaRepository(context);
            var garden = new Area("Sân vườn", 0m);
            var cold = new Area("Phòng lạnh", 10000m);
            areaRepo.Add(garden); areaRepo.Add(cold); areaRepo.SaveChanges();
            for (int i = 1; i <= 12; i++) {
                var t = new Table("Bàn " + i, i <= 6 ? garden : cold);
                tableRepo.Add(t); tables.Add(t);
            }
            tableRepo.SaveChanges();

            drink = new Drink("Cà phê đen", 20000m, "", "M", "Đá vừa", "Không đường");
            stockService.AddProduct(manager.GetStaffID(), drink);
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        private Order Pay(Cashier by, Table table) {
            Thread.Sleep(3);   // createdAt khác nhau để thứ tự "mới nhất lên đầu" xác định
            Order o = orderService.CreateOrder(by.GetStaffID(), table.GetTableID());
            orderService.AddItem(o.GetOrderID(), drink.GetProductID(), 1, "");
            orderService.ProcessPayment(by.GetStaffID(), o.GetOrderID(), 1_000_000m);
            return o;
        }

        private void Finish(Order o) {
            orderService.StartPreparing(barista.GetStaffID(), o.GetOrderID());
            orderService.CompletePreparing(barista.GetStaffID(), o.GetOrderID());
        }

        [Fact]
        public void Search_FindsOrder_ByTheStatusTextShownOnScreen() {
            Order order = Pay(cashierA, tables[0]);
            string shown = CoffeeShopWeb.Display.Status(order.GetStatus());
            var found = orderService.SearchOrders(cashierA.GetStaffID(), shown, 1).Items;
            Console.WriteLine($"input: \"{shown}\" | expected: 1 đơn | actual: {found.Count} đơn");
            Assert.Single(found);
        }

        // ───────── TextSearch ─────────

        [Theory]
        [InlineData("Cà phê sữa", "ca phe sua")]
        [InlineData("ĐÃ HỦY", "da huy")]
        [InlineData("  Bàn 3  ", "ban 3")]
        [InlineData("Đường", "duong")]
        [InlineData("", "")]
        [InlineData(null, "")]
        [InlineData("   ", "")]
        public void TextSearch_Normalize_IgnoresCaseAndVietnameseDiacritics(string? input, string expected) {
            Assert.Equal(expected, TextSearch.Normalize(input));
        }

        [Fact]
        public void TextSearch_Matches_EmptyQueryMatchesEverything_AndUnaccentedQueryMatchesAccentedText() {
            Assert.True(TextSearch.Matches("bất kỳ", ""));
            Assert.True(TextSearch.Matches("Phòng lạnh", TextSearch.Normalize("phong lanh")));
            Assert.False(TextSearch.Matches("Phòng lạnh", TextSearch.Normalize("san vuon")));
            Assert.False(TextSearch.Matches(null, TextSearch.Normalize("a")));
        }

        // ───────── PagedResult ─────────

        [Theory]
        [InlineData(25, 10, 1, 3, 1, 10)]
        [InlineData(25, 10, 3, 3, 3, 5)]
        [InlineData(25, 10, 0, 3, 1, 10)]     // trang < 1 -> trang 1
        [InlineData(25, 10, -7, 3, 1, 10)]
        [InlineData(25, 10, 99, 3, 3, 5)]     // trang vượt quá -> trang cuối
        [InlineData(20, 10, 2, 2, 2, 10)]     // đúng bội số: không có trang rỗng thừa
        [InlineData(0, 10, 1, 1, 1, 0)]       // rỗng vẫn là "trang 1 / 1"
        [InlineData(5, 0, 1, 1, 1, 5)]        // pageSize không hợp lệ -> mặc định 10
        public void PagedResult_ClampsPage_AndSlicesCorrectly(int total, int pageSize, int page, int expectedPages, int expectedPage, int expectedItems) {
            var all = Enumerable.Range(1, total).ToList();
            var r = new PagedResult<int>(all, page, pageSize);
            Assert.Equal(expectedPages, r.TotalPages);
            Assert.Equal(expectedPage, r.Page);
            Assert.Equal(expectedItems, r.Items.Count);
            Assert.Equal(total, r.TotalCount);
            Assert.Equal(expectedPage > 1, r.HasPrevious);
            Assert.Equal(expectedPage < expectedPages, r.HasNext);
        }

        [Fact]
        public void PagedResult_PagesDoNotOverlap_AndCoverEverything() {
            var all = Enumerable.Range(1, 23).ToList();
            var seen = new List<int>();
            for (int p = 1; p <= 3; p++) seen.AddRange(new PagedResult<int>(all, p, 10).Items);
            Assert.Equal(all, seen);
        }

        // ───────── SearchOrders ─────────

        [Fact]
        public void SearchOrders_NoQuery_ReturnsOnlyRealOrders_NewestFirst_AndOnlyMine() {
            Order o1 = Pay(cashierA, tables[0]);
            Order o2 = Pay(cashierA, tables[1]);
            Order o3 = Pay(cashierA, tables[2]);
            Pay(cashierB, tables[3]);                                              // của thu ngân khác
            orderService.CreateOrder(cashierA.GetStaffID(), tables[4].GetTableID()); // giỏ nháp: không được hiện

            var r = orderService.SearchOrders(cashierA.GetStaffID(), null, 1);

            Assert.Equal(new[] { o3.GetOrderID(), o2.GetOrderID(), o1.GetOrderID() }, r.Items.Select(o => o.GetOrderID()).ToArray());
            Assert.Equal(3, r.TotalCount);
            Assert.All(r.Items, o => Assert.NotEqual(OrderStatus.Draft, o.GetStatus()));
        }

        [Fact]
        public void SearchOrders_ByOrderId_WithAndWithoutHash() {
            Order a = Pay(cashierA, tables[0]);
            Order b = Pay(cashierA, tables[1]);

            var byId = orderService.SearchOrders(cashierA.GetStaffID(), a.GetOrderID().ToString(), 1);
            Assert.Contains(a.GetOrderID(), byId.Items.Select(o => o.GetOrderID()));

            var byHash = orderService.SearchOrders(cashierA.GetStaffID(), "#" + b.GetOrderID(), 1);
            Assert.Contains(b.GetOrderID(), byHash.Items.Select(o => o.GetOrderID()));
        }

        [Fact]
        public void SearchOrders_ByTableName_IgnoringCaseAndAccents() {
            Pay(cashierA, tables[2]);   // Bàn 3
            Pay(cashierA, tables[3]);   // Bàn 4

            var r = orderService.SearchOrders(cashierA.GetStaffID(), "ban 3", 1);
            Assert.Single(r.Items);
            Assert.Equal("Bàn 3", r.Items[0].GetTable().GetName());

            Assert.Single(orderService.SearchOrders(cashierA.GetStaffID(), "BÀN 4", 1).Items);
        }

        [Fact]
        public void SearchOrders_ByAreaName() {
            Pay(cashierA, tables[0]);    // Sân vườn
            Pay(cashierA, tables[7]);    // Phòng lạnh
            Pay(cashierA, tables[8]);    // Phòng lạnh

            var r = orderService.SearchOrders(cashierA.GetStaffID(), "phong lanh", 1);
            Assert.Equal(2, r.TotalCount);
            Assert.All(r.Items, o => Assert.Equal("Phòng lạnh", o.GetTable().GetArea().GetName()));
        }

        [Fact]
        public void SearchOrders_ByStatus_VietnameseAndEnglishWords() {
            Order waiting = Pay(cashierA, tables[0]);
            Order done = Pay(cashierA, tables[1]); Finish(done);
            Order cancelled = Pay(cashierA, tables[2]);
            orderService.CancelOrder(cashierA.GetStaffID(), cancelled.GetOrderID(), "Khách đổi ý");

            long Only(string q) => Assert.Single(orderService.SearchOrders(cashierA.GetStaffID(), q, 1).Items).GetOrderID();

            Assert.Equal(cancelled.GetOrderID(), Only("hủy"));
            Assert.Equal(cancelled.GetOrderID(), Only("huy"));
            Assert.Equal(cancelled.GetOrderID(), Only("cancelled"));
            Assert.Equal(done.GetOrderID(), Only("hoàn thành"));
            Assert.Equal(done.GetOrderID(), Only("done"));
            Assert.Equal(waiting.GetOrderID(), Only("waiting"));
        }

        [Fact]
        public void SearchOrders_NoMatch_ReturnsEmptyPage1Of1() {
            Pay(cashierA, tables[0]);
            var r = orderService.SearchOrders(cashierA.GetStaffID(), "khong-co-gi-khop", 5);
            Assert.Empty(r.Items);
            Assert.Equal(0, r.TotalCount);
            Assert.Equal(1, r.Page);
            Assert.Equal(1, r.TotalPages);
        }

        [Fact]
        public void SearchOrders_Paginates_AcrossPages_KeepingTheFilter() {
            var ids = new List<long>();
            for (int i = 0; i < 7; i++) ids.Add(Pay(cashierA, tables[i]).GetOrderID());   // 7 đơn, mỗi trang 3

            var p1 = orderService.SearchOrders(cashierA.GetStaffID(), null, 1, 3);
            var p2 = orderService.SearchOrders(cashierA.GetStaffID(), null, 2, 3);
            var p3 = orderService.SearchOrders(cashierA.GetStaffID(), null, 3, 3);

            Assert.Equal(3, p1.TotalPages);
            Assert.Equal(new[] { 3, 3, 1 }, new[] { p1.Items.Count, p2.Items.Count, p3.Items.Count });
            var all = p1.Items.Concat(p2.Items).Concat(p3.Items).Select(o => o.GetOrderID()).ToList();
            Assert.Equal(ids.AsEnumerable().Reverse().ToList(), all);                  // mới nhất → cũ nhất, không trùng, không sót

            var filtered = orderService.SearchOrders(cashierA.GetStaffID(), "ban 1", 1, 3);   // "ban 1" khớp Bàn 1 (không khớp Bàn 10-12 vì chưa thanh toán)
            Assert.Single(filtered.Items);
        }

        // ───────── Dấu vân tay đồng bộ ─────────

        [Fact]
        public void CashierFingerprint_IsStable_WhenNothingChanges() {
            Pay(cashierA, tables[0]);
            string f1 = orderService.GetCashierStateVersion(cashierA.GetStaffID());
            string f2 = orderService.GetCashierStateVersion(cashierA.GetStaffID());
            Assert.Equal(f1, f2);
            Assert.False(string.IsNullOrEmpty(f1));
        }

        [Fact]
        public void CashierFingerprint_Changes_WhenAnOrderChangesStatus_AndWhenOthersTakeATable() {
            Order mine = Pay(cashierA, tables[0]);
            string waiting = orderService.GetCashierStateVersion(cashierA.GetStaffID());

            orderService.StartPreparing(barista.GetStaffID(), mine.GetOrderID());
            string preparing = orderService.GetCashierStateVersion(cashierA.GetStaffID());
            Assert.NotEqual(waiting, preparing);                                    // Waiting -> Preparing

            Pay(cashierB, tables[1]);                                               // thu ngân khác chiếm 1 bàn
            string withOther = orderService.GetCashierStateVersion(cashierA.GetStaffID());
            Assert.NotEqual(preparing, withOther);                                  // lưới bàn của A phải đổi

            orderService.CompletePreparing(barista.GetStaffID(), mine.GetOrderID());
            Assert.NotEqual(withOther, orderService.GetCashierStateVersion(cashierA.GetStaffID()));   // Preparing -> Done
        }

        [Fact]
        public void CashierFingerprint_IgnoresDraftsAndOthersFinishedOrders() {
            Pay(cashierA, tables[0]);
            string before = orderService.GetCashierStateVersion(cashierA.GetStaffID());

            orderService.CreateOrder(cashierA.GetStaffID(), tables[5].GetTableID());   // giỏ nháp mới: A không thấy ở đâu cả
            Assert.Equal(before, orderService.GetCashierStateVersion(cashierA.GetStaffID()));

            Order b = Pay(cashierB, tables[1]);                                        // B thanh toán (bàn chiếm -> đổi)
            string afterBPays = orderService.GetCashierStateVersion(cashierA.GetStaffID());
            Finish(b);                                                                 // B xong: bàn trả về trống -> đổi lại
            Assert.NotEqual(afterBPays, orderService.GetCashierStateVersion(cashierA.GetStaffID()));
            Assert.Equal(before, orderService.GetCashierStateVersion(cashierA.GetStaffID()));   // quay về đúng như lúc đầu
        }

        [Fact]
        public void BaristaFingerprint_Changes_WithNewOrder_Start_AndDone_AndDropsDoneAfterUndoWindow() {
            string empty = orderService.GetBaristaStateVersion();

            Order o = Pay(cashierA, tables[0]);
            string waiting = orderService.GetBaristaStateVersion();
            Assert.NotEqual(empty, waiting);                                        // đơn mới vào hàng đợi

            orderService.StartPreparing(barista.GetStaffID(), o.GetOrderID());
            string preparing = orderService.GetBaristaStateVersion();
            Assert.NotEqual(waiting, preparing);

            orderService.CompletePreparing(barista.GetStaffID(), o.GetOrderID());
            string doneInWindow = orderService.GetBaristaStateVersion();
            Assert.NotEqual(preparing, doneInWindow);                               // Done còn nằm trong 5 giây hoàn tác

            Thread.Sleep((Order.UndoWindowSeconds * 1000) + 300);                   // hết thời hạn hoàn tác
            Assert.Equal(empty, orderService.GetBaristaStateVersion());             // đơn rời hàng đợi: về trạng thái rỗng
        }

        [Fact]
        public void BaristaFingerprint_DoesNotChange_ForDraftsOrCancelledOrders() {
            string empty = orderService.GetBaristaStateVersion();
            orderService.CreateOrder(cashierA.GetStaffID(), tables[0].GetTableID());   // giỏ nháp
            Assert.Equal(empty, orderService.GetBaristaStateVersion());

            Order o = Pay(cashierA, tables[1]);
            orderService.CancelOrder(cashierA.GetStaffID(), o.GetOrderID(), "Khách đổi ý");
            Assert.Equal(empty, orderService.GetBaristaStateVersion());                // đơn hủy không có trong hàng đợi
        }
    }
}
