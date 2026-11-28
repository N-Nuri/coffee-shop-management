using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoffeeShopDAL.Migrations
{
    /// <inheritdoc />
    public partial class RevertToOriginalDiagram : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductIngredients_Ingredients_IngredientID",
                table: "ProductIngredients");

            migrationBuilder.DropIndex(
                name: "IX_ProductIngredients_IngredientID",
                table: "ProductIngredients");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "Toppings");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "Toppings");

            migrationBuilder.DropColumn(
                name: "IngredientID",
                table: "ProductIngredients");

            migrationBuilder.DropColumn(
                name: "QuantityPerServing",
                table: "ProductIngredients");

            migrationBuilder.CreateTable(
                name: "ProductIngredientIngredients",
                columns: table => new
                {
                    ProductIngredientid = table.Column<long>(type: "bigint", nullable: false),
                    ingredientID = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductIngredientIngredients", x => new { x.ProductIngredientid, x.ingredientID });
                    table.ForeignKey(
                        name: "FK_ProductIngredientIngredients_Ingredients_ingredientID",
                        column: x => x.ingredientID,
                        principalTable: "Ingredients",
                        principalColumn: "IngredientID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductIngredientIngredients_ProductIngredients_ProductIngr~",
                        column: x => x.ProductIngredientid,
                        principalTable: "ProductIngredients",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductIngredientIngredients_ingredientID",
                table: "ProductIngredientIngredients",
                column: "ingredientID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductIngredientIngredients");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "Toppings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "Toppings",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "IngredientID",
                table: "ProductIngredients",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QuantityPerServing",
                table: "ProductIngredients",
                type: "numeric(18,3)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_ProductIngredients_IngredientID",
                table: "ProductIngredients",
                column: "IngredientID");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductIngredients_Ingredients_IngredientID",
                table: "ProductIngredients",
                column: "IngredientID",
                principalTable: "Ingredients",
                principalColumn: "IngredientID");
        }
    }
}
