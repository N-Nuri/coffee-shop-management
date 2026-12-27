using Microsoft.AspNetCore.Mvc;
using CoffeeShopBLL;

namespace CoffeeShopWeb.Controllers {
    public class AccountController : Controller {
        private readonly AuthService authService;

        public AccountController(AuthService authService) {
            this.authService = authService;
        }

        [HttpGet]
        public IActionResult Login() {
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("Role")))
                return RedirectToRoleHome(HttpContext.Session.GetString("Role"));
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Login(string userName, string password) {
            try {
                var staff = authService.Login(userName, password);
                string role = staff.GetType().Name; // "Cashier" | "Barista" | "Manager"

                HttpContext.Session.SetString("StaffId", staff.GetStaffID().ToString());
                HttpContext.Session.SetString("FullName", staff.GetFullName());
                HttpContext.Session.SetString("Role", role);

                return RedirectToRoleHome(role);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                return View();
            }
        }

        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ForgotPassword(string userName, string newPassword, string confirmPassword) {
            try {
                authService.ForgotPassword(userName, newPassword, confirmPassword);
                TempData["Success"] = "Thay đổi mật khẩu thành công. Vui lòng đăng nhập lại.";
                return RedirectToAction("Login");
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                return View();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout() {
            var staffIdStr = HttpContext.Session.GetString("StaffId");
            if (long.TryParse(staffIdStr, out long staffId))
                authService.Logout(staffId);
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        private IActionResult RedirectToRoleHome(string? role) {
            return role switch {
                "Cashier" => RedirectToAction("Index", "Cashier"),
                "Barista" => RedirectToAction("Index", "Barista"),
                "Manager" => RedirectToAction("Staff", "Manager"),
                _ => RedirectToAction("Login")
            };
        }
    }
}
