using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class StaffRepository : IStaffRepository {
        private readonly CoffeeShopDbContext context;

        public StaffRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public Staff GetByUserName(string userName) {
            return context.Staff.FirstOrDefault(s => EF.Property<string>(s, "userName") == userName);
        }

        public Staff GetById(long staffId) {
            return context.Staff.FirstOrDefault(s => EF.Property<long>(s, "staffID") == staffId);
        }

        public List<Staff> GetAll() {
            return context.Staff.OrderBy(s => EF.Property<long>(s, "staffID")).ToList();
        }

        public void Add(Staff staff) {
            context.Staff.Add(staff);
        }

        public void Update(Staff staff) {
            if (context.Entry(staff).State == EntityState.Detached)
                context.Staff.Update(staff);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
