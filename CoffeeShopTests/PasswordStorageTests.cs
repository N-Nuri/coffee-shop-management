using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using CoffeeShopModel;
using CoffeeShopDAL;
using CoffeeShopBLL;

namespace CoffeeShopTests {

    // Mật khẩu lưu bằng PBKDF2 có salt riêng cho từng tài khoản. Tài khoản tạo từ trước (SHA-256 không salt)
    // vẫn đăng nhập được và được chuyển sang cách lưu mới ngay trong lần đăng nhập đó.
    public class PasswordStorageTests : IDisposable {
        private const string Password = "Cashier@123";
        private readonly ITestOutputHelper output;
        private readonly SqliteConnection connection;
        private readonly DbContextOptions<CoffeeShopDbContext> options;
        private readonly CoffeeShopDbContext context;
        private readonly AuthService authService;
        private readonly Cashier cashier;

        public PasswordStorageTests(ITestOutputHelper output) {
            this.output = output;
            connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            options = new DbContextOptionsBuilder<CoffeeShopDbContext>().UseSqlite(connection).Options;
            context = new CoffeeShopDbContext(options);
            context.Database.EnsureCreated();
            var staffRepo = new StaffRepository(context);
            cashier = new StaffService(staffRepo).RegisterCashier("Thu ngân A", "cashierA", Password);
            authService = new AuthService(staffRepo);
        }

        public void Dispose() { context.Dispose(); connection.Dispose(); }

        private void Check(string input, object expected, object actual) {
            output.WriteLine($"input: {input} | expected: {expected} | actual: {actual}");
            Assert.Equal(expected, actual);
        }

        /// <summary>Đọc thẳng từ database bằng context khác, để chắc chắn giá trị đã được lưu.</summary>
        private string Stored() {
            using var fresh = new CoffeeShopDbContext(options);
            var staff = fresh.Set<Staff>().Single(s => EF.Property<string>(s, "userName") == "cashierA");
            return fresh.Entry(staff).Property<string>("passwordHash").CurrentValue!;
        }

        /// <summary>Đưa tài khoản về đúng dạng mà bản cũ của phần mềm đã lưu: SHA-256 viết dạng hex.</summary>
        private string MakeLegacy() {
            string legacy = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Password))).ToLowerInvariant();
            context.Entry(cashier).Property<string>("passwordHash").CurrentValue = legacy;
            context.SaveChanges();
            return legacy;
        }

        [Fact]
        public void SamePassword_IsStoredDifferentlyEveryTime() {
            string first = Staff.HashPassword(Password), second = Staff.HashPassword(Password);
            Check($"băm \"{Password}\" hai lần", "khác nhau", first == second ? "giống nhau" : "khác nhau");
        }

        [Fact]
        public void NewAccount_IsStoredWithPbkdf2AndItsOwnSalt() {
            string[] parts = Stored().Split('$');
            Check("tài khoản mới", "pbkdf2-sha256$600000, 4 phần", $"{string.Join('$', parts.Take(2))}, {parts.Length} phần");
        }

        [Fact]
        public void CorrectPasswordLogsIn_WrongPasswordIsRejected() {
            Check(Password, cashier.GetStaffID(), authService.Login("cashierA", Password).GetStaffID());
            Check("Cashier@124", false, cashier.VerifyPassword("Cashier@124"));
        }

        [Fact]
        public void LegacyAccount_StillLogsIn_AndIsUpgraded() {
            string legacy = MakeLegacy();
            authService.Login("cashierA", Password);
            string upgraded = Stored();
            Check($"đăng nhập tài khoản cũ ({legacy[..12]}…)", "pbkdf2-sha256", upgraded.Split('$')[0]);
            Check("đăng nhập lại sau khi chuyển", cashier.GetStaffID(), authService.Login("cashierA", Password).GetStaffID());
            Check("lần đăng nhập sau không ghi lại nữa", upgraded, Stored());
        }

        [Fact]
        public void LegacyAccount_WrongPassword_IsRejectedAndLeftAsIs() {
            string legacy = MakeLegacy();
            Assert.Throws<InvalidOperationException>(() => authService.Login("cashierA", "Cashier@124"));
            Check("sai mật khẩu trên tài khoản cũ", legacy, Stored());
        }

        [Fact]
        public void LockedLegacyAccount_IsNotUpgraded() {
            string legacy = MakeLegacy();
            cashier.Lock();
            context.SaveChanges();
            Assert.Throws<InvalidOperationException>(() => authService.Login("cashierA", Password));
            Check("tài khoản cũ đang bị khóa", legacy, Stored());
        }

        [Theory]
        [InlineData("pbkdf2-sha256$abc$xx$yy")]
        [InlineData("pbkdf2-sha256$600000$không-phải-base64$yy")]
        [InlineData("pbkdf2-sha256$600000")]
        [InlineData("")]
        public void DamagedStoredValue_RejectsThePasswordWithoutCrashing(string damaged) {
            context.Entry(cashier).Property<string>("passwordHash").CurrentValue = damaged;
            Check($"giá trị hỏng \"{damaged}\"", false, cashier.VerifyPassword(Password));
        }
    }
}
