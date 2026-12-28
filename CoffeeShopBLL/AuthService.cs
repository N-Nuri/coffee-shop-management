using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [2] Login, [3] Verify Account, [5] Logout
    // [4] Forgot Password: không tự đặt lại được; Quản lý đặt mật khẩu mới ở trang Nhân sự (StaffService.UpdateStaffInfo).
    public class AuthService {
        private readonly IStaffRepository staffRepo;

        public AuthService(IStaffRepository staffRepo) {
            this.staffRepo = staffRepo;
        }

        // Use Case Login + Verify Account: Staff.VerifyPassword() does the password comparison
        public Staff Login(string userName, string password) {
            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Yêu cầu nhập đầy đủ Tên đăng nhập và Mật khẩu.");

            Staff staff = staffRepo.GetByUserName(userName);
            if (staff == null)
                throw new InvalidOperationException("Tên đăng nhập không tồn tại. Liên hệ Quản lý để được cấp tài khoản.");

            if (!staff.VerifyPassword(password))
                throw new InvalidOperationException("Tên đăng nhập hoặc mật khẩu chưa chính xác.");

            if (!staff.IsActive())
                throw new InvalidOperationException("Tài khoản đã bị khóa. Liên hệ Quản lý để được hỗ trợ.");

            // Lúc này mới có mật khẩu gốc trong tay: chuyển tài khoản còn lưu kiểu cũ sang kiểu mới.
            if (staff.UpgradePasswordHash(password)) {
                staffRepo.Update(staff);
                staffRepo.SaveChanges();
            }

            return staff;
        }

        // Kiểm tra lại ở mỗi request: tài khoản bị khóa trong lúc đang đăng nhập phải mất quyền ngay.
        public bool IsStillActive(long staffId) => staffRepo.GetById(staffId)?.IsActive() == true;

        // Use Case [5] Logout — tách thành method riêng ở tầng BLL (theo sequence diagram
        // AccountAPI → SessionStore.clearSession) thay vì chỉ Session.Clear() ở Controller.
        public void Logout(long staffId) {
            // Hiện tại không có state phía server cần dọn ngoài session (không dùng refresh-token/DB session),
            // nhưng vẫn khai báo use case rõ ràng ở BLL để khớp với sequence diagram "Logout".
        }
    }
}
