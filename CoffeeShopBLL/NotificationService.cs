using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [6] View Notifications
    public class NotificationService {
        private readonly IStaffRepository staffRepo;
        private readonly INotificationRepository notificationRepo;

        public NotificationService(IStaffRepository staffRepo, INotificationRepository notificationRepo) {
            this.staffRepo = staffRepo;
            this.notificationRepo = notificationRepo;
        }

        // Lấy thông báo theo vai trò của Staff (recipientRole = role hoặc "All")
        public List<Notification> ViewNotifications(long staffId) {
            Staff staff = staffRepo.GetById(staffId);
            if (staff == null)
                throw new InvalidOperationException("Không tìm thấy nhân viên.");

            string role = staff.GetType().Name; // "Cashier" | "Barista" | "Manager"
            return notificationRepo.GetByRecipient(role);
        }

        // Notification.MarkAsRead() — đánh dấu đã đọc khi Staff mở chi tiết 1 thông báo
        public void MarkAsRead(long notificationId) {
            Notification notification = notificationRepo.GetById(notificationId);
            if (notification == null)
                throw new InvalidOperationException("Không tìm thấy thông báo.");

            notification.MarkAsRead();
            notificationRepo.Update(notification);
            notificationRepo.SaveChanges();
        }
    }
}
