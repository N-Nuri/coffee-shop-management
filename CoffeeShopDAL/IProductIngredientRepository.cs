using CoffeeShopModel;

namespace CoffeeShopDAL {
    // Quản lý công thức (recipe) — danh sách ProductIngredient của 1 Product
    public interface IProductIngredientRepository {
        List<ProductIngredient> GetByProduct(long productId);

        // Xóa toàn bộ công thức cũ của 1 Product và lưu lại danh sách dòng công thức mới
        void ReplaceRecipe(long productId, List<ProductIngredient> newLines);

        void SaveChanges();
    }
}
