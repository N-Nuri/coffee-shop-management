using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using CoffeeShopWeb.Models;

namespace CoffeeShopWeb.Controllers;

public class HomeController : Controller
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    // Trang hiện ra khi máy chủ trả mã lỗi mà không có nội dung (đường dẫn sai, yêu cầu không hợp lệ...).
    public IActionResult Status(int code) => View(code);
}
