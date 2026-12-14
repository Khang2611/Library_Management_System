using System.Text;
using FluentValidation;
using Library.Modules.Core.Identity.Services;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Identity.Features.Register;
using Library.Modules.Core.Identity.Features.Login;
using Library.Modules.Core.Identity.Features.UpdateProfile;
using Library.Modules.Core.Catalog.Features.AddBook;
using Library.Modules.Core.Catalog.Features.SearchBook;
using Library.Modules.Core.Catalog.Features.ManageCopies;
using Library.Modules.Core.Billing.Features.IssueFine;
using Library.Modules.Core.Billing.Features.PayFine;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Catalog.Data;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Identity.Data;
using Library.Modules.Core.Notifications.Data;
using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Policy.Services;
using Library.Modules.Core.Search.Data;
using Library.Modules.Core.Shared.Persistence;
using Library.Web;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ── Database & Persistence ───────────────────────────────────────────────────
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

builder.Services.AddSharedPersistence(connectionString);
builder.Services.AddModuleDbContext<IdentityDbContext>();
builder.Services.AddModuleDbContext<CatalogDbContext>();
builder.Services.AddModuleDbContext<CirculationDbContext>();
builder.Services.AddModuleDbContext<BillingDbContext>();
builder.Services.AddModuleDbContext<NotificationsDbContext>();
builder.Services.AddModuleDbContext<SearchDbContext>();
builder.Services.AddModuleDbContext<PolicyDbContext>();

builder.Services.AddSingleton<IClock, VietnamTimeClock>();
builder.Services.AddSingleton<PolicyCacheService>();

// ── MediatR — scan toàn bộ assembly của Library.Modules.Core ──────────────────
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(IdentityDbContext).Assembly);
    cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
});

// ── FluentValidation — auto-register tất cả validators từ Core assembly ───────
builder.Services.AddValidatorsFromAssembly(typeof(IdentityDbContext).Assembly);

// ── Identity Services ─────────────────────────────────────────────────────────
builder.Services.AddSingleton<JwtTokenService>();

// ── JWT Authentication ────────────────────────────────────────────────────────
var jwtKey = builder.Configuration["JwtSettings:SecretKey"]
    ?? throw new InvalidOperationException("JwtSettings:SecretKey is not configured.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
        ValidAudience = builder.Configuration["JwtSettings:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromMinutes(1)
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("StaffOnly", policy => policy.RequireRole("Librarian", "Admin"));
    options.AddPolicy("LibrarianOnly", policy => policy.RequireRole("Librarian", "Admin"));
});

// ── API infra ─────────────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ── CORS — cho phép Frontend gọi API ─────────────────────────────────────────
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// ── Background Jobs ───────────────────────────────────────────────────────────
builder.Services.AddHostedService<Library.Web.BackgroundJobs.OverdueCheckWorker>();

builder.Services.AddScoped<Library.Modules.Core.Notifications.Services.IEmailService, Library.Modules.Core.Notifications.Services.EmailService>();
builder.Services.AddScoped<Library.Modules.Core.Catalog.Services.IStorageService, Library.Modules.Core.Catalog.Services.CloudflareR2StorageService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<Library.Web.Middleware.GlobalExceptionMiddleware>();
app.UseCors();
// app.UseHttpsRedirection(); // Tắt HTTPS redirect khi chạy HTTP (Docker cổng 8082 / Local 5217) để tránh lỗi CORS / ERR_SSL_PROTOCOL_ERROR trên Frontend
app.UseAuthentication();
app.UseAuthorization();

// ── Identity ──────────────────────────────────────────────────────────────────
RegisterEndpoint.Map(app);
LoginEndpoint.Map(app);
Library.Modules.Core.Identity.Features.VerifyEmailOtp.VerifyEmailOtpEndpoint.Map(app);
Library.Modules.Core.Identity.Features.ResendEmailOtp.ResendEmailOtpEndpoint.Map(app);
Library.Modules.Core.Identity.Features.ForgotPassword.ForgotPasswordEndpoint.Map(app);
Library.Modules.Core.Identity.Features.ResetPassword.ResetPasswordEndpoint.Map(app);
UpdateProfileEndpoint.Map(app);
Library.Modules.Core.Identity.Features.ManageUsers.ManageUsersEndpoint.Map(app);
Library.Modules.Core.Identity.Features.ChangePassword.ChangePasswordEndpoint.Map(app);
Library.Modules.Core.Identity.Features.RefreshToken.RefreshTokenEndpoint.Map(app);
Library.Modules.Core.Identity.Features.Logout.LogoutEndpoint.Map(app);
Library.Modules.Core.Identity.Features.GetMyProfile.GetMyProfileEndpoint.Map(app);

