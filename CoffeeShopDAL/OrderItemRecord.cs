using CoffeeShopModel;

namespace CoffeeShopDAL {
    // EF Core cannot materialize an abstract type (OrderItem is abstract per Class Diagram).
    // This concrete shim exists ONLY for persistence and is not part of the domain model.
    internal class OrderItemRecord : OrderItem {
        public OrderItemRecord() : base() { }
        public OrderItemRecord(Product product, int quantity, string specialNote)
            : base(product, quantity, specialNote) { }
    }
}
