using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface ITableRepository {
        Table GetById(long tableId);
        List<Table> GetAll();
        void Add(Table table);
        void Update(Table table);
        void SaveChanges();
    }
}