// ── Catalog ───────────────────────────────────────────────────────────────────
AddBookEndpoint.Map(app);
Library.Modules.Core.Catalog.Features.UpdateBook.UpdateBookEndpoint.Map(app);
Library.Modules.Core.Catalog.Features.GetBookDetails.GetBookDetailsEndpoint.Map(app);
SearchBookEndpoint.Map(app);
ManageCopiesEndpoint.Map(app);
Library.Modules.Core.Catalog.Features.ManageAuthors.ManageAuthorsEndpoint.Map(app);
Library.Modules.Core.Catalog.Features.ManageCategories.ManageCategoriesEndpoint.Map(app);
Library.Modules.Core.Catalog.Features.UploadBookCover.UploadBookCoverEndpoint.Map(app);

// ── Circulation ───────────────────────────────────────────────────────────────
app.MapCirculationEndpoints();

// ── Billing ───────────────────────────────────────────────────────────────────
IssueFineEndpoint.Map(app);
PayFineEndpoint.Map(app);
Library.Modules.Core.Billing.Features.GetMyFines.GetMyFinesEndpoint.Map(app);
Library.Modules.Core.Billing.Features.GetAllFines.GetAllFinesEndpoint.Map(app);
Library.Modules.Core.Billing.Features.GetReaderOverdueCandidates.GetReaderOverdueCandidatesEndpoint.Map(app);
Library.Modules.Core.Billing.Features.IssueConsolidatedFine.IssueConsolidatedFineEndpoint.Map(app);

// ── Policy ────────────────────────────────────────────────────────────────────
Library.Modules.Core.Policy.Features.GetPublicPolicy.GetPublicPolicyEndpoint.Map(app);
Library.Modules.Core.Policy.Features.GetPolicyVersions.GetPolicyVersionsEndpoint.Map(app);
Library.Modules.Core.Policy.Features.CreatePolicyDraft.CreatePolicyDraftEndpoint.Map(app);
Library.Modules.Core.Policy.Features.UpdatePolicyVersion.UpdatePolicyVersionEndpoint.Map(app);
Library.Modules.Core.Policy.Features.DeletePolicyDraft.DeletePolicyDraftEndpoint.Map(app);
Library.Modules.Core.Policy.Features.PublishPolicyVersion.PublishPolicyVersionEndpoint.Map(app);
Library.Modules.Core.Policy.Features.CancelPolicyVersion.CancelPolicyVersionEndpoint.Map(app);

// ── Database Schema Migration & Default Admin Seeding ─────────────────────────
try
{
    var csb = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
    var targetDb = csb.Database;
    if (!string.IsNullOrEmpty(targetDb) && !targetDb.Equals("postgres", StringComparison.OrdinalIgnoreCase))
    {
        var adminCsb = new Npgsql.NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres" };
        await using var adminConn = new Npgsql.NpgsqlConnection(adminCsb.ConnectionString);
        await adminConn.OpenAsync();
        await using var checkCmd = adminConn.CreateCommand();
        checkCmd.CommandText = $"SELECT 1 FROM pg_database WHERE datname = '{targetDb}'";
        var exists = await checkCmd.ExecuteScalarAsync();
        if (exists == null)
        {
            await using var createCmd = adminConn.CreateCommand();
            createCmd.CommandText = $"CREATE DATABASE \"{targetDb}\"";
            await createCmd.ExecuteNonQueryAsync();
        }
    }
}
catch (Exception ex)
{
    app.Logger.LogWarning("Auto-create DB check skipped: {Msg}", ex.Message);
}

using (var scope = app.Services.CreateScope())
{
    var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    var catalogDb = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    var circulationDb = scope.ServiceProvider.GetRequiredService<CirculationDbContext>();
    var billingDb = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
    var notificationsDb = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
    var searchDb = scope.ServiceProvider.GetRequiredService<SearchDbContext>();
    var policyDb = scope.ServiceProvider.GetRequiredService<PolicyDbContext>();

    try
    {
        await identityDb.Database.MigrateAsync();
        await catalogDb.Database.MigrateAsync();
        await circulationDb.Database.MigrateAsync();
        await billingDb.Database.MigrateAsync();
        await notificationsDb.Database.MigrateAsync();
        await searchDb.Database.MigrateAsync();
        await policyDb.Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Lỗi khi chạy Migration: {Msg}", ex.Message);
        throw;
    }

    var sender = scope.ServiceProvider.GetRequiredService<ISender>();
    await sender.Send(new Library.Modules.Core.Identity.Contracts.SeedDefaultAdminCommand());
    await sender.Send(new Library.Modules.Core.Policy.Contracts.SeedDefaultPolicyCommand());
}

// ── Database Initializer ──────────────────────────────────────────────────────
await Library.Web.DbInitializer.InitializeAsync(app);

app.Run();
