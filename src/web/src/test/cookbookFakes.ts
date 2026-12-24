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

type Recipe = ReturnType<typeof makeCookbookItem>

export interface FakeCookbook {
  loose: string[]
  sections: { id: string; name: string; recipeIds: string[] }[]
}

/**
 * The answers of a server that keeps one cookbook as changes reach it: its automatic cover is the first recipe in its order.
 * `held` is the cookbook as the server has it now.
 */
export function makeCookbookServer(householdPath: string, cookbookId: string, recipes: Recipe[], start: FakeCookbook) {
  const held: FakeCookbook = structuredClone(start)
  const bookPath = `${householdPath}/cookbooks/${cookbookId}`
  const noContent = () => new Response(null, { status: 204 })
  const listOrder = () => [...held.loose, ...held.sections.flatMap((section) => section.recipeIds)]
  const findRecipe = (id: string) => recipes.find((recipe) => recipe.id === id)!

  function dropRecipe(id: string) {
    held.loose = held.loose.filter((other) => other !== id)
    for (const section of held.sections) section.recipeIds = section.recipeIds.filter((other) => other !== id)
  }

  const answers: Record<string, (request: Request) => Response | Promise<Response>> = {
    [`GET ${householdPath}/cookbooks`]: () => {
      const first = listOrder()[0]
      const cover = first ? { recipeId: first, title: findRecipe(first).title, chosen: false } : undefined
      return Response.json([makeListedCookbook(cookbookId, 'Weeknights', { recipeCount: listOrder().length, cover })])
    },
    [`GET ${bookPath}`]: () => Response.json({ id: cookbookId, name: 'Weeknights', recipes: listOrder().map(findRecipe), sections: held.sections }),
    [`PUT ${bookPath}/order`]: async (request) => {
      const order = (await request.json()) as { recipeIds: string[]; sections: { id: string; recipeIds: string[] }[] }
      held.loose = order.recipeIds
      held.sections = order.sections.map((section) => ({ ...held.sections.find((other) => other.id === section.id)!, recipeIds: section.recipeIds }))
      return noContent()
    },
  }

  for (const { id } of recipes) {
    answers[`DELETE ${bookPath}/recipes/${id}`] = () => {
      dropRecipe(id)
      return noContent()
    }
    answers[`PUT ${bookPath}/recipes/${id}`] = () => {
      if (!listOrder().includes(id)) held.loose.push(id)
      return noContent()
    }
  }
  return { answers, held }
}
