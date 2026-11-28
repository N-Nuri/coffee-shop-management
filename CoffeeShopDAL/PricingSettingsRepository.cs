using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class PricingSettingsRepository : IPricingSettingsRepository {
        private readonly CoffeeShopDbContext context;

        public PricingSettingsRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public PricingSettings Get() {
            PricingSettings settings = context.PricingSettings
                .OrderBy(s => EF.Property<long>(s, "id"))
                .FirstOrDefault();

            if (settings == null) {
                settings = new PricingSettings();
                context.PricingSettings.Add(settings);
                context.SaveChanges();
            }
            return settings;
        }

        public void Update(PricingSettings settings) {
            if (context.Entry(settings).State == EntityState.Detached)
                context.PricingSettings.Update(settings);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
