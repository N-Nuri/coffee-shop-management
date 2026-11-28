using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // Quy tắc nhân sự trong SRS: 5.3.3 (Quản lý không tự khóa mình), 5.7.2 (username không có khoảng trắng),
    // 4.1.1 ngoại lệ 3.4 (nhập lại mật khẩu phải khớp).
    public class StaffRulesTests : IDisposable {
        private readonly SqliteConnection connection;
        private readonly CoffeeShopDbContext context;
        private readonly StaffRepository staffRepo;
        private readonly StaffService staffService;
        private readonly AuthService authService;
        private readonly Manager manager;

        public StaffRulesTests() {
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            context = new CoffeeShopDbContext(new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options);
            context.Database.EnsureCreated();
            staffRepo = new StaffRepository(context);
            staffService = new StaffService(staffRepo);
            authService = new AuthService(staffRepo);
            manager = new Manager(1, "Quản lý", "admin", "Admin@123");
            staffRepo.Add(manager);
            staffRepo.SaveChanges();
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        // ───────── Không tự khóa chính mình ─────────

        [Fact]
        public void LockStaff_ManagerLockingThemself_IsRefused_AndStillAbleToLogin() {
            var ex = Assert.Throws<InvalidOperationException>(() => staffService.LockStaff(manager.GetStaffID(), manager.GetStaffID()));
            Assert.Contains("tự khóa", ex.Message);

            Assert.True(staffRepo.GetById(manager.GetStaffID()).IsActive());
            Assert.Equal("Quản lý", authService.Login("admin", "Admin@123").GetFullName());   // vẫn đăng nhập được
        }

        [Fact]
        public void LockStaff_ManagerLockingAnotherStaff_Works_ThenUnlockWorks() {
            var cashier = staffService.RegisterCashier("Thu ngân", "cashier01", "Cashier@123");

            staffService.LockStaff(cashier.GetStaffID(), manager.GetStaffID());
            Assert.False(staffRepo.GetById(cashier.GetStaffID()).IsActive());
            Assert.Throws<InvalidOperationException>(() => authService.Login("cashier01", "Cashier@123"));   // bị chặn đăng nhập

            staffService.UnlockStaff(cashier.GetStaffID());
            Assert.True(staffRepo.GetById(cashier.GetStaffID()).IsActive());
            Assert.Equal("cashier01", authService.Login("cashier01", "Cashier@123").GetUserName());
        }

        [Fact]
        public void LockStaff_UnknownStaff_Throws() {
            Assert.Throws<InvalidOperationException>(() => staffService.LockStaff(99999, manager.GetStaffID()));
        }

        // ───────── Username không có khoảng trắng ─────────

        [Theory]
        [InlineData("thu ngan")]
        [InlineData("thungan ")]
        [InlineData(" thungan")]
        [InlineData("thu\tngan")]
        public void RegisterCashier_UsernameWithWhitespace_IsRefused_AndNotSaved(string userName) {
            var ex = Assert.Throws<ArgumentException>(() => staffService.RegisterCashier("Thu ngân", userName, "Cashier@123"));
            Assert.Contains("khoảng trắng", ex.Message);
            Assert.Null(staffRepo.GetByUserName(userName));
        }

        [Fact]
        public void RegisterBarista_UsernameWithWhitespace_IsRefused() {
            Assert.Throws<ArgumentException>(() => staffService.RegisterBarista("Pha chế", "pha che", "Barista@123"));
        }

        [Fact]
        public void RegisterCashier_UsernameWithoutWhitespace_StillAccepted_IncludingSymbols() {
            var c = staffService.RegisterCashier("Thu ngân", "thu_ngan-01.a", "Cashier@123");
            Assert.NotNull(staffRepo.GetByUserName("thu_ngan-01.a"));
            Assert.Equal("thu_ngan-01.a", c.GetUserName());
        }

        [Fact]
        public void ManagerModel_RegisterWithWhitespaceUsername_IsRefused() {
            Assert.Throws<ArgumentException>(() => manager.RegisterCashier(5, "Thu ngân", "thu ngan", "Cashier@123"));
        }

        // ───────── Nhập lại mật khẩu ─────────

        [Fact]
        public void RegisterCashier_ConfirmPasswordMismatch_IsRefused_AndNotSaved() {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                staffService.RegisterCashier("Thu ngân", "cashier01", "Cashier@123", "Cashier@124"));
            Assert.Equal("Mật khẩu nhập lại không khớp.", ex.Message);
            Assert.Null(staffRepo.GetByUserName("cashier01"));
        }

        [Fact]
        public void RegisterBarista_ConfirmPasswordMismatch_IsRefused() {
            Assert.Throws<InvalidOperationException>(() =>
                staffService.RegisterBarista("Pha chế", "barista01", "Barista@123", ""));   // để trống ô nhập lại
        }

        [Fact]
        public void Register_ConfirmPasswordMatches_Works_AndLoginUsesThatPassword() {
            staffService.RegisterCashier("Thu ngân", "cashier01", "Cashier@123", "Cashier@123");
            Assert.Equal("Thu ngân", authService.Login("cashier01", "Cashier@123").GetFullName());
        }

        [Fact]
        public void Register_WithoutConfirmField_StillWorks_ForCallersThatHaveNone() {
            staffService.RegisterCashier("Thu ngân", "cashier01", "Cashier@123");              // dữ liệu mẫu, test cũ
            staffService.RegisterBarista("Pha chế", "barista01", "Barista@123");
            Assert.NotNull(staffRepo.GetByUserName("barista01"));
        }

        [Fact]
        public void Register_MatchingButShortPassword_IsStillRefused_ByTheMinimumLengthRule() {
            Assert.Throws<ArgumentException>(() => staffService.RegisterCashier("Thu ngân", "cashier01", "123", "123"));
            Assert.Null(staffRepo.GetByUserName("cashier01"));
        }

        [Fact]
        public void Register_DuplicateUserName_IsStillRefused() {
            staffService.RegisterCashier("Thu ngân", "cashier01", "Cashier@123", "Cashier@123");
            Assert.Throws<InvalidOperationException>(() =>
                staffService.RegisterBarista("Người khác", "cashier01", "Barista@123", "Barista@123"));
        }
    }
}
