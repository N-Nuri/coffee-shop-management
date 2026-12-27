using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class ProductRepository : IProductRepository {
        private readonly CoffeeShopDbContext context;

        public ProductRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public Product GetById(long productId) {
            return context.Products.FirstOrDefault(p => EF.Property<long>(p, "productID") == productId);
        }

        public List<Product> GetAll() {
            return context.Products.OrderBy(p => EF.Property<long>(p, "productID")).ToList();
        }

        public List<Product> GetAvailable() {
            return context.Products
                .Where(p => EF.Property<bool>(p, "isAvailable") == true)
                .OrderBy(p => EF.Property<long>(p, "productID"))
                .ToList();
        }

        public void Add(Product product) {
            context.Products.Add(product);
        }

        public void Update(Product product) {
            if (context.Entry(product).State == EntityState.Detached)
                context.Products.Update(product);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
