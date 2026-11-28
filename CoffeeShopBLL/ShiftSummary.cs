namespace CoffeeShopBLL {
    // DTO hiển thị số liệu kết ca dự kiến (xem trước) trước khi Cashier xác nhận kết ca thật.
    public class ShiftSummary {
        public decimal SystemCash { get; }
        public int TotalInvoices { get; }
        public int CancelledInvoices { get; }
        public bool HasUnfinishedOrders { get; }

        public ShiftSummary(decimal systemCash, int totalInvoices, int cancelledInvoices, bool hasUnfinishedOrders) {
            SystemCash = systemCash;
            TotalInvoices = totalInvoices;
            CancelledInvoices = cancelledInvoices;
            HasUnfinishedOrders = hasUnfinishedOrders;
        }
    }
}
