using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoffeeShopDAL.Migrations
{
    /// <inheritdoc />
    public partial class AddLiveMusicEnabledToggle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "LiveMusicEnabled",
                table: "PricingSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true); // giữ nguyên hành vi hiện tại cho dòng cấu hình đã có sẵn
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LiveMusicEnabled",
                table: "PricingSettings");
        }
    }
}
