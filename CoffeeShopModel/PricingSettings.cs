///////////////////////////////////////////////////////////
//  PricingSettings.cs
//  Cấu hình giá chung của quán — hiện chỉ có phụ thu giờ nhạc sống cuối tuần.
//  Luôn chỉ có ĐÚNG 1 dòng trong bảng (singleton theo quy ước, xem PricingSettingsRepository.Get()).
///////////////////////////////////////////////////////////

using System;

namespace CoffeeShopModel {
    public class PricingSettings {

        private long    id;
        private decimal liveMusicSurcharge; // phụ thu cố định (VNĐ) khi đơn rơi vào giờ nhạc sống
        private bool    liveMusicEnabled;    // Manager bật/tắt theo từng tuần — có tuần có nhạc sống, có tuần không

        public PricingSettings() {
            // id = 0 mặc định — để Database tự sinh (IDENTITY column).
            liveMusicSurcharge = 0;
            liveMusicEnabled = true;
        }

        // Cập nhật cả số tiền phụ thu VÀ trạng thái bật/tắt trong 1 lần lưu (cùng 1 form trên UI).
        public void UpdateLiveMusicSurcharge(decimal amount, bool enabled) {
            if (amount < 0)
                throw new ArgumentException("Phụ thu giờ nhạc sống không được âm.");
            liveMusicSurcharge = amount;
            liveMusicEnabled = enabled;
        }

        // Getters
        public long    GetId()                 => id;
        public decimal GetLiveMusicSurcharge()  => liveMusicSurcharge;
        public bool    IsLiveMusicEnabled()     => liveMusicEnabled;

        // Số tiền phụ thu THỰC TẾ sẽ áp dụng nếu đơn rơi đúng khung giờ nhạc sống — bằng 0 khi
        // Manager đã tắt (dù vẫn còn khung giờ Thứ 7/CN 19h-22h theo lịch cố định).
        public decimal GetEffectiveLiveMusicSurcharge() => liveMusicEnabled ? liveMusicSurcharge : 0m;

    }//end PricingSettings
}//end namespace CoffeeShopModel
