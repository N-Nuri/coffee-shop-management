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
        [Fact]
        public void SeedData_Run_OnEmptyDatabase_CreatesSampleData_AndIsIdempotent() {
            using var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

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
            using var provider = services.BuildServiceProvider();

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
