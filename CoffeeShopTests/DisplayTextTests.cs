using Xunit.Abstractions;
using CoffeeShopModel;
using CoffeeShopWeb;

namespace CoffeeShopTests {

    // Giao diện tiếng Việt: không hiện tên enum / tên lớp tiếng Anh cho người dùng.
    public class DisplayTextTests {
        private readonly ITestOutputHelper output;

        public DisplayTextTests(ITestOutputHelper output) { this.output = output; }

        private void Check(string input, string expected, string actual) {
            output.WriteLine($"input: {input} | expected: {expected} | actual: {actual}");
            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData(OrderStatus.Draft, "Giỏ nháp")]
        [InlineData(OrderStatus.Waiting, "Chờ pha chế")]
        [InlineData(OrderStatus.Preparing, "Đang pha chế")]
        [InlineData(OrderStatus.Done, "Hoàn thành")]
        [InlineData(OrderStatus.Cancelled, "Đã hủy")]
        public void OrderStatus_IsShownInVietnamese(OrderStatus status, string expected) =>
            Check(status.ToString(), expected, Display.Status(status));

        [Theory]
        [InlineData("Manager", "Quản lý")]
        [InlineData("Cashier", "Thu ngân")]
        [InlineData("Barista", "Pha chế")]
        public void Role_IsShownInVietnamese(string role, string expected) =>
            Check(role, expected, Display.Role(role));

        [Theory]
        [InlineData("Drink", "Đồ uống")]
        [InlineData("Food", "Đồ ăn")]
        public void ProductType_IsShownInVietnamese(string type, string expected) =>
            Check(type, expected, Display.ProductType(type));
    }
}
