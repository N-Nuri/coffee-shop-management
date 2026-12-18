# Triển khai Coffee Shop lên Render

Repo có sẵn `Dockerfile` và [`render.yaml`](../render.yaml). Việc tạo tài khoản và bấm deploy do chủ repo làm trên Render.

## 1. Chuẩn bị database PostgreSQL trống

Ứng dụng tự áp 8 Migration và nạp dữ liệu mẫu ở lần chạy đầu, nên chỉ cần một database trống.

**Cách A: Supabase (khuyên dùng, không hết hạn sau 30 ngày)**
1. Tạo project Supabase **mới** (đừng dùng lại project cũ đã từng chia sẻ mật khẩu).
2. Connect → **Session pooler**, lấy host, user, password.
3. Chuỗi kết nối:
   ```
   Host=<host-pooler>;Port=5432;Database=postgres;Username=postgres.<mã-dự-án>;Password=<mật-khẩu>;SSL Mode=Require;Trust Server Certificate=true
   ```

**Cách B: PostgreSQL của Render**
1. Render → New → PostgreSQL (gói Free), cùng region với web.
2. Chép Hostname, Port, Database, Username, Password (mục Internal) vào chuỗi:
   ```
   Host=<hostname>;Port=5432;Database=<database>;Username=<username>;Password=<password>;SSL Mode=Require;Trust Server Certificate=true
   ```
   Npgsql không đọc được dạng `postgres://...` của Render, phải viết lại theo dạng trên.
   Database free của Render có thời hạn, hãy xem điều kiện hiện hành trên Render.

## 2. Tạo web service

1. Render → New → **Blueprint** → chọn repo này. Render đọc `render.yaml`.
2. Điền biến `ConnectionStrings__DefaultConnection` bằng chuỗi ở bước 1.
3. Bấm Apply. Lần build đầu mất vài phút; xem tiến trình ở tab Logs.
4. Mở `https://n-nuri-coffee-shop.onrender.com` (đổi tên trong `render.yaml` nếu Render báo trùng). Trang đầu là đăng nhập; tài khoản dùng thử ở README.

## 3. Lưu ý

- Gói free ngủ sau khoảng 15 phút không có truy cập; lần mở đầu mất khoảng 1 phút.
- Địa chỉ công khai nên ai biết tài khoản mẫu trong README cũng đăng nhập được và sửa dữ liệu.
- Khi dịch vụ khởi động lại, người dùng phải đăng nhập lại (phiên lưu trong bộ nhớ).
