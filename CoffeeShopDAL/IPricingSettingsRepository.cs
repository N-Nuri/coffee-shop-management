using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IPricingSettingsRepository {
        // Trả về dòng cấu hình duy nhất; nếu DB chưa có dòng nào (lần chạy đầu tiên / test),
        // tự tạo 1 dòng mặc định (LiveMusicSurcharge = 0) rồi trả về.
        PricingSettings Get();
        void Update(PricingSettings settings);
        void SaveChanges();
    }
}
