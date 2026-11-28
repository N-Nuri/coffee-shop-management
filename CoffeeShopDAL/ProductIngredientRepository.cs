using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class ProductIngredientRepository : IProductIngredientRepository {
        private readonly CoffeeShopDbContext context;

        public ProductIngredientRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public List<ProductIngredient> GetByProduct(long productId) {
            return context.ProductIngredients
                .Include("ingredient")
                .Where(pi => EF.Property<long>(pi, "ProductID") == productId)
                .ToList();
        }

        public void ReplaceRecipe(long productId, List<ProductIngredient> newLines) {
            var oldLines = context.ProductIngredients
                .Where(pi => EF.Property<long>(pi, "ProductID") == productId)
                .ToList();
            context.ProductIngredients.RemoveRange(oldLines);

            if (newLines != null)
                context.ProductIngredients.AddRange(newLines);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
