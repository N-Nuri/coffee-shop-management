using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IAreaRepository {
        Area GetById(long areaId);
        List<Area> GetAll();
        void Add(Area area);
        void Update(Area area);
        void SaveChanges();
    }
}
