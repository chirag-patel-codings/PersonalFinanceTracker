
using Dapper;
using Microsoft.AspNetCore.Authentication.Cookies;
using MySql.Data.MySqlClient;
using PersonalFinanceTracker.Contracts;
using PersonalFinanceTracker.Models.Authentication;
using PersonalFinanceTracker.Services.BulkUpload;
using PersonalFinanceTracker.Services.Communications;
using PersonalFinanceTracker.Services.Contracts;
using PersonalFinanceTracker.Services.CSVUpload;
using PersonalFinanceTracker.Services.Handler;
using PersonalFinanceTracker.Services.Plaid;
using PersonalFinanceTracker.Services.Repository;
using PersonalFinanceTracker.Services.TransactionRules;
using Serilog;
using Syncfusion.EJ2.Spreadsheet;
using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// On Windows Azure App Service, Environment.GetEnvironmentVariable("HOME") returns "D:\home"
string homeDirectory = Environment.GetEnvironmentVariable("HOME");

// Fallback to local relative path if running on your local development machine
string logPath = string.IsNullOrEmpty(homeDirectory)
    ? "Logs/app-errors-.txt"
    : Path.Combine(homeDirectory, "LogFiles", "app-errors-.txt");

// Configure Serilog to write Errors to the correct path
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Error() // Only track Errors and Critical crashes
    .WriteTo.File(
        path: logPath, 
        rollingInterval: RollingInterval.Day, // Creates a new file every day (app-errors-20260618.txt)
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}"
    )
    .CreateLogger();

// Tell ASP.NET Core to use Serilog for logging
builder.Host.UseSerilog();

// Register Dapper type handler
SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

// REGISTER CORS SERVICE (For 'Plaid' integration)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// REGISTER THE HTTP CLIENT FACTORY:
builder.Services.AddHttpClient();

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.WriteAsString;
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;    // Converts the Property Names of the members to "CamelCase"
        // options.JsonSerializerOptions.PropertyNamingPolicy = null;   // Does No Conversion to Property Names
    });
builder.Services.AddHttpContextAccessor();   // To Get httpContext in custom classes other than Controller

// DATABASE CONNECTION AND 'INTERFACE' DEPENDANCY IS ADDED TO THE 'Services' HERE...
/*
builder.Services.AddScoped<IDbConnection>((s) =>
{
    IDbConnection conn = new MySqlConnection(builder.Configuration.GetConnectionString("pft_con_str"));
    conn.Open();
    return conn;
});
*/

// DATABASE CONNECTION AND 'INTERFACE' DEPENDANCY IS ADDED TO THE 'Services' HERE...
builder.Services.AddScoped<IDbConnectionFactory, DbConnectionFactory>();

builder.Services.AddTransient<IUserRegistrationRepository, UserRegistrationRepository>();
builder.Services.AddTransient<IUserRepository, UserRepository>();
builder.Services.AddScoped<ISessionUser, SessionUser>();
builder.Services.AddTransient<IEmailService, EmailService>();
builder.Services.AddTransient<ICategoryRepository, CategoryRepository>();
builder.Services.AddTransient<ITagRepository, TagRepository>();
builder.Services.AddTransient<IAccountRepository, AccountRepository>();
builder.Services.AddTransient<IBudgetDetailsRepository, BudgetDetailsRepository>();
builder.Services.AddTransient<IBudgetRepository, BudgetRepository>();
builder.Services.AddTransient<IGoalRepository, GoalRepository>();
builder.Services.AddTransient<ITransactionRepository, TransactionRepository>();
builder.Services.AddTransient<IRecurringRepository, RecurringRepository>();
builder.Services.AddTransient<ITransactionRuleRepository, TransactionRuleRepository>();
builder.Services.AddTransient<ITransactionRuleService, TransactionRuleService>();
builder.Services.AddTransient<IBulkImportTemplateRepository, BulkImportTemplateRepository>();
builder.Services.AddTransient<IReportRepository, ReportRepository>();
builder.Services.AddTransient<IBulkUploadService, BulkUploadService>();
builder.Services.AddTransient<IPlaidService, PlaidService>();


// Adding Authenication/Authorization Cookies (for log-in functionality)!!!
builder.Services.AddAuthentication();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/auth/login";
        options.AccessDeniedPath = "/auth/accessdenied";
    });
builder.Services.AddAuthorization();    // required for ClaimsPrincipal authentication!

// Syncfusion Registration
IConfiguration _config = builder.Configuration;
Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(_config["LicenseKeys:SyncFusion"]);

var app = builder.Build();

// Custom code to set Error Handler in Global Scope
// catch all crashes globally and send users to /Error
app.UseExceptionHandler("/Error");

// Catch 404 (Not Found) or 403 (Forbidden) errors and send them to the same controller
app.UseStatusCodePagesWithReExecute("/Error/{0}");

// tells the browser that the application must only be accessed via secure HTTPS connections, never insecure HTTP
app.UseHsts();

// automatically redirects incoming HTTP requests to HTTPS
app.UseHttpsRedirection();

// core job is to examine incoming HTTP requests and figure out which endpoint
// (such as a controller action, Razor Page, or Minimal API route) should handle them
app.UseRouting();

// Add CORS into the HTTP pipeline. Uses the above configuration for CORS. (MUST be before MapControllers)
app.UseCors("AllowAllPolicy");

// Required for Authentication and Authorization!!!
app.UseAuthentication();
app.UseAuthorization();

// serves static files like CSS, JavaScript, and images (typically stored in wwwroot)
// with advanced performance enhancements built right in.
app.MapStaticAssets();

// defines convention-based routing for MVC. 
// tells the framework how to map incoming URL paths to specific controllers and actions when using traditional MVC views
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

/*
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets(); 

 */

// Assign ContentRootPath instead of WebRootPath
CSVFileService.FolderContentRootPath = app.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

app.Run();


// To let WebApplicationFactory<Program> access it from test project
// (as 'Program' class is partial internally from .net version 6 onwards!!!)
public partial class Program { }
