using Microsoft.AspNetCore.Mvc;
using CoffeeShopBLL;
using CoffeeShopDAL;

namespace CoffeeShopWeb.Controllers {
    public class BaristaController : Controller {
        private readonly OrderService orderService;
        private readonly IProductRepository productRepo;

        public BaristaController(OrderService orderService, IProductRepository productRepo) {
            this.orderService = orderService;
            this.productRepo = productRepo;
        }

        private long BaristaId => long.Parse(HttpContext.Session.GetString("StaffId")!);

        private IActionResult? RequireBarista() {
            if (HttpContext.Session.GetString("Role") != "Barista")
                return RedirectToAction("Login", "Account");
            return null;
        }

        // Use Case [9] Process Order — FIFO
        public IActionResult Index() {
            var guard = RequireBarista(); if (guard != null) return guard;

            ViewBag.PrepList = orderService.ViewPrepList(BaristaId);
            ViewBag.Products = productRepo.GetAll();
            ViewBag.PollUrl = Url.Action("State", "Barista");
            ViewBag.PollVersion = orderService.GetBaristaStateVersion();
            return View();
        }

        // Cập nhật gần tức thời: trình duyệt hỏi mỗi giây, chỉ tải lại khi hàng đợi thật sự đổi.
        [HttpGet]
        public IActionResult State() {
            if (HttpContext.Session.GetString("Role") != "Barista") return Unauthorized();
            return Json(new { v = orderService.GetBaristaStateVersion() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Start(long orderId) {
            var guard = RequireBarista(); if (guard != null) return guard;
            try { orderService.StartPreparing(BaristaId, orderId); }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Complete(long orderId) {
            var guard = RequireBarista(); if (guard != null) return guard;
            try { orderService.CompletePreparing(BaristaId, orderId); }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Index");
        }

        // Hoàn tác đánh dấu "Done" trong vòng 5 giây
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Undo(long orderId) {
            var guard = RequireBarista(); if (guard != null) return guard;
            try { orderService.UndoComplete(BaristaId, orderId); }
            catch (Exception ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction("Index");
        }

        // Use Case [10] Emergency Lock Item — báo hết món khẩn cấp (khóa TẠM, khác với
        // "Ngừng kinh doanh" vĩnh viễn của Manager). Bị chặn nếu Manager đã ngừng kinh doanh món đó.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleLock(long productId) {
            var guard = RequireBarista(); if (guard != null) return guard;
            var product = productRepo.GetById(productId);
            try {
                if (product.IsTempLocked())
                    orderService.UnlockMenuItem(BaristaId, productId);
                else
                    orderService.LockMenuItem(BaristaId, productId);
            } catch (Exception ex) {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Index");
        }
    }
}
