namespace CoffeeShopBLL {
    // Các tùy chọn khi gọi đồ uống (SRS 3.1.2): kích cỡ, mức đá, mức đường, topping. Là NGUỒN DUY NHẤT của
    // các giá trị hợp lệ: giao diện lấy danh sách chọn từ đây, và máy chủ kiểm tra lại giá trị gửi lên để
    // không ai sửa form gửi lên giá trị lạ.
    // Lưu ý: topping ở đây là danh sách cố định và chưa cộng thêm tiền vào đơn.
    public static class OrderOptions {
        public static readonly string[] Sizes = { "S", "M", "L" };
        public static readonly string[] IceLevels = { "Không đá", "Ít đá", "Đá vừa", "Nhiều đá" };
        public static readonly string[] SugarLevels = { "Không đường", "Ít đường", "Ngọt vừa", "Ngọt nhiều" };
        public static readonly string[] Toppings = { "Trân châu", "Thạch trái cây", "Kem cheese", "Pudding" };

        // Ghép các lựa chọn + ghi chú tự do thành 1 chuỗi ghi chú của dòng món, ví dụ:
        //   "Size L, Ít đá, Ít đường, Topping: Trân châu, Pudding | ít sữa"
        // Giá trị trống = không chọn (bỏ qua). Giá trị không có trong danh sách hợp lệ thì ném ArgumentException.
        public static string BuildNote(string? size, string? iceLevel, string? sugarLevel,
                                       IEnumerable<string>? toppings, string? freeNote) {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(size)) {
                Require(size, Sizes, "kích cỡ");
                parts.Add("Size " + size);
            }
            if (!string.IsNullOrWhiteSpace(iceLevel)) {
                Require(iceLevel, IceLevels, "mức đá");
                parts.Add(iceLevel);
            }
            if (!string.IsNullOrWhiteSpace(sugarLevel)) {
                Require(sugarLevel, SugarLevels, "mức đường");
                parts.Add(sugarLevel);
            }

            var chosen = (toppings ?? Enumerable.Empty<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList();
            foreach (string t in chosen) Require(t, Toppings, "topping");
            if (chosen.Count > 0)
                parts.Add("Topping: " + string.Join(", ", chosen.OrderBy(t => Array.IndexOf(Toppings, t))));

            string options = string.Join(", ", parts);
            string note = (freeNote ?? string.Empty).Trim();
            if (options.Length == 0) return note;
            return note.Length == 0 ? options : options + " | " + note;
        }

        private static void Require(string value, string[] allowed, string what) {
            if (!allowed.Contains(value))
                throw new ArgumentException($"Lựa chọn {what} không hợp lệ: '{value}'.");
        }
    }
}
