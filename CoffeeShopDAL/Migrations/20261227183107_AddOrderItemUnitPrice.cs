using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoffeeShopDAL.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderItemUnitPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "UnitPrice",
                table: "OrderItems",
                type: "numeric(18,2)",
                nullable: true);

            // Đơn đã bán trước đây chưa lưu giá: chốt theo giá hiện tại (con số gần đúng nhất còn có),
            // để từ nay sửa giá thực đơn không làm đổi chúng nữa. Giỏ nháp để trống.
            migrationBuilder.Sql(
                "UPDATE \"OrderItems\" AS oi SET \"UnitPrice\" = p.\"Price\" " +
                "FROM \"Products\" AS p, \"Orders\" AS o " +
                "WHERE p.\"ProductID\" = oi.\"ProductID\" AND o.\"OrderID\" = oi.\"OrderID\" AND o.\"Status\" <> 'Draft';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UnitPrice",
                table: "OrderItems");
        }
    }
}
