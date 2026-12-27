using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class FiledReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "filed_returns",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FiledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FiledBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Output = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Input = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedIn = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Payable = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedOut = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Documents = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_filed_returns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "filed_return_snapshots",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FiledReturnId = table.Column<int>(type: "int", nullable: false),
                    Json = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_filed_return_snapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_filed_return_snapshots_filed_returns_FiledReturnId",
                        column: x => x.FiledReturnId,
                        principalSchema: "erp_tax",
                        principalTable: "filed_returns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_filed_return_snapshots_FiledReturnId",
                schema: "erp_tax",
                table: "filed_return_snapshots",
                column: "FiledReturnId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_filed_returns_TenantId",
                schema: "erp_tax",
                table: "filed_returns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_filed_returns_TenantId_CompanyCode_Year_Period_Revision",
                schema: "erp_tax",
                table: "filed_returns",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Period", "Revision" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "filed_return_snapshots",
                schema: "erp_tax");

            migrationBuilder.DropTable(
                name: "filed_returns",
                schema: "erp_tax");
        }
    }
}
