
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

builder.Services.AddHttpClient("PwnedPasswords", client =>
{
    client.BaseAddress = new Uri("https://api.pwnedpasswords.com/range/");
    client.Timeout = TimeSpan.FromSeconds(3);
    client.DefaultRequestHeaders.Add("Add-Padding", "true");
    client.MaxResponseContentBufferSize = 256 * 1024;
}).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() =>
    new HttpClientHandler { AllowAutoRedirect = false });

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

        // Chính sách mật khẩu mạnh (áp dụng thống nhất mọi môi trường).
        options.Password.RequiredLength = StrongPasswordValidator.MinLength;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredUniqueChars = StrongPasswordValidator.MinUniqueChars;

        // Khóa tạm khi nhập sai mật khẩu quá 5 lần liên tiếp.
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole>()
    .AddTokenProvider<LoginEmailOtp>(LoginEmailOtp.Provider)
    .AddPasswordValidator<StrongPasswordValidator>()
    .AddPasswordValidator<BreachedPasswordValidator>()
    .AddEntityFrameworkStores<ApplicationDbContext>();


// ==========================================
// 3–4. MVC, RAZOR PAGES, EMAIL VÀ OTP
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
builder.Services.AddTransient<IAppEmailSender, EmailSender>();
builder.Services.AddTransient<IEmailSender, EmailSender>();
builder.Services.AddTransient<IOtpService, OtpService>();
builder.Services.AddTransient<OtpService>();
builder.Services.AddTransient<LoginEmailOtp>();
builder.Services.Configure<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>(
    IdentityConstants.TwoFactorRememberMeScheme, cookie =>
    {
        cookie.ExpireTimeSpan = TimeSpan.FromDays(30);
        cookie.SlidingExpiration = false;
    });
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
builder.Services.AddScoped<AiRuntimeSettings>();
builder.Services.AddScoped<PigFarmAI.Web.Services.AiAssistant.IAiScopeResolver, PigFarmAI.Web.Services.AiAssistant.AiScopeResolver>();
builder.Services.AddScoped<PigFarmAI.Web.Services.AiAssistant.IAiFarmDataService, PigFarmAI.Web.Services.AiAssistant.AiFarmDataService>();
builder.Services.AddSingleton<AccountAvatarStore>();
builder.Services.AddSingleton<IRealtimeNotificationService, RealtimeNotificationService>();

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

builder.Services.Configure<GeminiOptions>(
    builder.Configuration.GetSection("Gemini"));

builder.Services.PostConfigure<GeminiOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.ApiKey))
    {
        options.ApiKey =
            builder.Configuration["GEMINI_API_KEY"] ?? "";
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
    options.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var page = context.GetRouteValue("page")?.ToString();
        if (!HttpMethods.IsPost(context.Request.Method) ||
            page is not ("/Account/Login" or "/Account/LoginWith2fa" or "/Account/LoginWithRecoveryCode" or "/Account/Register"))
            return System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("other");

        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) });
    });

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
                        "Bạn đã gửi quá nhiều yêu cầu. " +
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
