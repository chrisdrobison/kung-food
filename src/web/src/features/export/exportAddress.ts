export const buildRecipeExportAddress = (householdId: string, recipeId: string) =>
  `/api/households/${householdId}/recipes/${recipeId}/export`

export const buildHouseholdExportAddress = (householdId: string) => `/api/households/${householdId}/export`
