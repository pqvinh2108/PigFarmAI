namespace PigFarmAI.Web.Areas.Identity.Pages.Account;

/// <summary>
/// Model dùng chung cho khung đăng nhập / đăng ký dạng Sliding Panel.
/// </summary>
public sealed record AuthSlidingShellModel(
    bool IsRegisterMode,
    string? ReturnUrl,
    string? LoginEmail,
    bool LoginRememberMe,
    string? RegisterHoTen,
    string? RegisterEmail);

