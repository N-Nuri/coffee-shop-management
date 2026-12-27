# Đóng gói ứng dụng ASP.NET Core (.NET 10) để chạy trên Render hoặc bất kỳ nơi nào có Docker.
# Build từ thư mục gốc của repo:
#   docker build -t coffee-shop .
# KHÔNG chứa bí mật nào: chuỗi kết nối truyền lúc chạy qua biến môi trường ConnectionStrings__DefaultConnection.

# ---- Giai đoạn 1: biên dịch ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Chép riêng các file .csproj trước để lớp `dotnet restore` được cache khi chỉ sửa code
COPY CoffeeShopModel/CoffeeShopModel.csproj CoffeeShopModel/
COPY CoffeeShopDAL/CoffeeShopDAL.csproj CoffeeShopDAL/
COPY CoffeeShopBLL/CoffeeShopBLL.csproj CoffeeShopBLL/
COPY CoffeeShopWeb/CoffeeShopWeb.csproj CoffeeShopWeb/
RUN dotnet restore CoffeeShopWeb/CoffeeShopWeb.csproj

COPY CoffeeShopModel CoffeeShopModel
COPY CoffeeShopDAL CoffeeShopDAL
COPY CoffeeShopBLL CoffeeShopBLL
COPY CoffeeShopWeb CoffeeShopWeb
RUN dotnet publish CoffeeShopWeb/CoffeeShopWeb.csproj -c Release -o /app/publish --no-restore

# ---- Giai đoạn 2: chỉ chạy ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .

# Program.cs mặc định coi là Development nếu không đặt biến này, nên phải đặt rõ khi chạy thật.
ENV ASPNETCORE_ENVIRONMENT=Production

# Giờ Việt Nam. Máy chủ mặc định chạy giờ UTC, lệch 7 tiếng: sai giờ trên đơn, sai khung phụ thu nhạc sống
# (19h-22h) và sai "doanh thu hôm nay".
ENV TZ=Asia/Ho_Chi_Minh

# Render đặt biến PORT (mặc định 10000); ASP.NET Core không tự đọc biến này nên gán vào ASPNETCORE_URLS.
EXPOSE 10000
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000} exec dotnet CoffeeShopWeb.dll"]
