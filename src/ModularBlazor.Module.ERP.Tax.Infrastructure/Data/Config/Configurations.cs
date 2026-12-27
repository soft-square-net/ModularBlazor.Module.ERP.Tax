using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Tax.Core;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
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
