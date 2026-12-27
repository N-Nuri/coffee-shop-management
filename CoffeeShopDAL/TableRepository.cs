using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class TableRepository : ITableRepository {
        private readonly CoffeeShopDbContext context;

        public TableRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        private IQueryable<Table> Query() => context.Tables.Include("area");

        public Table GetById(long tableId) {
            return Query().FirstOrDefault(t => EF.Property<long>(t, "tableID") == tableId);
        }

        public List<Table> GetAll() {
            return Query().OrderBy(t => EF.Property<long>(t, "tableID")).ToList();
        }

        public void Add(Table table) {
            context.Tables.Add(table);
        }

        public void Update(Table table) {
            if (context.Entry(table).State == EntityState.Detached)
                context.Tables.Update(table);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
