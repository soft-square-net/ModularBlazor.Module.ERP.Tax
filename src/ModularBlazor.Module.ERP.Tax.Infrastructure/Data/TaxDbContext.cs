using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Tax.Core.BoxAggregate;
using ModularBlazor.Module.ERP.Tax.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Tax.Core.DocumentAggregate;
using ModularBlazor.Module.ERP.Tax.Core.FiledReturnAggregate;
using ModularBlazor.Module.ERP.Tax.Core.LedgerAggregate;
using ModularBlazor.Module.ERP.Tax.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Tax.Core.TaxCodeAggregate;

namespace ModularBlazor.Module.ERP.Tax.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_tax" in each tenant's database (table prefix on engines without schemas). The platform's
/// <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the tenant on save and dispatches domain events.
/// The mappings are the <c>IEntityTypeConfiguration</c> classes in <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// The module publishes no events yet; the integration tables are here for the inbox the host delivers subscribed events to.
/// </summary>
public sealed class TaxDbContext(DbContextOptions<TaxDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_tax";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<TaxCodeCopy> TaxCodes => Set<TaxCodeCopy>();
    public DbSet<TaxSettings> Settings => Set<TaxSettings>();
    public DbSet<ReturnBox> Boxes => Set<ReturnBox>();
    public DbSet<TaxDocument> Documents => Set<TaxDocument>();
    public DbSet<LedgerBalance> LedgerBalances => Set<LedgerBalance>();
    public DbSet<PostedEntryMark> PostedEntries => Set<PostedEntryMark>();
    public DbSet<ControlAccount> ControlAccounts => Set<ControlAccount>();
    public DbSet<FiledReturn> FiledReturns => Set<FiledReturn>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
