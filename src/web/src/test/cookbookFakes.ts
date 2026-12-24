import { makeProblemResponse } from './authFakes'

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
 * The answers of a server that keeps one cookbook as changes reach it, and refuses what the real one refuses: an order that
 * does not hold exactly its recipes and sections, and a section name already taken. Its automatic cover is the first recipe in
 * its order. `held` is the cookbook as the server has it now.
 */
export function makeCookbookServer(householdPath: string, cookbookId: string, recipes: Recipe[], start: FakeCookbook) {
  const held: FakeCookbook = structuredClone(start)
  const bookPath = `${householdPath}/cookbooks/${cookbookId}`
  const noContent = () => new Response(null, { status: 204 })
  const listOrder = () => [...held.loose, ...held.sections.flatMap((section) => section.recipeIds)]
  const findRecipe = (id: string) => recipes.find((recipe) => recipe.id === id)!
  const sortIds = (ids: string[]) => [...ids].sort().join()
  const isNameTaken = (name: string, sectionId?: string) =>
    held.sections.some((section) => section.id !== sectionId && section.name.toLowerCase() === name.toLowerCase())
  const refuseTakenName = () => makeProblemResponse(409, 'cookbook-section-name-taken', 'There is already a section with that name.')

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
    [`GET ${bookPath}`]: () => Response.json({ id: cookbookId, name: 'Weeknights', colour: 'Green', recipes: listOrder().map(findRecipe), sections: held.sections }),
    [`PUT ${bookPath}/order`]: async (request) => {
      const order = (await request.json()) as { recipeIds: string[]; sections: { id: string; recipeIds: string[] }[] }
      const sent = [...order.recipeIds, ...order.sections.flatMap((section) => section.recipeIds)]
      if (sortIds(sent) !== sortIds(listOrder()) || sortIds(order.sections.map((s) => s.id)) !== sortIds(held.sections.map((s) => s.id)))
        return makeProblemResponse(409, 'cookbook-order-mismatch', 'The order does not match the cookbook.')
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

  function answerSection(id: string) {
    answers[`PUT ${bookPath}/sections/${id}`] = async (request) => {
      const { name } = (await request.json()) as { name: string }
      if (isNameTaken(name, id)) return refuseTakenName()
      const section = held.sections.find((other) => other.id === id)!
      section.name = name
      return Response.json(section)
    }
    answers[`DELETE ${bookPath}/sections/${id}`] = () => {
      held.loose.push(...(held.sections.find((section) => section.id === id)?.recipeIds ?? []))
      held.sections = held.sections.filter((section) => section.id !== id)
      return noContent()
    }
  }

  // Routes are looked up by their exact path, so the ids of sections made later are decided now.
  const madeIds = Array.from({ length: 5 }, (_, at) => `77777777-0000-4000-8000-00000000000${at + 1}`)
  for (const id of [...start.sections.map((section) => section.id), ...madeIds]) answerSection(id)
  let made = 0
  answers[`POST ${bookPath}/sections`] = async (request) => {
    const { name } = (await request.json()) as { name: string }
    if (isNameTaken(name)) return refuseTakenName()
    const section = { id: madeIds[made++]!, name, recipeIds: [] }
    held.sections.push(section)
    return Response.json(section, { status: 201 })
  }

  return { answers, held }
}
