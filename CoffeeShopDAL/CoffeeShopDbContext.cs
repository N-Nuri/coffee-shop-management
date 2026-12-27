using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class CoffeeShopDbContext : DbContext {

        public DbSet<Staff> Staff => Set<Staff>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Topping> Toppings => Set<Topping>();
        public DbSet<Ingredient> Ingredients => Set<Ingredient>();
        public DbSet<ProductIngredient> ProductIngredients => Set<ProductIngredient>();
        public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
        public DbSet<GoodsIssue> GoodsIssues => Set<GoodsIssue>();
        public DbSet<ShiftReport> ShiftReports => Set<ShiftReport>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<Area> Areas => Set<Area>();
        public DbSet<Table> Tables => Set<Table>();
        public DbSet<PricingSettings> PricingSettings => Set<PricingSettings>();

        public CoffeeShopDbContext(DbContextOptions<CoffeeShopDbContext> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder) {

            // ===== Staff (TPH: Cashier / Barista / Manager) =====
            modelBuilder.Entity<Staff>(b => {
                b.HasDiscriminator<string>("StaffType")
                 .HasValue<Cashier>("Cashier")
                 .HasValue<Barista>("Barista")
                 .HasValue<Manager>("Manager");
                b.Property<long>("staffID").HasColumnName("StaffID");
                b.HasKey("staffID");
                b.Property<string>("fullName").HasColumnName("FullName").IsRequired();
                b.Property<string>("userName").HasColumnName("UserName").IsRequired();
                b.Property<string>("passwordHash").HasColumnName("PasswordHash").IsRequired();
                b.Property<StaffStatus>("status").HasColumnName("Status").HasConversion<string>();
                b.HasIndex("userName").IsUnique();
                // in-memory runtime caches — not persisted
                b.Ignore("notifications");
            });
            modelBuilder.Entity<Cashier>(b => b.Ignore("shiftOrders"));
            modelBuilder.Entity<Barista>(b => b.Ignore("prepQueue"));
            modelBuilder.Entity<Manager>(b => {
                b.Ignore("productCatalog");
                b.Ignore("staffList");
                b.Ignore("receiptHistory");
                b.Ignore("issueHistory");
                b.Ignore("allOrders");
            });

            // ===== Order =====
            modelBuilder.Entity<Order>(b => {
                b.Property<long>("orderID").HasColumnName("OrderID");
                b.HasKey("orderID");
                // Trạng thái là "concurrency token": nếu thao tác khác vừa đổi trạng thái đơn (bấm thanh toán/hủy 2 lần,
                // thu ngân hủy đúng lúc pha chế bấm bắt đầu) thì lần lưu chậm hơn bị từ chối thay vì ghi đè.
                b.Property<OrderStatus>("status").HasColumnName("Status").HasConversion<string>().IsConcurrencyToken();
                b.Property<DateTime>("createdAt").HasColumnName("CreatedAt").HasColumnType("timestamp without time zone");
                b.Property<DateTime?>("completedAt").HasColumnName("CompletedAt").HasColumnType("timestamp without time zone");
                b.Property<string>("cancelReason").HasColumnName("CancelReason");
                b.HasOne<Cashier>("createdBy").WithMany().HasForeignKey("CashierID");
                b.HasOne<Table>("table").WithMany().HasForeignKey("TableID"); // nullable — đơn cũ chưa có bàn
                // Mỗi bàn chỉ có TỐI ĐA 1 đơn đang hoạt động (Waiting/Preparing). Đây là chốt chặn cuối cùng ở
                // tầng database cho trường hợp 2 thu ngân thanh toán 2 giỏ nháp cùng bàn đúng một khoảnh khắc.
                b.HasIndex("TableID").HasDatabaseName("IX_Orders_ActiveTable").IsUnique()
                 .HasFilter("\"Status\" IN ('Waiting','Preparing')");
                b.Property<decimal>("zoneSurcharge").HasColumnName("ZoneSurcharge").HasColumnType("decimal(18,2)");
                b.Property<decimal>("liveMusicSurcharge").HasColumnName("LiveMusicSurcharge").HasColumnType("decimal(18,2)");
                b.HasMany(typeof(OrderItem), "orderItems")
                 .WithOne()
                 .HasForeignKey("OrderID")
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== OrderItem (abstract — mapped via OrderItemRecord shim) =====
            modelBuilder.Entity<OrderItem>(b => {
                b.UseTphMappingStrategy();
                b.Property<long>("orderItemID").HasColumnName("OrderItemID");
                b.HasKey("orderItemID");
                b.Property<int>("quantity").HasColumnName("Quantity");
                b.Property<string>("specialNote").HasColumnName("SpecialNote");
                b.Property<decimal?>("unitPrice").HasColumnName("UnitPrice").HasColumnType("decimal(18,2)");
                b.HasOne<Product>("product").WithMany().HasForeignKey("ProductID");
            });
            modelBuilder.Entity<OrderItemRecord>();

            // ===== Product (TPH: Drink / Food) =====
            modelBuilder.Entity<Product>(b => {
                b.HasDiscriminator<string>("ProductType")
                 .HasValue<Product>("Base")
                 .HasValue<Drink>("Drink")
                 .HasValue<Food>("Food");
                b.Property<long>("productID").HasColumnName("ProductID");
                b.HasKey("productID");
                b.Property<string>("name").HasColumnName("Name").IsRequired();
                b.Property<decimal>("price").HasColumnName("Price").HasColumnType("decimal(18,2)");
                b.Property<string>("imageUrl").HasColumnName("ImageUrl");
                b.Property<bool>("isAvailable").HasColumnName("IsAvailable");
                b.Property<bool>("isTempLocked").HasColumnName("IsTempLocked");
                b.Ignore("ingredients"); // navigated via ProductIngredient instead
            });
            modelBuilder.Entity<Drink>(b => {
                b.Property<string>("size").HasColumnName("Size");
                b.Property<string>("iceLevel").HasColumnName("IceLevel");
                b.Property<string>("sugarLevel").HasColumnName("SugarLevel");
                // Topping list duplicates entries per quantity in the domain model;
                // persistence simplification: not mapped as a relational collection.
                b.Ignore("topping");
            });
            modelBuilder.Entity<Food>(b => {
                b.Property<SpicyLevels>("spicyLevel").HasColumnName("SpicyLevel").HasConversion<string>();
                b.Property<string>("notes").HasColumnName("Notes");
            });

            // ===== Topping (standalone, per Class Diagram) =====
            modelBuilder.Entity<Topping>(b => {
                b.Property<int>("maxQuantityPerDrink").HasColumnName("MaxQuantityPerDrink");
                b.Property<long>("ToppingID").HasColumnName("ToppingID");
                b.HasKey("ToppingID");
            });

            // ===== Ingredient =====
            modelBuilder.Entity<Ingredient>(b => {
                b.Property<long>("ingredientID").HasColumnName("IngredientID");
                b.HasKey("ingredientID");
                b.Property<string>("name").HasColumnName("Name").IsRequired();
                b.Property<string>("suplier").HasColumnName("Supplier");
                b.Property<string>("unit").HasColumnName("Unit");
                // Concurrency token: câu UPDATE kho kèm điều kiện "tồn kho vẫn là số đã đọc", nên nếu 2 người cùng
                // trừ/cộng kho một lúc thì người lưu sau bị DbUpdateConcurrencyException thay vì ghi đè lên số cũ.
                b.Property<decimal>("currentStock").HasColumnName("CurrentStock").HasColumnType("decimal(18,3)").IsConcurrencyToken();
                b.Property<decimal>("minimumStock").HasColumnName("MinimumStock").HasColumnType("decimal(18,3)");
            });

            // ===== ProductIngredient (1 dòng công thức = 1 Product cần X đơn vị của 1 Ingredient) =====
            modelBuilder.Entity<ProductIngredient>(b => {
                b.Property<long>("id").HasColumnName("ID");
                b.HasKey("id");
                b.Property<decimal>("quantity").HasColumnName("Quantity").HasColumnType("decimal(18,3)");
                b.Property<string>("unit").HasColumnName("Unit");
                b.HasOne<Product>("product").WithMany().HasForeignKey("ProductID").OnDelete(DeleteBehavior.Cascade);
                b.HasOne<Ingredient>("ingredient").WithMany().HasForeignKey("IngredientID");
            });

            // ===== GoodsReceipt =====
            modelBuilder.Entity<GoodsReceipt>(b => {
                b.Property<long>("receiptID").HasColumnName("ReceiptID");
                b.HasKey("receiptID");
                b.Property<decimal>("quantity").HasColumnName("Quantity").HasColumnType("decimal(18,3)");
                b.Property<decimal>("unitPrice").HasColumnName("UnitPrice").HasColumnType("decimal(18,2)");
                b.Property<string>("supplierName").HasColumnName("SupplierName");
                b.Property<DateTime>("receiptDate").HasColumnName("ReceiptDate").HasColumnType("timestamp without time zone");
                b.HasOne<Ingredient>("ingredient").WithMany().HasForeignKey("IngredientID");
                b.HasOne<Manager>("createdBy").WithMany().HasForeignKey("ManagerID");
            });

            // ===== GoodsIssue =====
            modelBuilder.Entity<GoodsIssue>(b => {
                b.Property<long>("issueID").HasColumnName("IssueID");
                b.HasKey("issueID");
                b.Property<decimal>("quantity").HasColumnName("Quantity").HasColumnType("decimal(18,3)");
                b.Property<Reason>("reason").HasColumnName("Reason").HasConversion<string>();
                b.Property<DateTime>("issueDate").HasColumnName("IssueDate").HasColumnType("timestamp without time zone");
                b.HasOne<Ingredient>("ingredient").WithMany().HasForeignKey("IngredientID");
                b.HasOne<Manager>("createdBy").WithMany().HasForeignKey("ManagerID");
            });

            // ===== ShiftReport =====
            modelBuilder.Entity<ShiftReport>(b => {
                b.Property<long>("reportID").HasColumnName("ReportID");
                b.HasKey("reportID");
                b.Property<decimal>("systemCash").HasColumnName("SystemCash").HasColumnType("decimal(18,2)");
                b.Property<decimal>("actualCash").HasColumnName("ActualCash").HasColumnType("decimal(18,2)");
                b.Property<decimal>("difference").HasColumnName("Difference").HasColumnType("decimal(18,2)");
                b.Property<string>("note").HasColumnName("Note");
                b.Property<DateTime>("shiftDate").HasColumnName("ShiftDate").HasColumnType("timestamp without time zone");
                b.HasOne<Cashier>("cashier").WithMany().HasForeignKey("CashierID");
            });

            // ===== Area =====
            modelBuilder.Entity<Area>(b => {
                b.Property<long>("areaID").HasColumnName("AreaID");
                b.HasKey("areaID");
                b.Property<string>("name").HasColumnName("Name").IsRequired();
                b.Property<decimal>("zoneSurcharge").HasColumnName("ZoneSurcharge").HasColumnType("decimal(18,2)");
            });

            // ===== Table =====
            modelBuilder.Entity<Table>(b => {
                b.Property<long>("tableID").HasColumnName("TableID");
                b.HasKey("tableID");
                b.Property<string>("name").HasColumnName("Name").IsRequired();
                b.HasOne<Area>("area").WithMany().HasForeignKey("AreaID").IsRequired();
            });

            // ===== PricingSettings (luôn chỉ 1 dòng — xem PricingSettingsRepository.Get()) =====
            modelBuilder.Entity<PricingSettings>(b => {
                b.Property<long>("id").HasColumnName("Id");
                b.HasKey("id");
                b.Property<decimal>("liveMusicSurcharge").HasColumnName("LiveMusicSurcharge").HasColumnType("decimal(18,2)");
                b.Property<bool>("liveMusicEnabled").HasColumnName("LiveMusicEnabled");
            });

            // ===== Notification =====
            modelBuilder.Entity<Notification>(b => {
                b.Property<long>("notificationID").HasColumnName("NotificationID");
                b.HasKey("notificationID");
                b.Property<string>("title").HasColumnName("Title");
                b.Property<string>("content").HasColumnName("Content");
                b.Property<string>("recipientRole").HasColumnName("RecipientRole");
                b.Property<bool>("isRead").HasColumnName("IsRead");
                b.Property<DateTime>("createdAt").HasColumnName("CreatedAt").HasColumnType("timestamp without time zone");
            });
        }
    }
}
