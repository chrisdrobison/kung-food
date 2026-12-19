using KungFood.Application.Admin;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class AdminMapping
{
    public static AdminOverview ToDetail(this AdminOverviewSummary summary) =>
        new(summary.InstanceAdmins);
}
