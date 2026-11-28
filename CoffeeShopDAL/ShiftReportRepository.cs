using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class ShiftReportRepository : IShiftReportRepository {
        private readonly CoffeeShopDbContext context;

        public ShiftReportRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public void Add(ShiftReport report) {
            context.ShiftReports.Add(report);
        }

        public List<ShiftReport> GetAll() {
            return context.ShiftReports.Include("cashier").ToList();
        }

        public ShiftReport? GetLastByCashier(long cashierId) {
            return context.ShiftReports
                .Where(r => EF.Property<long>(r, "CashierID") == cashierId)
                .OrderByDescending(r => EF.Property<DateTime>(r, "shiftDate"))
                .FirstOrDefault();
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
