using CoffeeShopModel;

namespace CoffeeShopBLL {
    // Một cột của biểu đồ doanh thu (một ngày / tuần / tháng).
    public class RevenuePoint {
        public string Label { get; }
        public DateTime Start { get; }
        public decimal Revenue { get; }
        public int OrderCount { get; }

        public RevenuePoint(string label, DateTime start, decimal revenue, int orderCount) {
            Label = label; Start = start; Revenue = revenue; OrderCount = orderCount;
        }
    }

    // Lượng một nguyên liệu tiêu hao ước tính trong khoảng báo cáo, kèm tồn kho hiện tại để đối chiếu.
    public class IngredientUsage {
        public Ingredient Ingredient { get; }
        public decimal Used { get; }
        public decimal CurrentStock => Ingredient.GetCurrentStock();

        public IngredientUsage(Ingredient ingredient, decimal used) {
            Ingredient = ingredient; Used = used;
        }
    }
}
