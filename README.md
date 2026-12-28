# Coffee Shop Management System

[![CI](https://github.com/N-Nuri/coffee-shop-management/actions/workflows/ci.yml/badge.svg)](https://github.com/N-Nuri/coffee-shop-management/actions/workflows/ci.yml)

Đồ án môn **IT Project** - HCMC University of Technology and Engineering, Faculty of Advanced Education.

- Dự án cá nhân, thực hiện bởi: Nguyen Khoi Nguyen

Hệ thống quản lý quán cà phê nội bộ cho ba vai trò **Thu ngân (Cashier)**, **Pha chế (Barista)** và **Quản lý (Manager)**: gọi món theo bàn, thanh toán có phụ thu khu vực và phụ thu giờ nhạc sống, hàng đợi pha chế FIFO, trừ kho tự động theo công thức, hủy đơn lưu vết (Soft Delete), kết ca đối chiếu tiền mặt, báo cáo doanh thu.

## Ảnh chụp

| Thu ngân: sơ đồ bàn | Thu ngân: giỏ hàng |
|---|---|
| ![Sơ đồ bàn](docs/screenshots/02-so-do-ban.png) | ![Giỏ hàng](docs/screenshots/03-gio-hang.png) |

| Pha chế: hàng đợi | Quản lý: tồn kho |
|---|---|
| ![Hàng đợi pha chế](docs/screenshots/04-pha-che.png) | ![Tồn kho](docs/screenshots/06-kho.png) |

| Quản lý: báo cáo doanh thu | Đăng nhập |
|---|---|
| ![Báo cáo](docs/screenshots/05-bao-cao.png) | ![Đăng nhập](docs/screenshots/01-dang-nhap.png) |

## Cấu trúc mã nguồn

| Project | Vai trò |
|---|---|
| `CoffeeShopModel` | Lớp Model: class nghiệp vụ và các quy tắc (Order, Staff, Product, Ingredient...) |
| `CoffeeShopDAL` | Truy cập dữ liệu: `CoffeeShopDbContext`, Repository, 8 Migration (Entity Framework Core + PostgreSQL) |
| `CoffeeShopBLL` | Lớp nghiệp vụ: 7 Service (Auth, Staff, Order, Stock, Report, Notification, Pricing) |
| `CoffeeShopWeb` | Giao diện ASP.NET Core MVC: Controller, View Razor, `Program.cs`, dữ liệu mẫu |
| `CoffeeShopTests` | 181 bài kiểm thử tự động (xUnit + SQLite trong bộ nhớ) |

Kiến trúc 3 lớp: `Web -> BLL -> DAL -> Model` (Model không phụ thuộc lớp nào).

## Yêu cầu

- **.NET 10 SDK** (kiểm tra bằng `dotnet --version`, kết quả bắt đầu bằng `10.`)
- **PostgreSQL** (bản 14 trở lên) chạy trên máy hoặc trên cloud (ví dụ Supabase)
- Visual Studio 2022 bản mới (mở được file `.slnx`) hoặc chỉ cần dòng lệnh `dotnet`

## Cách chạy

**1. Chuẩn bị database.** Tạo một database PostgreSQL trống, ví dụ tên `coffeeshop`. Không cần tạo bảng: ứng dụng tự áp 8 Migration và nạp dữ liệu mẫu ở lần chạy đầu.

**2. Điền chuỗi kết nối** trong `CoffeeShopWeb/appsettings.json`, mục `ConnectionStrings:DefaultConnection`. Ví dụ PostgreSQL trên máy:

```
Host=localhost;Port=5432;Database=coffeeshop;Username=postgres;Password=MAT_KHAU_CUA_BAN;SSL Mode=Disable
```

Nếu dùng Supabase, lấy chuỗi ở mục Connect > Session pooler và dùng `SSL Mode=Require;Trust Server Certificate=true`.

Có thể truyền chuỗi kết nối bằng biến môi trường thay cho file: `ConnectionStrings__DefaultConnection`.

**3. Chạy ứng dụng** (từ thư mục gốc của repo):

```
dotnet run --project CoffeeShopWeb --urls http://localhost:5072
```

Mở trình duyệt: http://localhost:5072 (trang đầu là đăng nhập). Lần chạy đầu mất vài giây để tạo bảng và dữ liệu mẫu.

## Tài khoản dùng thử (dữ liệu mẫu tự tạo ở lần chạy đầu)

| Vai trò | Tên đăng nhập | Mật khẩu |
|---|---|---|
| Quản lý | `admin` | `Admin@123` |
| Thu ngân | `cashier01` | `Cashier@123` |
| Pha chế | `barista01` | `Barista@123` |

Trang đăng nhập không hiển thị gợi ý tài khoản, nên dùng bảng trên để đăng nhập. Có thể tạo thêm thu ngân/pha chế ở trang **Nhân sự** của Quản lý.

Dữ liệu mẫu gồm 8 bàn thuộc hai khu vực (Sân vườn, Phòng lạnh), 12 nguyên liệu, 6 món có công thức và 2 đơn mẫu. Quản lý có thể đổi phụ thu từng khu vực ở trang **Khu vực & Bàn**.

## Gợi ý để xem nhanh một ca bán hàng

1. Mở hai cửa sổ trình duyệt (một cửa sổ thường, một cửa sổ ẩn danh).
2. Cửa sổ 1 đăng nhập Thu ngân: **Chọn bàn**, thêm món (thử thêm cùng một món hai lần, một lần có ghi chú), nhập tiền khách đưa rồi thanh toán.
3. Cửa sổ 2 đăng nhập Pha chế: thấy đơn trong hàng đợi, bấm **Bắt đầu pha chế** rồi **Hoàn thành**.
4. Thu ngân mở **Đơn hàng trong ca**, thử **Hủy đơn** (bắt buộc nhập lý do), rồi mở **Báo cáo kết ca**.
5. Quản lý xem **Báo cáo** (biểu đồ doanh thu theo ngày/tuần/tháng, nguyên liệu tiêu hao, món bán chạy, phiếu kết ca).

Phụ thu giờ nhạc sống chỉ áp dụng Thứ 7 và Chủ nhật từ 19:00 đến 22:00 (Quản lý bật/tắt được); các test giá trị biên của khung giờ này nằm trong `CoffeeShopTests/PricingTests.cs`.

## Chạy kiểm thử

```
dotnet test CoffeeShopSolution.slnx
```

Các test dùng SQLite trong bộ nhớ nên không cần PostgreSQL. Kết quả mong đợi: 181 test đạt.

## Các chức năng bổ sung theo SRS

- **Hủy đơn hoàn lại nguyên liệu**: hủy đơn đã thanh toán sẽ cộng lại đúng lượng nguyên liệu đã trừ.
- **Chống thao tác đồng thời**: tồn kho dùng khóa lạc quan (concurrency token); cơ sở dữ liệu có chỉ mục duy nhất `IX_Orders_ActiveTable` nên một bàn không thể có hai đơn đang xử lý cùng lúc.
- **Đồng bộ gần thời gian thực**: màn hình Thu ngân và Pha chế hỏi trạng thái mỗi 1 giây và chỉ tải lại khi có thay đổi.
- **Đơn hàng**: tìm kiếm không phân biệt dấu (mã đơn, bàn, khu vực, trạng thái) và phân trang Trước/Sau; tìm món khi gọi; chọn size, mức đá, mức đường, topping cho đồ uống.
- **Báo cáo Quản lý**: biểu đồ doanh thu theo ngày/tuần/tháng, lọc theo thu ngân, nguyên liệu tiêu hao ước tính, món bán chạy.
- **Nhân viên**: nhập lại mật khẩu khi đăng ký, username không có khoảng trắng, Quản lý không tự khóa tài khoản của mình.
- **Mật khẩu**: băm PBKDF2-SHA256 với salt riêng cho từng tài khoản; tài khoản tạo từ bản cũ tự chuyển sang cách lưu này ở lần đăng nhập kế tiếp.

## Hạn chế đã biết

- Đồng bộ dùng polling 1 giây (độ trễ khoảng 1 đến 2 giây), không dùng SignalR/WebSocket.
- Topping là danh sách cố định, miễn phí (chưa có giá riêng và chưa trừ kho theo topping).
- Nguyên liệu tiêu hao và lượng hoàn kho khi hủy được tính theo công thức hiện hành, nên sửa công thức sau khi bán sẽ làm số liệu lệch.
- Chưa có ô nhập "Mã nhân viên" khi đăng ký (hệ thống tự cấp mã) và chưa có chức năng xóa tài khoản (chỉ khóa/mở khóa).
- Khác SRS: không có trang Quên mật khẩu công khai (ai biết tên đăng nhập cũng đổi được mật khẩu). Quản lý đặt lại mật khẩu cho nhân viên ở trang **Nhân sự**; riêng tài khoản Quản lý chưa có cách khôi phục trên giao diện.
- Ứng dụng chưa triển khai lên hosting.
