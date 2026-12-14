using KungFood.Integration.Tests.RowLevelSecurity;

namespace KungFood.Integration.Tests.HouseholdScoping;

[InheritsTests, WithoutRowLevelSecurity]
public class ShoppingListWithoutRowLevelSecurity : ShoppingListUnderRowLevelSecurity;
