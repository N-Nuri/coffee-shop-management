using CoffeeShopModel;
using CoffeeShopDAL;

namespace CoffeeShopBLL {
    // Use Case [1] Manage Staff
    //
    // NOTE: Manager.RegisterCashier()/RegisterBarista() in the Model validate uniqueness
    // against an in-memory "staffList" cache that is intentionally NOT persisted to the
    // database (it exists for in-process/demo use of the Model on its own). Because a
    // Manager entity loaded fresh from the database always has an empty staffList, calling
    // those methods directly here would skip the real duplicate-username check.
    // This Service therefore performs the uniqueness check itself against the repository
    // (the real source of truth) and constructs Cashier/Barista directly via their public
    // constructors — which still go through Staff.HashPassword() for password hashing.
    public class StaffService {
        private readonly IStaffRepository staffRepo;

        public StaffService(IStaffRepository staffRepo) {
            this.staffRepo = staffRepo;
        }

        public List<Staff> GetAllStaff() {
            return staffRepo.GetAll();
        }

        // KHÔNG tự gán staffID bằng counter trong bộ nhớ — Database tự sinh (IDENTITY column).
        // Counter trong bộ nhớ sẽ reset về giá trị ban đầu mỗi khi app restart, gây đụng khóa
        // chính với các Staff đã có sẵn trong DB từ trước (đây là lỗi đã từng xảy ra thực tế).
        // confirmPassword = ô "Nhập lại mật khẩu" của form đăng ký (SRS 4.1.1, ngoại lệ 3.4); null nghĩa là
        // nơi gọi không có ô này (ví dụ dữ liệu mẫu) nên bỏ qua bước đối chiếu.
        public Cashier RegisterCashier(string fullName, string userName, string password, string? confirmPassword = null) {
            EnsureFullName(fullName);
            EnsurePasswordsMatch(password, confirmPassword);
            EnsureUserNameIsUnique(userName);
            var cashier = new Cashier(fullName, userName, password);
            staffRepo.Add(cashier);
            staffRepo.SaveChanges();
            return cashier;
        }

        public Barista RegisterBarista(string fullName, string userName, string password, string? confirmPassword = null) {
            EnsureFullName(fullName);
            EnsurePasswordsMatch(password, confirmPassword);
            EnsureUserNameIsUnique(userName);
            var barista = new Barista(fullName, userName, password);
            staffRepo.Add(barista);
            staffRepo.SaveChanges();
            return barista;
        }

        // Sửa thông tin hoặc reset mật khẩu cho 1 Staff đã có
        public void UpdateStaffInfo(long staffId, string newFullName, string newPassword) {
            Staff staff = staffRepo.GetById(staffId);
            if (staff == null)
                throw new InvalidOperationException("Không tìm thấy nhân viên.");

            if (!string.IsNullOrWhiteSpace(newFullName))
                staff.UpdateFullName(newFullName);

            if (!string.IsNullOrWhiteSpace(newPassword))
                staff.ResetPassword(newPassword);

            staffRepo.Update(staff);
            staffRepo.SaveChanges();
        }

        // Khóa tài khoản (Soft Delete — không cho đăng nhập, vẫn giữ bản ghi).
        // actingStaffId = người đang thao tác: Quản lý không được tự khóa chính mình (SRS 5.3.3), nếu không
        // toàn bộ hệ thống sẽ mất quyền quản trị.
        public void LockStaff(long staffId, long actingStaffId) {
            if (staffId == actingStaffId)
                throw new InvalidOperationException("Quản lý không thể tự khóa tài khoản của chính mình.");
            Staff staff = staffRepo.GetById(staffId);
            if (staff == null)
                throw new InvalidOperationException("Không tìm thấy nhân viên.");
            staff.Lock();
            staffRepo.Update(staff);
            staffRepo.SaveChanges();
        }

        // Mở khóa lại tài khoản
        public void UnlockStaff(long staffId) {
            Staff staff = staffRepo.GetById(staffId);
            if (staff == null)
                throw new InvalidOperationException("Không tìm thấy nhân viên.");
            staff.Unlock();
            staffRepo.Update(staff);
            staffRepo.SaveChanges();
        }

        // Form gửi ô chỉ có khoảng trắng lên thành null, nếu không chặn ở đây sẽ thành lỗi khó hiểu của database.
        private static void EnsureFullName(string fullName) {
            if (string.IsNullOrWhiteSpace(fullName))
                throw new ArgumentException("Họ tên không được để trống.");
        }

        private static void EnsurePasswordsMatch(string password, string? confirmPassword) {
            if (confirmPassword != null && password != confirmPassword)
                throw new InvalidOperationException("Mật khẩu nhập lại không khớp.");
        }

        private void EnsureUserNameIsUnique(string userName) {
            if (string.IsNullOrWhiteSpace(userName))
                throw new ArgumentException("Vui lòng nhập đầy đủ thông tin.");
            if (userName.Any(char.IsWhiteSpace))   // SRS 5.7.2: username không được chứa khoảng trắng
                throw new ArgumentException("Username không được chứa khoảng trắng.");
            if (staffRepo.GetByUserName(userName) != null)
                throw new InvalidOperationException(
                    "Username này đã có trong hệ thống vui lòng nhập Username khác.");
        }
    }
}
