using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class AreaRepository : IAreaRepository {
        private readonly CoffeeShopDbContext context;

        public AreaRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public Area GetById(long areaId) {
            return context.Areas.FirstOrDefault(a => EF.Property<long>(a, "areaID") == areaId);
        }

        public List<Area> GetAll() {
            return context.Areas.OrderBy(a => EF.Property<long>(a, "areaID")).ToList();
        }

        public void Add(Area area) {
            context.Areas.Add(area);
        }

        public void Update(Area area) {
            if (context.Entry(area).State == EntityState.Detached)
                context.Areas.Update(area);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
