using BudgetApp.Application.Accounts;
using BudgetApp.Application.Authentication;
using BudgetApp.Application.Auditing;
using BudgetApp.Application.Categories;
using BudgetApp.Application.CategorizationRules;
using BudgetApp.Application.Dashboards;
using BudgetApp.Application.Budgets;
using BudgetApp.Application.Email;
using BudgetApp.Application.Households;
using BudgetApp.Application.Imports;
using BudgetApp.Application.RecurringExpenses;
using BudgetApp.Application.Transactions;
using BudgetApp.Application.Tutorials;
using BudgetApp.Infrastructure.Accounts;
using BudgetApp.Infrastructure.Auditing;
using BudgetApp.Infrastructure.Categories;
using BudgetApp.Infrastructure.CategorizationRules;
using BudgetApp.Infrastructure.Dashboards;
using BudgetApp.Infrastructure.Budgets;
using BudgetApp.Infrastructure.Data;
using BudgetApp.Infrastructure.Email;
using BudgetApp.Infrastructure.Households;
using BudgetApp.Infrastructure.Identity;
using BudgetApp.Infrastructure.Administration;
using BudgetApp.Infrastructure.Imports;
using BudgetApp.Infrastructure.RecurringExpenses;
using BudgetApp.Infrastructure.Transactions;
using BudgetApp.Infrastructure.Tutorials;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BudgetApp.Infrastructure;

public static class DependencyInjection
{
    public static IdentityBuilder AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        EmailOptions emailOptions,
        ApplicationUrlOptions applicationUrlOptions,
        bool allowDevelopmentFileEmail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(emailOptions);
        ArgumentNullException.ThrowIfNull(applicationUrlOptions);

        services.AddDbContext<BudgetAppDbContext>(options =>
            options.UseSqlServer(connectionString));
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<AccountManagementService>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<AuditQueryService>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<CategoryManagementService>();
        services.AddScoped<ICategorizationRuleRepository, CategorizationRuleRepository>();
        services.AddScoped<CategorizationRuleManagementService>();
        services.AddScoped<IDashboardLayoutRepository, DashboardLayoutRepository>();
        services.AddScoped<DashboardLayoutService>();
        services.AddScoped<IDashboardSummaryRepository, DashboardSummaryRepository>();
        services.AddScoped<DashboardSummaryService>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<BudgetManagementService>();
        services.AddScoped<AnnualBudgetOverviewService>();
        services.AddScoped<IYearlyPlanRepository, YearlyPlanRepository>();
        services.AddScoped<YearlyPlanService>();
        services.AddScoped<IHouseholdRepository, HouseholdRepository>();
        services.AddScoped<IHouseholdSettingsRepository, HouseholdSettingsRepository>();
        services.AddScoped<HouseholdSettingsService>();
        services.AddScoped<IHouseholdInvitationRepository, HouseholdInvitationRepository>();
        services.AddScoped<IHouseholdLifecycleRepository, HouseholdLifecycleRepository>();
        services.AddSingleton<
            IHouseholdInvitationTokenService,
            HouseholdInvitationTokenService>();
        services.AddScoped<IHouseholdAuthorizationRepository, HouseholdAuthorizationRepository>();
        services.AddScoped<HouseholdAuthorizationService>();
        services.AddScoped<HouseholdInvitationService>();
        services.AddScoped<HouseholdLifecycleService>();
        services.AddScoped<HouseholdOnboardingService>();
        services.AddScoped<IImportRepository, ImportRepository>();
        services.AddScoped<IImportProfileRepository, ImportProfileRepository>();
        services.AddScoped<ImportProfileService>();
        services.AddScoped<CsvImportReader>();
        services.AddScoped<XlsxImportReader>();
        services.AddScoped<ITransactionImportReader, TransactionImportReader>();
        services.AddScoped<TransactionImportService>();
        services.AddScoped<ImportReviewService>();
        services.AddScoped<IImportReversalRepository, ImportReversalRepository>();
        services.AddScoped<ImportReversalPreviewService>();
        services.AddScoped<ImportReversalService>();
        services.AddScoped<IRecurringExpenseRepository, RecurringExpenseRepository>();
        services.AddScoped<RecurringExpenseManagementService>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<TransactionManagementService>();
        services.AddScoped<TransactionCsvExportService>();
        services.AddScoped<ISavedTransactionFilterRepository, SavedTransactionFilterRepository>();
        services.AddScoped<SavedTransactionFilterService>();
        services.AddScoped<ITutorialProgressRepository, TutorialProgressRepository>();
        services.AddScoped<TutorialProgressService>();
        services.AddScoped<IPasswordRecoveryService, PasswordRecoveryService>();
        services.AddScoped<IEmailOwnershipService, EmailOwnershipService>();
        services.AddScoped<LoginVerificationService>();
        services.AddHttpContextAccessor();
        services.AddScoped<ApplicationAdministratorAccess>();
        services.AddScoped<ApplicationAdministrationService>();
        services.AddScoped<ApplicationOwnerBootstrapService>();
        services.AddSingleton(TimeProvider.System);
        AddEmailInfrastructure(
            services,
            emailOptions,
            applicationUrlOptions,
            allowDevelopmentFileEmail);

        return services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
                options.SignIn.RequireConfirmedAccount = false;

                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<BudgetAppDbContext>();
    }

    private static void AddEmailInfrastructure(
        IServiceCollection services,
        EmailOptions emailOptions,
        ApplicationUrlOptions applicationUrlOptions,
        bool allowDevelopmentFileEmail)
    {
        var mode = emailOptions.DeliveryMode.Trim();
        if (!mode.Equals(EmailOptions.DisabledMode, StringComparison.OrdinalIgnoreCase) &&
            !mode.Equals(EmailOptions.FileMode, StringComparison.OrdinalIgnoreCase) &&
            !mode.Equals(EmailOptions.SmtpMode, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Email:DeliveryMode must be 'Disabled', 'File', or 'Smtp'.");
        }

        if (mode.Equals(EmailOptions.FileMode, StringComparison.OrdinalIgnoreCase) &&
            !allowDevelopmentFileEmail)
        {
            throw new InvalidOperationException(
                "File email delivery is permitted only in the Development environment.");
        }

        if (mode.Equals(EmailOptions.SmtpMode, StringComparison.OrdinalIgnoreCase))
        {
            SmtpEmailSender.ValidateOptions(emailOptions);
        }

        services.AddSingleton(emailOptions);
        services.AddSingleton(applicationUrlOptions);
        services.AddSingleton<IApplicationEmailLinkBuilder, ApplicationEmailLinkBuilder>();
        services.AddSingleton<EmailTemplateFactory>();
        services.AddSingleton<EmailDispatchService>();

        if (mode.Equals(EmailOptions.FileMode, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, FileEmailSender>();
        }
        else if (mode.Equals(EmailOptions.SmtpMode, StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<ISmtpClientFactory, SmtpClientFactory>();
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, DisabledEmailSender>();
        }
    }
}
