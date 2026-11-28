using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case mở rộng: Quản lý Khu vực/Bàn và cấu hình phụ thu giờ nhạc sống cuối tuần.
    public class PricingService {
        private readonly IAreaRepository areaRepo;
        private readonly ITableRepository tableRepo;
        private readonly IPricingSettingsRepository pricingSettingsRepo;

        public PricingService(IAreaRepository areaRepo, ITableRepository tableRepo,
                               IPricingSettingsRepository pricingSettingsRepo) {
            this.areaRepo = areaRepo;
            this.tableRepo = tableRepo;
            this.pricingSettingsRepo = pricingSettingsRepo;
        }

        public List<Area> ListAreas() => areaRepo.GetAll();

        public Area AddArea(string name, decimal zoneSurcharge) {
            var area = new Area(name, zoneSurcharge);
            areaRepo.Add(area);
            areaRepo.SaveChanges();
            return area;
        }

        public void UpdateArea(long areaId, string newName, decimal newZoneSurcharge) {
            Area area = areaRepo.GetById(areaId);
            if (area == null) throw new InvalidOperationException("Không tìm thấy khu vực.");
            area.UpdateInfo(newName, newZoneSurcharge);
            areaRepo.Update(area);
            areaRepo.SaveChanges();
        }

        public List<Table> ListTables() => tableRepo.GetAll();

        public Table AddTable(string name, long areaId) {
            Area area = areaRepo.GetById(areaId);
            if (area == null) throw new InvalidOperationException("Không tìm thấy khu vực.");
            var table = new Table(name, area);
            tableRepo.Add(table);
            tableRepo.SaveChanges();
            return table;
        }

        public void UpdateTable(long tableId, string newName, long newAreaId) {
            Table table = tableRepo.GetById(tableId);
            if (table == null) throw new InvalidOperationException("Không tìm thấy bàn.");
            Area newArea = areaRepo.GetById(newAreaId);
            if (newArea == null) throw new InvalidOperationException("Không tìm thấy khu vực.");
            table.UpdateInfo(newName, newArea);
            tableRepo.Update(table);
            tableRepo.SaveChanges();
        }

        public decimal GetLiveMusicSurcharge() => pricingSettingsRepo.Get().GetLiveMusicSurcharge();
        public bool IsLiveMusicEnabled() => pricingSettingsRepo.Get().IsLiveMusicEnabled();

        public void UpdateLiveMusicSurcharge(decimal amount, bool enabled) {
            PricingSettings settings = pricingSettingsRepo.Get();
            settings.UpdateLiveMusicSurcharge(amount, enabled);
            pricingSettingsRepo.Update(settings);
            pricingSettingsRepo.SaveChanges();
        }
    }
}
