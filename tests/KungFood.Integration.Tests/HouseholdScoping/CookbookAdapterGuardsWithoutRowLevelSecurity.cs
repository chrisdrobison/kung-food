using KungFood.Integration.Tests.Cookbooks;

namespace KungFood.Integration.Tests.HouseholdScoping;

[InheritsTests, WithoutRowLevelSecurity]
public sealed class CookbookAdapterGuardsWithoutRowLevelSecurity : CookbookAdapterGuards;
