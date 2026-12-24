/** Makes a recipe as a cookbook lists it. */
export const makeCookbookItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })

/** Makes a cookbook as the household's list answers it. */
export const makeListedCookbook = (id: string, name: string, more: Record<string, unknown> = {}) => ({
  id,
  name,
  recipeCount: 2,
  colour: 'Green',
  sharedWith: [] as string[],
  ...more,
})
