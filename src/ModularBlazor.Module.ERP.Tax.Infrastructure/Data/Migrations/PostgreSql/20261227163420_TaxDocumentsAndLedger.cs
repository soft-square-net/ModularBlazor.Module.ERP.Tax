using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class TaxDocumentsAndLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "control_accounts",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_control_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ledger_balances",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    Debit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_balances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "posted_entries",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_posted_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tax_documents",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    PartyCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PartyNameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PartyNameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    PartyTaxNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    EntryNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    WithholdingCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    WithholdingRate = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    WithholdingBase = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    WithholdingAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_documents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tax_document_lines",
                schema: "erp_tax",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    TaxCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Rate = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    Net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    Tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_document_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tax_document_lines_tax_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "erp_tax",
                        principalTable: "tax_documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_control_accounts_TenantId",
                schema: "erp_tax",
                table: "control_accounts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_control_accounts_TenantId_CompanyCode_Account",
                schema: "erp_tax",
                table: "control_accounts",
                columns: new[] { "TenantId", "CompanyCode", "Account" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ledger_balances_TenantId",
                schema: "erp_tax",
                table: "ledger_balances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ledger_balances_TenantId_CompanyCode_Account_Year_Month",
                schema: "erp_tax",
                table: "ledger_balances",
                columns: new[] { "TenantId", "CompanyCode", "Account", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_posted_entries_TenantId",
                schema: "erp_tax",
                table: "posted_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_posted_entries_TenantId_CompanyCode_Number",
                schema: "erp_tax",
                table: "posted_entries",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tax_document_lines_DocumentId_LineNumber",
                schema: "erp_tax",
                table: "tax_document_lines",
                columns: new[] { "DocumentId", "LineNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_tax_documents_TenantId",
                schema: "erp_tax",
                table: "tax_documents",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tax_documents_TenantId_CompanyCode_Date",
                schema: "erp_tax",
                table: "tax_documents",
                columns: new[] { "TenantId", "CompanyCode", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_tax_documents_TenantId_CompanyCode_Kind_Number",
                schema: "erp_tax",
                table: "tax_documents",
                columns: new[] { "TenantId", "CompanyCode", "Kind", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "control_accounts",
                schema: "erp_tax");

            migrationBuilder.DropTable(
                name: "ledger_balances",
                schema: "erp_tax");

            migrationBuilder.DropTable(
                name: "posted_entries",
                schema: "erp_tax");

            migrationBuilder.DropTable(
                name: "tax_document_lines",
                schema: "erp_tax");

            migrationBuilder.DropTable(
                name: "tax_documents",
                schema: "erp_tax");
        }
    }
}
