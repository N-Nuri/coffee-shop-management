using CoffeeShopModel;

namespace CoffeeShopDAL {
    public class GoodsRepository : IGoodsRepository {
        private readonly CoffeeShopDbContext context;

        public GoodsRepository(CoffeeShopDbContext context) {
            this.context = context;
        }

        public void AddReceipt(GoodsReceipt receipt) {
            context.GoodsReceipts.Add(receipt);
        }

        public void AddIssue(GoodsIssue issue) {
            context.GoodsIssues.Add(issue);
        }

        public List<GoodsReceipt> GetReceiptHistory() {
            return context.GoodsReceipts.ToList();
        }

        public List<GoodsIssue> GetIssueHistory() {
            return context.GoodsIssues.ToList();
        }

        public void SaveChanges() {
            context.SaveChanges();
        }
    }
}
