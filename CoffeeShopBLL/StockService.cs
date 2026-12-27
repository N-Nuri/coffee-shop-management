using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [11] Manage Menu, [12] Manage Stock
    public class StockService {
        private readonly IStaffRepository staffRepo;
        private readonly IProductRepository productRepo;
        private readonly IIngredientRepository ingredientRepo;
        private readonly IGoodsRepository goodsRepo;
        private readonly INotificationRepository notificationRepo;
        private readonly IProductIngredientRepository productIngredientRepo;

        public StockService(IStaffRepository staffRepo, IProductRepository productRepo,
                             IIngredientRepository ingredientRepo, IGoodsRepository goodsRepo,
                             INotificationRepository notificationRepo,
                             IProductIngredientRepository productIngredientRepo) {
            this.staffRepo = staffRepo;
            this.productRepo = productRepo;
            this.ingredientRepo = ingredientRepo;
            this.goodsRepo = goodsRepo;
            this.notificationRepo = notificationRepo;
            this.productIngredientRepo = productIngredientRepo;
        }

        // Manager.AddProduct() — broadcasts a Notification to all Staff (in-memory only;
        // the Service persists an equivalent Notification so it is actually delivered
        // the next time a Staff member loads their notification list from the database).
        // recipe != null: kiểm tra công thức TRƯỚC khi lưu gì, để công thức sai không để lại món dở dang.
        public void AddProduct(long managerId, Product product,
                               List<(long IngredientId, decimal Quantity, string Unit)>? recipe = null) {
            EnsureIngredientsExist(recipe);
            var manager = (Manager)staffRepo.GetById(managerId);
            List<Staff> allStaff = staffRepo.GetAll();

            manager.AddProduct(product, allStaff);

            productRepo.Add(product);
            productRepo.SaveChanges();

            var notification = new Notification(
                "Món mới được thêm vào thực đơn",
                $"Sản phẩm '{product.GetName()}' vừa được thêm vào menu.",
                "All");
            notificationRepo.Add(notification);
            notificationRepo.SaveChanges();

            if (recipe != null)
                SetRecipe(product.GetProductID(), recipe);
        }

        private void EnsureIngredientsExist(List<(long IngredientId, decimal Quantity, string Unit)>? recipe) {
            foreach (var line in recipe ?? new List<(long, decimal, string)>())
                GetExistingIngredient(line.IngredientId);
        }

        private Product GetExistingProduct(long productId) =>
            productRepo.GetById(productId) ?? throw new InvalidOperationException("Không tìm thấy món.");

        private Ingredient GetExistingIngredient(long ingredientId) =>
            ingredientRepo.GetById(ingredientId) ?? throw new InvalidOperationException("Không tìm thấy nguyên liệu.");

        public void UpdateProduct(long productId, string newName, decimal newPrice, string newImageUrl,
                                  List<(long IngredientId, decimal Quantity, string Unit)>? recipe = null) {
            Product product = GetExistingProduct(productId);
            EnsureIngredientsExist(recipe);
            product.UpdateInfo(newName, newPrice, newImageUrl);
            productRepo.Update(product);
            productRepo.SaveChanges();

            if (recipe != null)
                SetRecipe(productId, recipe);
        }

        // Manager: Ngừng kinh doanh / mở bán lại 1 món — KHÁC với khóa tạm khẩn cấp của Barista
        // (Product.IsTempLocked). Discontinue() ở tầng Model sẽ tự xóa khóa tạm cũ khi mở bán lại.
        public void ToggleProductAvailability(long productId) {
            Product product = GetExistingProduct(productId);
            if (product.IsAvailable())
                product.Discontinue();
            else
                product.Resume();
            productRepo.Update(product);
            productRepo.SaveChanges();
        }

        // Use Case [12] Manage Stock — thêm nguyên liệu mới vào danh mục kho
        public Ingredient AddIngredient(string name, string supplier, string unit,
                                         decimal currentStock, decimal minimumStock) {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Tên nguyên liệu không được để trống.");
            if (currentStock < 0)
                throw new ArgumentException("Tồn kho hiện tại không được âm.");
            if (minimumStock < 0)
                throw new ArgumentException("Mức tồn kho tối thiểu không được âm.");
            var ingredient = new Ingredient(name, supplier, unit, currentStock, minimumStock);
            ingredientRepo.Add(ingredient);
            ingredientRepo.SaveChanges();
            return ingredient;
        }

        // ── Công thức (recipe) — Use Case [11] Manage Menu mở rộng ──────────
        // Mỗi món cần khai báo công thức (định lượng nguyên liệu) để hệ thống tự trừ kho
        // khi Cashier xác nhận thanh toán (xem OrderService.ProcessPayment).

        public List<ProductIngredient> GetRecipe(long productId) =>
            productIngredientRepo.GetByProduct(productId);

        // Thay toàn bộ công thức cũ của 1 món bằng danh sách dòng công thức mới.
        public void SetRecipe(long productId, List<(long IngredientId, decimal Quantity, string Unit)> lines) {
            Product product = productRepo.GetById(productId);
            if (product == null) throw new InvalidOperationException("Không tìm thấy món.");

            var newLines = new List<ProductIngredient>();
            foreach (var line in lines ?? new List<(long, decimal, string)>()) {
                Ingredient ingredient = ingredientRepo.GetById(line.IngredientId);
                if (ingredient == null)
                    throw new InvalidOperationException("Không tìm thấy nguyên liệu trong công thức.");
                newLines.Add(new ProductIngredient(product, ingredient, line.Quantity, line.Unit));
            }

            productIngredientRepo.ReplaceRecipe(productId, newLines);
            productIngredientRepo.SaveChanges();
        }

        // Sửa thông tin cơ bản của 1 nguyên liệu
        public void UpdateIngredient(long ingredientId, string newName, string newSuplier,
                                      string newUnit, decimal newMinimumStock) {
            Ingredient ingredient = GetExistingIngredient(ingredientId);
            ingredient.UpdateInfo(newName, newSuplier, newUnit, newMinimumStock);
            ingredientRepo.Update(ingredient);
            ingredientRepo.SaveChanges();
        }

        // Manager.ManageStock() — flags ingredients below their safety minimum
        public List<Ingredient> ManageStock(long managerId) {
            var manager = (Manager)staffRepo.GetById(managerId);
            List<Ingredient> ingredients = ingredientRepo.GetAll();

            manager.ManageStock(ingredients);
            return ingredients.Where(i => i.IsBelowMinimum()).ToList();
        }

        // Manager.ReceiveGoods() — Phiếu nhập kho: creates GoodsReceipt and applies it to stock
        public GoodsReceipt ReceiveGoods(long managerId, long ingredientId,
                                          decimal quantity, decimal unitPrice, string supplierName) {
            var manager = (Manager)staffRepo.GetById(managerId);
            Ingredient ingredient = GetExistingIngredient(ingredientId);

            GoodsReceipt receipt = manager.ReceiveGoods(ingredient, quantity, unitPrice, supplierName);

            goodsRepo.AddReceipt(receipt);
            ingredientRepo.Update(ingredient);
            goodsRepo.SaveChanges();
            return receipt;
        }

        // Manager.IssueGoods() — Phiếu xuất hủy kho: creates GoodsIssue and deducts stock
        public GoodsIssue IssueGoods(long managerId, long ingredientId, decimal quantity, Reason reason) {
            var manager = (Manager)staffRepo.GetById(managerId);
            Ingredient ingredient = GetExistingIngredient(ingredientId);

            GoodsIssue issue = manager.IssueGoods(ingredient, quantity, reason);

            goodsRepo.AddIssue(issue);
            ingredientRepo.Update(ingredient);
            goodsRepo.SaveChanges();
            return issue;
        }
    }
}
