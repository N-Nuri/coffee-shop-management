using Microsoft.EntityFrameworkCore;
using CoffeeShopDAL;
using CoffeeShopBLL;
using CoffeeShopModel;
using CoffeeShopWeb.Data;

// Đồ án chạy local, không có môi trường Production thật — nếu không ai chỉ định
// rõ ASPNETCORE_ENVIRONMENT (ví dụ bấm Run trực tiếp, không qua launch profile),
// mặc định coi là Development để Static Web Assets (CSS/JS) luôn hoạt động.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")))
    Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options => {
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
});

// ===== DAL =====
// Connection string trỏ tới Supabase (PostgreSQL) — đặt trong appsettings.json
// hoặc biến môi trường ConnectionStrings__DefaultConnection để không lộ password trong code.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Thiếu ConnectionStrings:DefaultConnection trong appsettings.json hoặc biến môi trường.");

builder.Services.AddDbContext<CoffeeShopDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<IStaffRepository, StaffRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IIngredientRepository, IngredientRepository>();
builder.Services.AddScoped<IGoodsRepository, GoodsRepository>();
builder.Services.AddScoped<IShiftReportRepository, ShiftReportRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IProductIngredientRepository, ProductIngredientRepository>();
builder.Services.AddScoped<IAreaRepository, AreaRepository>();
builder.Services.AddScoped<ITableRepository, TableRepository>();
builder.Services.AddScoped<IPricingSettingsRepository, PricingSettingsRepository>();

// ===== BLL =====
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<PricingService>();

var app = builder.Build();

// Ensure database exists and seed sample data (Manager, Cashier, Barista,
// Ingredients, Products, a couple of demo Orders) for first run / testing.
using (var scope = app.Services.CreateScope()) {
    var db = scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>();
    db.Database.Migrate();

    // Đồng bộ lại sequence IDENTITY của Postgres trước khi seed/chạy bất kỳ insert nào —
    // bắt buộc vì lịch sử dữ liệu cũ đã chèn ID thủ công, không qua sequence (xem chi tiết
    // trong SeedData.ResetIdentitySequences).
    SeedData.ResetIdentitySequences(db);

    SeedData.Run(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment()) {
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Không để trang trắng khi gõ sai đường dẫn; giữ nguyên mã lỗi của phản hồi gốc.
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");

app.UseHttpsRedirection();
app.UseRouting();
app.UseSession();
app.Use(async (context, next) => {
    if (long.TryParse(context.Session.GetString("StaffId"), out long staffId)
            && !context.RequestServices.GetRequiredService<AuthService>().IsStillActive(staffId))
        context.Session.Clear();   // controller sẽ đưa về trang đăng nhập
    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();
