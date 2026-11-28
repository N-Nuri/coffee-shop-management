using Microsoft.AspNetCore.Mvc;
using CoffeeShopBLL;

namespace CoffeeShopWeb.Controllers {
    public class NotificationController : Controller {
        private readonly NotificationService notificationService;

        public NotificationController(NotificationService notificationService) {
            this.notificationService = notificationService;
        }

        private long StaffId => long.Parse(HttpContext.Session.GetString("StaffId")!);

        private IActionResult? RequireLogin() {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("Role")))
                return RedirectToAction("Login", "Account");
            return null;
        }

        // Use Case [6] View Notifications
        public IActionResult Index() {
            var guard = RequireLogin(); if (guard != null) return guard;

            try {
                ViewBag.Notifications = notificationService.ViewNotifications(StaffId);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
                ViewBag.Notifications = new List<CoffeeShopModel.Notification>();
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkAsRead(long notificationId) {
            var guard = RequireLogin(); if (guard != null) return guard;

            try {
                notificationService.MarkAsRead(notificationId);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Index");
        }
    }
}
