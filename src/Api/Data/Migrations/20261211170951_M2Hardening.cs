using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DealerQuoteToOrder.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class M2Hardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The price cache key changed shape; the old rows have no ship-to or warehouse and are only a cache.
            migrationBuilder.Sql("DELETE FROM PriceCache;");

            migrationBuilder.DropIndex(
                name: "IX_PriceCache_CustomerId_ProductId_Uom_Qty",
                table: "PriceCache");

            migrationBuilder.AddColumn<string>(
                name: "ShipToId",
                table: "PriceCache",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "WarehouseId",
                table: "PriceCache",
                type: "TEXT",
                maxLength: 8,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ErpBatchNumber",
                table: "Outbox",
                type: "TEXT",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAt",
                table: "Outbox",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Step",
                table: "Outbox",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "TraceId",
                table: "Outbox",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            // Rows written before M2 keep what they recorded: the old flag becomes a step, and the batch number is copied from the order.
            migrationBuilder.Sql("UPDATE Outbox SET Step = CASE WHEN Status = 'Done' THEN 'Confirmed' WHEN ConfirmSent = 1 THEN 'ConfirmSent' ELSE 'None' END;");
            migrationBuilder.Sql("UPDATE Outbox SET ErpBatchNumber = (SELECT ErpBatchNumber FROM Orders WHERE Orders.Id = Outbox.OrderId);");
            migrationBuilder.DropColumn(
                name: "ConfirmSent",
                table: "Outbox");

            migrationBuilder.CreateTable(
                name: "IntegrationLog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    At = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Program = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Transaction = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Path = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    StatusCode = table.Column<int>(type: "INTEGER", nullable: true),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ErrorCode = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Detail = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    DurationMs = table.Column<int>(type: "INTEGER", nullable: false),
                    TraceId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SpanId = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                    WebOrderNumber = table.Column<string>(type: "TEXT", maxLength: 8, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationLog", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PriceCache_CustomerId_ShipToId_WarehouseId_ProductId_Uom_Currency_Qty",
                table: "PriceCache",
                columns: new[] { "CustomerId", "ShipToId", "WarehouseId", "ProductId", "Uom", "Currency", "Qty" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationLog_TraceId",
                table: "IntegrationLog",
                column: "TraceId");

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationLog_WebOrderNumber",
                table: "IntegrationLog",
                column: "WebOrderNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IntegrationLog");

            migrationBuilder.DropIndex(
                name: "IX_PriceCache_CustomerId_ShipToId_WarehouseId_ProductId_Uom_Currency_Qty",
                table: "PriceCache");

            migrationBuilder.DropColumn(
                name: "ShipToId",
                table: "PriceCache");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "PriceCache");

            migrationBuilder.DropColumn(
                name: "ErpBatchNumber",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "NextAttemptAt",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "Step",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "TraceId",
                table: "Outbox");

            migrationBuilder.AddColumn<bool>(
                name: "ConfirmSent",
                table: "Outbox",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_PriceCache_CustomerId_ProductId_Uom_Qty",
                table: "PriceCache",
                columns: new[] { "CustomerId", "ProductId", "Uom", "Qty" },
                unique: true);
        }
    }
}
