using Microsoft.AspNetCore.Identity;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Services;

static class PasswordPolicyChecks
{
    public static async Task RunAsync()
    {
        var user = new ApplicationUser { UserName = "nguyenvanan", Email = "an.nguyen@pigfarm.vn" };
        var strong = new StrongPasswordValidator();

        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("FAIL PasswordPolicy: " + message);
        }

        // Common password rejected
        var common = await strong.ValidateAsync(null!, user, "Admin@123");
        Require(!common.Succeeded && common.Errors.Any(e => e.Code == "PasswordTooCommon"),
            "common password rejected");

        // Contains username rejected
        var containsUser = await strong.ValidateAsync(null!, user, "Nguyenvanan@2026");
        Require(!containsUser.Succeeded && containsUser.Errors.Any(e => e.Code == "PasswordContainsAccountInfo"),
            "password containing username rejected");

        // Contains email local-part rejected
        var containsEmail = await strong.ValidateAsync(null!, user, "An.Nguyen@2026!");
        Require(!containsEmail.Succeeded && containsEmail.Errors.Any(e => e.Code == "PasswordContainsAccountInfo"),
            "password containing email local part rejected");

        // Strong password accepted
        var ok = await strong.ValidateAsync(null!, user, "TraiHeo@2026!");
        Require(ok.Succeeded, "strong password accepted");

        // Error translation covers all policy codes
        foreach (var code in new[]
        {
            "PasswordTooShort", "PasswordRequiresDigit", "PasswordRequiresLower",
            "PasswordRequiresUpper", "PasswordRequiresNonAlphanumeric",
            "PasswordRequiresUniqueChars", "PasswordContainsAccountInfo", "PasswordTooCommon"
        })
        {
            var translated = StrongPasswordValidator.TranslateError(new IdentityError { Code = code, Description = "raw" });
            Require(translated != "raw", $"error code {code} translates to Vietnamese");
        }

        Console.WriteLine("PASS: Strong password policy validator & Vietnamese error translations");
    }
}
