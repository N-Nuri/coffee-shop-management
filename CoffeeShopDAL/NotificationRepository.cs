using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class NotificationRepository : INotificationRepository {
        private readonly CoffeeShopDbContext context;

        public NotificationRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public void Add(Notification notification) {
            context.Notifications.Add(notification);
        }

        public List<Notification> GetAll() {
            return context.Notifications.ToList();
        }

        // recipientRole is "Cashier" | "Barista" | "Manager" | "All"
        public List<Notification> GetByRecipient(string role) {
            return context.Notifications
                .Where(n => EF.Property<string>(n, "recipientRole") == role
                         || EF.Property<string>(n, "recipientRole") == "All")
                .OrderByDescending(n => EF.Property<DateTime>(n, "createdAt"))
                .ToList();
        }

        public Notification GetById(long notificationId) {
            return context.Notifications.FirstOrDefault(n => EF.Property<long>(n, "notificationID") == notificationId);
        }

        public void Update(Notification notification) {
            if (context.Entry(notification).State == EntityState.Detached)
                context.Notifications.Update(notification);
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
