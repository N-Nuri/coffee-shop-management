using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IIngredientRepository {
        Ingredient GetById(long ingredientId);
        List<Ingredient> GetAll();
        List<Ingredient> GetBelowMinimum();
        void Add(Ingredient ingredient);
        void Update(Ingredient ingredient);
        void SaveChanges();
    }
}
