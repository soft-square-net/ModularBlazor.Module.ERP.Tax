using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class TaxDocumentsAndLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_tax_control_accounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    Role = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_control_accounts", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_tax_ledger_balances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Debit = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_ledger_balances", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_tax_posted_entries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_posted_entries", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_tax_tax_documents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    PartyCode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    PartyNameEn = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    PartyNameAr = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    PartyTaxNumber = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true),
                    EntryNumber = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    WithholdingCode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    WithholdingRate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    WithholdingBase = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    WithholdingAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_tax_tax_documents", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tax_document_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    TaxCode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    Rate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    Net = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Tax = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DocumentId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_document_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tax_document_lines_erp_tax_tax_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "erp_tax_tax_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_control_accounts_TenantId",
                table: "erp_tax_control_accounts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_control_accounts_TenantId_CompanyCode_Account",
                table: "erp_tax_control_accounts",
                columns: new[] { "TenantId", "CompanyCode", "Account" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_ledger_balances_TenantId",
                table: "erp_tax_ledger_balances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_ledger_balances_TenantId_CompanyCode_Account_Year_Mo~",
                table: "erp_tax_ledger_balances",
                columns: new[] { "TenantId", "CompanyCode", "Account", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_posted_entries_TenantId",
                table: "erp_tax_posted_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_posted_entries_TenantId_CompanyCode_Number",
                table: "erp_tax_posted_entries",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_tax_documents_TenantId",
                table: "erp_tax_tax_documents",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_tax_documents_TenantId_CompanyCode_Date",
                table: "erp_tax_tax_documents",
                columns: new[] { "TenantId", "CompanyCode", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_tax_tax_documents_TenantId_CompanyCode_Kind_Number",
                table: "erp_tax_tax_documents",
                columns: new[] { "TenantId", "CompanyCode", "Kind", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tax_document_lines_DocumentId_LineNumber",
                table: "tax_document_lines",
                columns: new[] { "DocumentId", "LineNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_tax_control_accounts");

            migrationBuilder.DropTable(
                name: "erp_tax_ledger_balances");

            migrationBuilder.DropTable(
                name: "erp_tax_posted_entries");

            migrationBuilder.DropTable(
                name: "tax_document_lines");

            migrationBuilder.DropTable(
                name: "erp_tax_tax_documents");
        }
    }
}
