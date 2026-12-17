namespace KungFood.DataSources.Postgres.Cookbooks;

internal static class CookbookEntityNames
{
    public const string NameIndex = "IX_Cookbooks_HouseholdId_NameKey";

    public const string SectionNameIndex = "IX_CookbookSections_HouseholdId_CookbookId_NameKey";
}
