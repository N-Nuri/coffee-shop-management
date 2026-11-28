using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IShiftReportRepository {
        void Add(ShiftReport report);
        List<ShiftReport> GetAll();

        // Phiếu kết ca gần nhất của 1 Cashier (theo ShiftDate giảm dần) — dùng để xác định
        // mốc thời gian bắt đầu của ca hiện tại, tránh tính lại các đơn đã được kết ca trước đó.
        ShiftReport? GetLastByCashier(long cashierId);

        void SaveChanges();
    }
}
