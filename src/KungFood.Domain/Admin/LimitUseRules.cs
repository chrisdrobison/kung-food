namespace KungFood.Domain.Admin;

/// <summary>Judges a use of money or bytes against its limit.</summary>
public static class LimitUseRules
{
    /// <summary>Reached at or over the limit, close from 90 % of it, else fine; no limit, or a limit of 0, is always fine.</summary>
    public static LimitUse JudgeUse(decimal used, decimal? limit) =>
        limit is not { } most || most == 0m ? LimitUse.Fine
        : used >= most ? LimitUse.Reached
        : used >= most * 0.9m ? LimitUse.Close
        : LimitUse.Fine;
}
