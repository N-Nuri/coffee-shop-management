using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoffeeShopDAL.Migrations
{
    /// <inheritdoc />
    public partial class AddEmergencyLockUndoAndOrderStatusRename : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsTempLocked",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "Orders",
                type: "timestamp without time zone",
                nullable: true);

            // Đổi tên giá trị enum cũ trong dữ liệu hiện có cho khớp với OrderStatus mới
            // (Pending -> Waiting, Completed -> Done) — không đổi thì các đơn cũ sẽ không
            // parse được nữa vì HasConversion<string>() lưu đúng tên member của enum.
            migrationBuilder.Sql("UPDATE \"Orders\" SET \"Status\" = 'Waiting' WHERE \"Status\" = 'Pending';");
            migrationBuilder.Sql("UPDATE \"Orders\" SET \"Status\" = 'Done' WHERE \"Status\" = 'Completed';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Orders\" SET \"Status\" = 'Pending' WHERE \"Status\" = 'Waiting';");
            migrationBuilder.Sql("UPDATE \"Orders\" SET \"Status\" = 'Completed' WHERE \"Status\" = 'Done';");

            migrationBuilder.DropColumn(
                name: "IsTempLocked",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "Orders");
        }
    }
}
