using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DealerQuoteToOrder.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class M4Agent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AgentToolsEnabled",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AgentPreparedAt",
                table: "Carts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AgentAudit",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    At = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Channel = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Tool = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    CustomerId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    UserEmail = table.Column<string>(type: "TEXT", maxLength: 254, nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Arguments = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    DurationMs = table.Column<int>(type: "INTEGER", nullable: false),
                    TraceId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                    ReplayTaskId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentAudit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgentAudit_At",
                table: "AgentAudit",
                column: "At");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentAudit");

            migrationBuilder.DropColumn(
                name: "AgentToolsEnabled",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "AgentPreparedAt",
                table: "Carts");
        }
    }
}
