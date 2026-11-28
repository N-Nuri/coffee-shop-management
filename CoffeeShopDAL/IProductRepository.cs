using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IProductRepository {
        Product GetById(long productId);
        List<Product> GetAll();
        List<Product> GetAvailable();
        void Add(Product product);
        void Update(Product product);
        void SaveChanges();
    }
}
