using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class IngredientRepository : IIngredientRepository {
        private readonly CoffeeShopDbContext context;

        public IngredientRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public Ingredient GetById(long ingredientId) {
            return context.Ingredients.FirstOrDefault(i => EF.Property<long>(i, "ingredientID") == ingredientId);
        }

        public List<Ingredient> GetAll() {
            return context.Ingredients.OrderBy(i => EF.Property<long>(i, "ingredientID")).ToList();
        }

        public List<Ingredient> GetBelowMinimum() {
            return context.Ingredients.ToList().Where(i => i.IsBelowMinimum()).ToList();
        }

        public void Add(Ingredient ingredient) {
            context.Ingredients.Add(ingredient);
        }

        public void Update(Ingredient ingredient) {
            if (context.Entry(ingredient).State == EntityState.Detached)
                context.Ingredients.Update(ingredient);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
