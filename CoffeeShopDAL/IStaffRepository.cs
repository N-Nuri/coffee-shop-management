using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IStaffRepository {
        Staff GetByUserName(string userName);
        Staff GetById(long staffId);
        List<Staff> GetAll();
        void Add(Staff staff);
        void Update(Staff staff);
        void SaveChanges();
    }
}
