using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace PigFarmAI.Web.Models.ViewModels;

public sealed class AdminEditUserViewModel
{
    [Required]
    public string UserId { get; set; } = "";
    [Required]
    public string ConcurrencyStamp { get; set; } = "";
    [BindNever, ValidateNever]
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Nhập họ và tên.")]
    [StringLength(100, ErrorMessage = "Họ và tên tối đa 100 ký tự.")]
    [Display(Name = "Họ và tên")]
    public string HoTen { get; set; } = "";

    [Required(ErrorMessage = "Nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    [StringLength(256)]
    [Display(Name = "Email")]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ.")]
    [StringLength(30)]
    [Display(Name = "Số điện thoại")]
    public string? PhoneNumber { get; set; }
}

public sealed record AdminDeleteUserViewModel(string UserId, string UserName, string HoTen, string? BlockReason);

public sealed class AdminSettingsViewModel
{
    [Display(Name = "Bật hỏi đáp AI")]
    public bool AiEnabled { get; set; } = true;

    [Display(Name = "Mô hình AI (OpenAI / Gemini)")]
    [RegularExpression(@"[A-Za-z0-9][A-Za-z0-9:._-]{0,99}", ErrorMessage = "Tên mô hình không hợp lệ.")]
    public string? ModelOverride { get; set; }

    public Guid Revision { get; set; }
    [BindNever]
    public string DefaultModel { get; set; } = "";
    [BindNever]
    public string DefaultGeminiModel { get; set; } = "";
    [BindNever]
    public bool ApiKeyConfigured { get; set; }
    [BindNever]
    public bool GeminiKeyConfigured { get; set; }
}
