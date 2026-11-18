using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
namespace PigFarmAI.Web.Services;

// Covers existing form actions that do not catch save errors themselves.
public sealed class PeriodLockedExceptionFilter(ITempDataDictionaryFactory tempData) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not PeriodLockedException locked) return;
        if (context.HttpContext.Request.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true)
            context.Result = new ObjectResult(new { error = locked.Message }) { StatusCode = 409 };
        else
        {
            tempData.GetTempData(context.HttpContext)["ErrorMessage"] = locked.Message;
            context.Result = new RedirectToActionResult("Index", "Home", null);
        }
        context.ExceptionHandled = true;
    }
}