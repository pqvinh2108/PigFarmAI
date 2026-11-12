using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        // Cho phép mật khẩu chữ thường và số trong môi trường phát triển local.
        if (builder.Environment.IsDevelopment())
        {
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
        }
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnValidatePrincipal = async cookie =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(cookie);
        if (cookie.Principal?.Identity?.IsAuthenticated != true) return;
        var users = cookie.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.GetUserAsync(cookie.Principal);
        if (user == null || !user.DangHoatDong)
        {
            cookie.RejectPrincipal();
            await cookie.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
});

// Đăng ký các dịch vụ nghiệp vụ
builder.Services.AddScoped<PigFarmAI.Web.Services.ISoPhatSinhService, PigFarmAI.Web.Services.SoPhatSinhService>();
builder.Services.AddScoped<PigFarmAI.Web.Services.ILivestockAuthorizationService, PigFarmAI.Web.Services.LivestockAuthorizationService>();

builder.Services.Configure<PigFarmAI.Web.Services.OpenAiOptions>(builder.Configuration.GetSection("OpenAI"));
builder.Services.PostConfigure<PigFarmAI.Web.Services.OpenAiOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.ApiKey)) options.ApiKey = builder.Configuration["OPENAI_API_KEY"] ?? "";
});
builder.Services.AddHttpClient<PigFarmAI.Web.Services.IOpenAiChatService, PigFarmAI.Web.Services.OpenAiChatService>(client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("ai-chat", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, token) => await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Bạn đã gửi quá nhiều câu hỏi. Vui lòng chờ một phút rồi thử lại." }, token);
});

var app = builder.Build();

// Seed các vai trò hệ thống và tài khoản mặc định (mật khẩu lấy từ User Secrets)
if (builder.Configuration.GetValue("SeedData:Enabled", true))
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbInitializer.SeedRolesAndDefaultUsersAsync(services, builder.Configuration);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
