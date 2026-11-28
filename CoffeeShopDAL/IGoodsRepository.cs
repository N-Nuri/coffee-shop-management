using CoffeeShopModel;

namespace CoffeeShopDAL {
    public interface IGoodsRepository {
        void AddReceipt(GoodsReceipt receipt);
        void AddIssue(GoodsIssue issue);
        List<GoodsReceipt> GetReceiptHistory();
        List<GoodsIssue> GetIssueHistory();
        void SaveChanges();
    }
}
