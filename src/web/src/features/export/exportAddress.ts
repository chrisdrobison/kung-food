export const recipeExportAddress = (householdId: string, recipeId: string) =>
  `/api/households/${householdId}/recipes/${recipeId}/export`

export const householdExportAddress = (householdId: string) => `/api/households/${householdId}/export`
