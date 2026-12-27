using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class FiledReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_tax_filed_returns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false),
                    Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    FiledAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    FiledBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    Output = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Input = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedIn = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Payable = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedOut = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Documents = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_filed_returns", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_tax_filed_return_snapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    FiledReturnId = table.Column<int>(type: "int", nullable: false),
                    Json = table.Column<string>(type: "longtext", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_filed_return_snapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_erp_tax_filed_return_snapshots_erp_tax_filed_returns_FiledRe~",
                        column: x => x.FiledReturnId,
                        principalTable: "erp_tax_filed_returns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_filed_return_snapshots_FiledReturnId",
                table: "erp_tax_filed_return_snapshots",
                column: "FiledReturnId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_filed_returns_TenantId",
                table: "erp_tax_filed_returns",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_filed_returns_TenantId_CompanyCode_Year_Period_Revis~",
                table: "erp_tax_filed_returns",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Period", "Revision" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_tax_filed_return_snapshots");

            migrationBuilder.DropTable(
                name: "erp_tax_filed_returns");
        }
    }
}
