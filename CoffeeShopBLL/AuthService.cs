using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [2] Login, [3] Verify Account, [4] Forgot Password, [5] Logout
    public class AuthService {
        private readonly IStaffRepository staffRepo;

        public AuthService(IStaffRepository staffRepo) {
            this.staffRepo = staffRepo;
        }

        // Use Case Login + Verify Account: Staff.VerifyPassword() does the SHA-256 comparison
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

            return staff;
        }

        // Kiểm tra lại ở mỗi request: tài khoản bị khóa trong lúc đang đăng nhập phải mất quyền ngay.
        public bool IsStillActive(long staffId) => staffRepo.GetById(staffId)?.IsActive() == true;

        // Use Case Forgot Password: Staff.ResetPassword() re-hashes and stores the new password
        public void ForgotPassword(string userName, string newPassword, string confirmPassword) {
            if (string.IsNullOrWhiteSpace(userName))
                throw new ArgumentException("Vui lòng nhập Tên đăng nhập.");

            Staff staff = staffRepo.GetByUserName(userName);
            if (staff == null)
                throw new InvalidOperationException("Tên đăng nhập không tồn tại trên hệ thống.");

            if (newPassword != confirmPassword)
                throw new InvalidOperationException("Mật khẩu xác nhận không trùng khớp, vui lòng nhập lại.");

            staff.ResetPassword(newPassword); // throws if < 8 characters
            staffRepo.Update(staff);
            staffRepo.SaveChanges();
        }

        // Use Case [5] Logout — tách thành method riêng ở tầng BLL (theo sequence diagram
        // AccountAPI → SessionStore.clearSession) thay vì chỉ Session.Clear() ở Controller.
        public void Logout(long staffId) {
            // Hiện tại không có state phía server cần dọn ngoài session (không dùng refresh-token/DB session),
            // nhưng vẫn khai báo use case rõ ràng ở BLL để khớp với sequence diagram "Logout".
        }
    }
}
