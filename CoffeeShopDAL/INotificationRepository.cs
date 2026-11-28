using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface INotificationRepository {
        void Add(Notification notification);
        List<Notification> GetAll();
        List<Notification> GetByRecipient(string role);
        Notification GetById(long notificationId);
        void Update(Notification notification);
        void SaveChanges();
    }
}
