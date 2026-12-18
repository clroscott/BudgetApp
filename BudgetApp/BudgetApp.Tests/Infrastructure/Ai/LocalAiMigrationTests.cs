using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BudgetApp.Tests.Infrastructure.Ai;

public sealed class LocalAiMigrationTests
{
    [Fact]
    public void SqlServerSnapshotAndMigrationIncludeDurableSwitchWithoutConnectingToDatabase()
    {
        using var db = new BudgetAppDbContext(new DbContextOptionsBuilder<BudgetAppDbContext>()
            .UseSqlServer("Server=unused;Database=metadata-only;Integrated Security=true;TrustServerCertificate=true").Options);
        Assert.False(db.Database.HasPendingModelChanges());
        var migrations = db.GetService<IMigrationsAssembly>();
        var migration = migrations.CreateMigration(migrations.Migrations["20261017203000_AddLocalAiSwitch"], db.Database.ProviderName!);
        var entity = migration.TargetModel.FindEntityType(typeof(ApplicationAdministrationState).FullName!)!;
        Assert.NotNull(entity.FindProperty("AiEnabled")); Assert.True(entity.FindProperty("AiSettingsVersion")!.IsConcurrencyToken);
        var script = db.GetService<IMigrator>().GenerateScript("20261017165727_AddMfaPasskeyCredentials", "20261017203000_AddLocalAiSwitch");
        Assert.Contains("[AiEnabled]", script); Assert.Contains("[AiSettingsVersion]", script);
        Assert.DoesNotContain("DROP TABLE", script);
    }
}
