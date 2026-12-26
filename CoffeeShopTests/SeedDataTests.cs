using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;
using CoffeeShopWeb.Data;

namespace CoffeeShopTests {

    // Hồi quy: SeedData.Run từng ném lỗi "Không thể chỉnh sửa đơn hàng đang được xử lý" khi chạy trên
    // database TRỐNG (người dùng mới clone dự án), vì 2 đơn mẫu được tạo trên cùng 1 bàn: sau khi đơn 1 được
    // thanh toán, CreateOrder trên cùng bàn trả lại chính đơn 1 (đúng quy tắc chặn trùng đơn) rồi AddItem thất bại.
    public class SeedDataTests {
        // Hồi quy: seed từng tự gán StaffID = 1 cho quản lý. Postgres không tăng sequence khi khóa được gán tay,
        // nên nhân viên tiếp theo cũng nhận 1 -> trùng PK_Staff, web sập lúc khởi động trên database trống.
        // SQLite không lộ lỗi này, nên kiểm tra trực tiếp: seed không được tự gán khóa chính.
        [Fact]
        public void SeedData_Run_OnEmptyDatabase_LetsDatabaseAssignStaffIds() {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            var assignedIds = new List<long>();
            using var provider = BuildProvider(connection, services => services.AddScoped<IStaffRepository>(sp =>
                new RecordingStaffRepository(sp.GetRequiredService<CoffeeShopDbContext>(), assignedIds)));

            using var scope = provider.CreateScope();
            scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>().Database.EnsureCreated();
            SeedData.Run(scope.ServiceProvider);

            Assert.Equal(new long[] { 0, 0, 0 }, assignedIds); // 0 = để database tự sinh
        }

        private class RecordingStaffRepository : IStaffRepository {
            private readonly StaffRepository inner;
            private readonly List<long> assignedIds;

            public RecordingStaffRepository(CoffeeShopDbContext context, List<long> assignedIds) {
                inner = new StaffRepository(context);
                this.assignedIds = assignedIds;
            }

            public void Add(Staff staff) {
                assignedIds.Add(staff.GetStaffID());
                inner.Add(staff);
            }

            public Staff GetByUserName(string userName) => inner.GetByUserName(userName);
            public Staff GetById(long staffId) => inner.GetById(staffId);
            public List<Staff> GetAll() => inner.GetAll();
            public void Update(Staff staff) => inner.Update(staff);
            public void SaveChanges() => inner.SaveChanges();
        }

        private static ServiceProvider BuildProvider(SqliteConnection connection, Action<IServiceCollection>? customize = null) {
            var services = new ServiceCollection();
            services.AddDbContext<CoffeeShopDbContext>(o => o.UseSqlite(connection));
            services.AddScoped<IStaffRepository, StaffRepository>();
            services.AddScoped<IOrderRepository, OrderRepository>();
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<IIngredientRepository, IngredientRepository>();
            services.AddScoped<IGoodsRepository, GoodsRepository>();
            services.AddScoped<IShiftReportRepository, ShiftReportRepository>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<IProductIngredientRepository, ProductIngredientRepository>();
            services.AddScoped<IAreaRepository, AreaRepository>();
            services.AddScoped<ITableRepository, TableRepository>();
            services.AddScoped<IPricingSettingsRepository, PricingSettingsRepository>();
            services.AddScoped<AuthService>();
            services.AddScoped<StaffService>();
            services.AddScoped<OrderService>();
            services.AddScoped<StockService>();
            services.AddScoped<ReportService>();
            services.AddScoped<NotificationService>();
            services.AddScoped<PricingService>();
            customize?.Invoke(services); // đăng ký sau sẽ thay thế bản mặc định
            return services.BuildServiceProvider();
        }

        [Fact]
        public void SeedData_Run_OnEmptyDatabase_CreatesSampleData_AndIsIdempotent() {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            using var provider = BuildProvider(connection);

            using (var scope = provider.CreateScope()) {
                scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>().Database.EnsureCreated();
                SeedData.Run(scope.ServiceProvider);   // lần chạy đầu trên database trống
                SeedData.Run(scope.ServiceProvider);   // chạy lần hai không được tạo trùng
            }

            using (var scope = provider.CreateScope()) {
                var db = scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>();
                Assert.Equal(3, db.Staff.Count());          // admin, cashier01, barista01
                Assert.Equal(6, db.Products.Count());
                Assert.Equal(12, db.Ingredients.Count());
                Assert.Equal(2, db.Areas.Count());
                Assert.Equal(8, db.Tables.Count());
                Assert.Equal(2, db.Orders.Count());         // 2 đơn mẫu, ở 2 bàn khác nhau
            }
        }
    }
}
