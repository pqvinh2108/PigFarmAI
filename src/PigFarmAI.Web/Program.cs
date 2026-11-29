
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. CẤU HÌNH SQL SERVER
// ==========================================

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chưa cấu hình ConnectionStrings:DefaultConnection. " +
        "Vui lòng kiểm tra appsettings.json hoặc " +
        "appsettings.Development.json.");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString);
});

builder.Services.AddDatabaseDeveloperPageExceptionFilter();


// ==========================================
// 2. ASP.NET CORE IDENTITY
// ==========================================

builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        // Giữ tương thích với tài khoản hiện tại.
        options.SignIn.RequireConfirmedAccount = false;

        // Chỉ bật sau khi OTP đã hoạt động đầy đủ.
        options.SignIn.RequireConfirmedEmail =
            builder.Configuration.GetValue<bool>(
                "Authentication:RequireConfirmedEmail",
                false);

        // Giữ chính sách mật khẩu hiện tại.
        if (builder.Environment.IsDevelopment())
        {
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
        }
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();


// ==========================================
// 3. GMAIL SMTP - EMAIL SENDER
// ==========================================

// Đăng ký dịch vụ gửi email cho ASP.NET Identity.
// Nếu dự án đã có IEmailSender riêng,
// cần chọn một implementation phù hợp,
// tránh đăng ký trùng không chủ ý.

builder.Services.AddTransient<
    Microsoft.AspNetCore.Identity.UI.Services.IEmailSender,
    GmailIdentityEmailSender>();


// ==========================================
// 4. MVC, RAZOR PAGES VÀ MEMORY CACHE
// ==========================================

builder.Services.AddControllersWithViews(options => options.Filters.Add<PeriodLockedExceptionFilter>());
builder.Services.AddMemoryCache();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

// -----------------------------------------------------
// Email & OTP services (real OTP)
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddTransient<IAppEmailSender, EmailSender>();   // MailKit email sender
builder.Services.AddTransient<IOtpService, OtpService>();    // OTP generator + validator
// -----------------------------------------------------

// ==========================================
// 5. SECURITY STAMP VALIDATION
// ==========================================

builder.Services.Configure<
    SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnValidatePrincipal = async cookie =>
    {
        await SecurityStampValidator
            .ValidatePrincipalAsync(cookie);

        if (cookie.Principal?.Identity?.IsAuthenticated != true)
            return;

        var users = cookie.HttpContext.RequestServices
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await users.GetUserAsync(cookie.Principal);

        if (user == null || !user.DangHoatDong)
        {
            cookie.RejectPrincipal();

            await cookie.HttpContext.SignOutAsync(
                IdentityConstants.ApplicationScheme);
        }
    };
});


// ==========================================
// 6. DỊCH VỤ QUẢN LÝ TRANG TRẠI
// ==========================================

builder.Services.AddScoped<
    ISoPhatSinhService,
    SoPhatSinhService>();

builder.Services.AddScoped<
    ILivestockAuthorizationService,
    LivestockAuthorizationService>();

builder.Services.AddScoped<
    ILoNuoiExcelImportService,
    LoNuoiExcelImportService>();

builder.Services.AddSingleton<
    ILivestockMetricService,
    LivestockMetricService>();

builder.Services.AddScoped<
    IFeedQuotaService,
    FeedQuotaService>();


// ==========================================
// 7. OPENAI CHAT SERVICE
// ==========================================

builder.Services.AddScoped<PeriodLockService>();
builder.Services.AddScoped<AdminTelemetryService>();
builder.Services.AddSingleton<AccountAvatarStore>();

builder.Services.Configure<OpenAiOptions>(
    builder.Configuration.GetSection("OpenAI"));

builder.Services.PostConfigure<OpenAiOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.ApiKey))
    {
        options.ApiKey =
            builder.Configuration["OPENAI_API_KEY"] ?? "";
    }
});

