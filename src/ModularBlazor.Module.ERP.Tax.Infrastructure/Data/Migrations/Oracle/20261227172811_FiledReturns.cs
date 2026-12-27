using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Migrations.Oracle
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
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Period = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Revision = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Reference = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    Reason = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true),
                    FiledAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    FiledBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Output = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Input = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedIn = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Payable = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    CarriedOut = table.Column<decimal>(type: "DECIMAL(19,4)", precision: 19, scale: 4, nullable: false),
                    Documents = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_filed_returns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_tax_filed_return_snapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    FiledReturnId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Json = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_filed_return_snapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_erp_tax_filed_return_snapshots_erp_tax_filed_returns_FiledReturnId",
                        column: x => x.FiledReturnId,
                        principalTable: "erp_tax_filed_returns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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
                name: "IX_erp_tax_filed_returns_TenantId_CompanyCode_Year_Period_Revision",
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
