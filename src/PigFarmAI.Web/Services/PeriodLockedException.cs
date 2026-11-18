namespace PigFarmAI.Web.Services;
public sealed class PeriodLockedException(string message) : InvalidOperationException(message);