builder.Services.AddHttpClient<
    IOpenAiChatService,
    OpenAiChatService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});


// ==========================================
// 8. RATE LIMITER
// ==========================================

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;

    options.AddPolicy(
        "ai-chat",
        context =>
            System.Threading.RateLimiting
                .RateLimitPartition.GetFixedWindowLimiter(
                    context.User.FindFirst(
                        System.Security.Claims
                            .ClaimTypes.NameIdentifier
                    )?.Value ?? "anonymous",
                    _ => new System.Threading.RateLimiting
                        .FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

    options.OnRejected = async (context, token) =>
    {
        await context.HttpContext.Response
            .WriteAsJsonAsync(
                new
                {
                    error =
                        "Bạn đã gửi quá nhiều câu hỏi. " +
                        "Vui lòng chờ một phút rồi thử lại."
                },
                token);
    };
});


// ==========================================
// 9. BUILD APPLICATION
// ==========================================

var app = builder.Build();

// Báo lỗi schema ngay khi khởi động, trước khi seed hoặc phục vụ nghiệp vụ.
// Không tự áp dụng migrations lên database người dùng.
using (var schemaScope = app.Services.CreateScope())
{
    var database = schemaScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var pending = (await database.Database.GetPendingMigrationsAsync()).ToArray();
    if (pending.Length > 0)
        throw new InvalidOperationException(
            "Database chưa đúng phiên bản của ứng dụng. Hãy sao lưu database, rồi chạy " +
            "dotnet ef database update --project src/PigFarmAI.Web. Migrations còn thiếu: " + string.Join(", ", pending));
}


// ==========================================
// 10. KHỞI TẠO ROLE VÀ TÀI KHOẢN
// ==========================================

// Giữ nguyên cơ chế seed dữ liệu hiện có.
// Không tự động xóa hoặc tạo lại database.

if (builder.Configuration.GetValue(
        "SeedData:Enabled", true))
{
    using var scope = app.Services.CreateScope();

    var services = scope.ServiceProvider;

    await DbInitializer.SeedRolesAndDefaultUsersAsync(
        services,
        builder.Configuration);
}


// ==========================================
// 11. HTTP REQUEST PIPELINE
// ==========================================

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();


// ==========================================
// 12. STATIC FILES VÀ ROUTING
// ==========================================

// CSS/JS/ảnh trong wwwroot là công khai: không chạy lại Identity/SQL cho từng asset.
// Controller/Razor Pages vẫn đi qua xác thực và phân quyền đầy đủ.
app.MapStaticAssets().ShortCircuit();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();


// ==========================================
// 13. RUN APPLICATION
// ==========================================

app.Run();


// ==========================================
// 14. GMAIL SMTP EMAIL SENDER
// ==========================================

// Sử dụng cho ASP.NET Core Identity.
// Không tự tạo hoặc xác minh OTP.

public sealed class GmailIdentityEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;

    public GmailIdentityEmailSender(
        IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendEmailAsync(
        string email,
        string subject,
        string htmlMessage)
    {
        var smtp = _configuration.GetSection("Smtp");

        var host = smtp["Host"];
        var username = smtp["Username"];
        var password = smtp["Password"];
        var fromEmail = smtp["FromEmail"];
        var fromName = smtp["FromName"] ?? "PigFarmAI";

        var port = smtp.GetValue<int>("Port", 587);
        var enableSsl = smtp.GetValue<bool>(
            "EnableSsl", true);

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(fromEmail))
        {
            throw new InvalidOperationException(
                "Cấu hình SMTP chưa đầy đủ. " +
                "Kiểm tra Smtp trong appsettings " +
                "và Smtp:Password trong User Secrets.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(
                fromEmail, fromName),
            Subject = subject,
            Body = htmlMessage,
            IsBodyHtml = true,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };

        message.To.Add(email);

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            Credentials = new NetworkCredential(
                username, password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 30000
        };

        await client.SendMailAsync(message);
    }
}
