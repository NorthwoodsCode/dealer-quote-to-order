using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DealerQuoteToOrder.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class M3Edi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillOfLading",
                table: "Orders",
                type: "TEXT",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Carrier",
                table: "Orders",
                type: "TEXT",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CarrierName",
                table: "Orders",
                type: "TEXT",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InvoiceAmount",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceNumber",
                table: "Orders",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InvoicedAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PackCount",
                table: "Orders",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartnerId",
                table: "Orders",
                type: "TEXT",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ShippedAt",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SsccsJson",
                table: "Orders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EdiControlNumbers",
                columns: table => new
                {
                    PartnerId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Next = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdiControlNumbers", x => new { x.PartnerId, x.Kind });
                });

            migrationBuilder.CreateTable(
                name: "EdiDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartnerId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Direction = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    InterchangeControlNumber = table.Column<string>(type: "TEXT", maxLength: 9, nullable: true),
                    GroupControlNumber = table.Column<string>(type: "TEXT", maxLength: 9, nullable: true),
                    TransactionControlNumber = table.Column<string>(type: "TEXT", maxLength: 9, nullable: true),
                    PoNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    OrderId = table.Column<int>(type: "INTEGER", nullable: true),
                    RelatedDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Summary = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    HasVariance = table.Column<bool>(type: "INTEGER", nullable: false),
                    Raw = table.Column<string>(type: "TEXT", nullable: false),
                    SegmentsJson = table.Column<string>(type: "TEXT", nullable: true),
                    EnvelopeJson = table.Column<string>(type: "TEXT", nullable: true),
                    DocumentJson = table.Column<string>(type: "TEXT", nullable: true),
                    MappingJson = table.Column<string>(type: "TEXT", nullable: true),
                    ErrorsJson = table.Column<string>(type: "TEXT", nullable: true),
                    TraceId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdiDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EdiSsccSerials",
                columns: table => new
                {
                    PartnerId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Next = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdiSsccSerials", x => x.PartnerId);
                });

            migrationBuilder.CreateTable(
                name: "EdiLineVariances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    PartnerId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    PoNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    OrderId = table.Column<int>(type: "INTEGER", nullable: true),
                    LineNumber = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    BuyerPartNumber = table.Column<string>(type: "TEXT", maxLength: 48, nullable: false),
                    ProductId = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Qty = table.Column<int>(type: "INTEGER", nullable: false),
                    Uom = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    PoUnitPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    ContractUnitPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    VariancePercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    DollarImpact = table.Column<decimal>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 24, nullable: false),
                    WithinTolerance = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EdiLineVariances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EdiLineVariances_EdiDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "EdiDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EdiDocuments_OrderId",
                table: "EdiDocuments",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_EdiDocuments_PartnerId_PoNumber",
                table: "EdiDocuments",
                columns: new[] { "PartnerId", "PoNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_EdiDocuments_RelatedDocumentId",
                table: "EdiDocuments",
                column: "RelatedDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_EdiLineVariances_DocumentId",
                table: "EdiLineVariances",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_EdiLineVariances_PartnerId",
                table: "EdiLineVariances",
                column: "PartnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EdiControlNumbers");

            migrationBuilder.DropTable(
                name: "EdiLineVariances");

            migrationBuilder.DropTable(
                name: "EdiSsccSerials");

            migrationBuilder.DropTable(
                name: "EdiDocuments");

            migrationBuilder.DropColumn(
                name: "BillOfLading",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Carrier",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CarrierName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "InvoiceAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "InvoiceNumber",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "InvoicedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PackCount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PartnerId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SsccsJson",
                table: "Orders");
        }
    }
}
