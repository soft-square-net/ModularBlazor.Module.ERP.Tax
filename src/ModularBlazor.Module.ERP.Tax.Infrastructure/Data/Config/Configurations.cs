using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class TaxDocumentConfiguration : IEntityTypeConfiguration<TaxDocument>
{
    public void Configure(EntityTypeBuilder<TaxDocument> doc)
    {
        doc.ToTable("tax_documents");
        doc.Property(d => d.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        doc.Property(d => d.Kind).HasMaxLength(20);
        doc.Property(d => d.Number).HasMaxLength(60);
        doc.Property(d => d.PartyCode).HasMaxLength(Rules.PartyCodeMaxLength);
        doc.Property(d => d.PartyNameEn).HasMaxLength(Rules.NameMaxLength);
        doc.Property(d => d.PartyNameAr).HasMaxLength(Rules.NameMaxLength);
        doc.Property(d => d.PartyTaxNumber).HasMaxLength(TaxDocument.TaxNumberMaxLength);
        doc.Property(d => d.EntryNumber).HasMaxLength(30);
        doc.Property(d => d.WithholdingCode).HasMaxLength(Rules.PartyCodeMaxLength);
        doc.Property(d => d.WithholdingRate).HasPrecision(7, 4);
        doc.Property(d => d.WithholdingBase).HasPrecision(19, 4);
        doc.Property(d => d.WithholdingAmount).HasPrecision(19, 4);
        doc.HasIndex(d => new { d.TenantId, d.CompanyCode, d.Kind, d.Number }).IsUnique();
        doc.HasIndex(d => new { d.TenantId, d.CompanyCode, d.Date });
        doc.Ignore(d => d.Side);
        doc.Ignore(d => d.TakesBack);
        doc.Ignore(d => d.HasWithholding);
        doc.OwnsMany(d => d.Lines, line =>
        {
            line.ToTable("tax_document_lines");
            line.WithOwner().HasForeignKey("DocumentId");
            line.HasKey(l => l.Id);
            line.Property(l => l.TaxCode).HasMaxLength(Rules.PartyCodeMaxLength);
            line.Property(l => l.Rate).HasPrecision(7, 4);
            line.Property(l => l.Net).HasPrecision(19, 4);
            line.Property(l => l.Tax).HasPrecision(19, 4);
            line.HasIndex("DocumentId", nameof(TaxDocumentLine.LineNumber));
        });
        doc.Navigation(d => d.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class FiledReturnConfiguration : IEntityTypeConfiguration<FiledReturn>
{
    public void Configure(EntityTypeBuilder<FiledReturn> filed)
    {
        filed.ToTable("filed_returns");
        filed.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        filed.Property(r => r.Status).HasMaxLength(20);
        filed.Property(r => r.Reference).HasMaxLength(FiledReturn.ReferenceMaxLength);
        filed.Property(r => r.Reason).HasMaxLength(FiledReturn.ReasonMaxLength);
        filed.Property(r => r.FiledBy).HasMaxLength(100);
        filed.Property(r => r.Output).HasPrecision(19, 4);
        filed.Property(r => r.Input).HasPrecision(19, 4);
        filed.Property(r => r.CarriedIn).HasPrecision(19, 4);
        filed.Property(r => r.Payable).HasPrecision(19, 4);
        filed.Property(r => r.CarriedOut).HasPrecision(19, 4);
        filed.HasIndex(r => new { r.TenantId, r.CompanyCode, r.Year, r.Period, r.Revision }).IsUnique();
        filed.HasOne(r => r.Snapshot).WithOne().HasForeignKey<ReturnSnapshot>(s => s.FiledReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ReturnSnapshotConfiguration : IEntityTypeConfiguration<ReturnSnapshot>
{
    public void Configure(EntityTypeBuilder<ReturnSnapshot> snapshot)
    {
        snapshot.ToTable("filed_return_snapshots");
        snapshot.HasKey(s => s.Id);
        snapshot.Property(s => s.Json).IsRequired();
    }
}

public sealed class LedgerBalanceConfiguration : IEntityTypeConfiguration<LedgerBalance>
{
    public void Configure(EntityTypeBuilder<LedgerBalance> balance)
    {
        balance.ToTable("ledger_balances");
        balance.Property(b => b.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        balance.Property(b => b.Account).HasMaxLength(Rules.PartyCodeMaxLength);
        balance.Property(b => b.Debit).HasPrecision(19, 4);
        balance.Property(b => b.Credit).HasPrecision(19, 4);
        balance.HasIndex(b => new { b.TenantId, b.CompanyCode, b.Account, b.Year, b.Month }).IsUnique();
    }
}

public sealed class PostedEntryMarkConfiguration : IEntityTypeConfiguration<PostedEntryMark>
{
    public void Configure(EntityTypeBuilder<PostedEntryMark> mark)
    {
        mark.ToTable("posted_entries");
        mark.Property(m => m.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        mark.Property(m => m.Number).HasMaxLength(60);
        mark.HasIndex(m => new { m.TenantId, m.CompanyCode, m.Number }).IsUnique();
    }
}

public sealed class ControlAccountConfiguration : IEntityTypeConfiguration<ControlAccount>
{
    public void Configure(EntityTypeBuilder<ControlAccount> account)
    {
        account.ToTable("control_accounts");
        account.Property(a => a.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        account.Property(a => a.Account).HasMaxLength(Rules.PartyCodeMaxLength);
        account.Property(a => a.Role).HasMaxLength(30);
        account.HasIndex(a => new { a.TenantId, a.CompanyCode, a.Account }).IsUnique();
    }
}

public sealed class TaxCodeCopyConfiguration : IEntityTypeConfiguration<TaxCodeCopy>
{
    public void Configure(EntityTypeBuilder<TaxCodeCopy> code)
    {
        code.ToTable("tax_codes");
        code.Property(c => c.Code).HasMaxLength(Rules.PartyCodeMaxLength);
        code.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        code.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        code.Property(c => c.Kind).HasMaxLength(20);
        code.Property(c => c.Rate).HasPrecision(7, 4);
        code.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class TaxSettingsConfiguration : IEntityTypeConfiguration<TaxSettings>
{
    public void Configure(EntityTypeBuilder<TaxSettings> settings)
    {
        settings.ToTable("settings");
        settings.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        settings.Property(s => s.Frequency).HasMaxLength(20);
        settings.HasIndex(s => new { s.TenantId, s.CompanyCode }).IsUnique();
    }
}

public sealed class ReturnBoxConfiguration : IEntityTypeConfiguration<ReturnBox>
{
    public void Configure(EntityTypeBuilder<ReturnBox> box)
    {
        box.ToTable("return_boxes");
        box.Property(b => b.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        box.Property(b => b.Code).HasMaxLength(Rules.CodeMaxLength);
        box.Property(b => b.NameEn).HasMaxLength(Rules.NameMaxLength);
        box.Property(b => b.NameAr).HasMaxLength(Rules.NameMaxLength);
        box.Property(b => b.Side).HasMaxLength(20);
        box.HasIndex(b => new { b.TenantId, b.CompanyCode, b.Code }).IsUnique();
        box.OwnsMany(b => b.Codes, code =>
        {
            code.ToTable("return_box_codes");
            code.WithOwner().HasForeignKey("BoxId");
            code.HasKey(c => c.Id);
            code.Property(c => c.TaxCode).HasMaxLength(Rules.PartyCodeMaxLength);
            code.HasIndex("BoxId", nameof(BoxTaxCode.TaxCode)).IsUnique();
        });
        box.Navigation(b => b.Codes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
