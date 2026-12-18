# Local Development and Secrets

## Purpose

BudgetApp uses ASP.NET Core configuration for backend settings. Secrets and machine-specific connection strings must stay outside the repository.

The committed `appsettings.json` contains an empty `ConnectionStrings:BudgetApp` placeholder so the expected configuration key is discoverable without exposing a real connection string.

## Backend User Secrets

Development Data Protection keys now live outside the repository under the
Windows user's local-app-data `BudgetApp\DataProtection\Development`, protected
with current-user DPAPI. Inherited Production key paths/certificates are ignored.
The first switch to the explicit Development ring requires a fresh sign-in and
new old-context Identity links; fictional data is not deleted. Tests use ephemeral
or disposable keys. See [Production key storage](production-key-storage.md).

The server project has an MSBuild `UserSecretsId`, which enables ASP.NET Core User Secrets during local development. User Secrets are stored outside the repository and are loaded automatically when the server runs in the Development environment.

Run these commands from the repository root.

Set the local database connection string:

```powershell
dotnet user-secrets set "ConnectionStrings:BudgetApp" "<your-local-connection-string>" --project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj
```

For the standard SQL Server development database:

```powershell
dotnet user-secrets set "ConnectionStrings:BudgetApp" "Server=<sql-server-instance>;Database=BudgetAppDb_DEV;Integrated Security=True;TrustServerCertificate=True;" --project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj
```

List the configured keys:

```powershell
dotnet user-secrets list --project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj
```

Remove the connection string:

```powershell
dotnet user-secrets remove "ConnectionStrings:BudgetApp" --project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj
```

Do not paste the output of `dotnet user-secrets list` into issues, pull requests, logs, or chat messages because values may be sensitive.

User Secrets are for local development only. They are not encrypted and are not a production secret store.

## Configuration Precedence

ASP.NET Core combines configuration sources. A local User Secrets value overrides the empty committed placeholder during Development.

The connection string can later be read through:

```csharp
builder.Configuration.GetConnectionString("BudgetApp")
```

Environment variables can also override nested configuration keys by replacing `:` with `__`:

```text
ConnectionStrings__BudgetApp
```

Production uses process-scoped configuration, and Scratch uses temporary explicit configuration. See [Database environments](database-environments.md) for the database roles, safety checks, and PowerShell commands. No production connection string belongs in source control.

## EF Core Migrations

Restore the repository-local EF Core command-line tool:

```powershell
dotnet tool restore
```

Create a migration after changing the EF Core model:

```powershell
dotnet tool run dotnet-ef migrations add <MigrationName> --project BudgetApp/BudgetApp.Infrastructure/BudgetApp.Infrastructure.csproj --startup-project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj --output-dir Data/Migrations
```

Apply pending migrations only after explicitly selecting the target environment and database. See [Database environments](database-environments.md) for Development and Scratch commands.

The Infrastructure project owns the `BudgetAppDbContext` and migrations. The Server project is the startup project and supplies environment-specific configuration.

For a normal Development update:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"

dotnet tool run dotnet-ef database update `
    --project BudgetApp/BudgetApp.Infrastructure/BudgetApp.Infrastructure.csproj `
    --startup-project BudgetApp/BudgetApp.Server/BudgetApp.Server.csproj `
    --connection "Server=<sql-server-instance>;Database=BudgetAppDb_DEV;Integrated Security=True;TrustServerCertificate=True;"

Remove-Item Env:ASPNETCORE_ENVIRONMENT
```

## Frontend Environment Files

The React client currently requires no environment variables, so the repository does not include an `.env.example` file yet.

The repository ignores local Vite environment files, including:

- `.env`
- `.env.local`
- `.env.*.local`

If public frontend configuration is introduced later, add a documented `.env.example` containing placeholders only. Values exposed through Vite are delivered to the browser and must never contain passwords, database connection strings, API secrets, or AI provider keys.

AI providers and other secret-bearing services must be called by the ASP.NET backend behind application interfaces.

The optional [local AI import mapping](local-ai-column-mapping.md) and
[plain-language transaction search](local-ai-transaction-search.md)
are disabled by default. Normal search, import inspection, profiles and manual
mapping do not depend on Ollama. After applying the AI-switch migration to the
intended disposable database, an application administrator can enable the helpers
with password/MFA confirmation. Operators can enforce `Ai:ForceDisabled` in server
configuration. No browser AI keys or direct browser-to-Ollama calls are used.

## Sample Transaction Data

The repository includes `docs/samples/expanded-transaction-search.csv` for local UI testing. It contains 120 entirely fictional transactions dated from March 25 through July 22, 2026, with varied descriptions, amounts, category types, categories, and subcategories.

Upload the file through the normal CSV import workflow and select the development account that should receive the staged rows. Review and complete the import just as you would for any other file. The sample is intended to exercise date filtering, category filtering, description search, paging, editing, and long-page scrolling without using real financial data.

Do not replace this committed sample with an export from a real bank account.

## Repository Safety Rules

- Keep committed `appsettings` files free of secrets and machine-specific values.
- Store local backend secrets with User Secrets or environment variables.
- Never commit `.env` files containing local values.
- Never place full account numbers, bank credentials, production passwords, or API keys in configuration examples.
- Review staged changes for credentials before committing.
