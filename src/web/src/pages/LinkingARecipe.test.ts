import 'fake-indexeddb/auto'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem, RecipeUpdate } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { openRow } from '@/test/editor'
import { chooseFromMenu, closeMenu, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { doughId, household, householdId, pizzaId, pizzaWithDough } from '@/test/recipeFakes'
import { findDialog, readText } from '@/test/queries'

const recipes = `/api/households/${householdId}/recipes`
const makeItem = (id: string, title: string): RecipeListItem => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] })
const everyRecipe = [makeItem(doughId, 'Pizza dough'), makeItem(pizzaId, 'Pizza Margherita'), makeItem('s', 'Starter')]

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${recipes}`]: (request) => {
      const q = new URL(request.url).searchParams.get('q')
      return Response.json(q ? everyRecipe.filter((r) => r.title.toLowerCase().includes(q.toLowerCase())) : everyRecipe)
    },
    ...answers,
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const editPizza = (answers: Answers = {}) => open(`/recipes/${pizzaId}/edit`, { [`GET ${recipes}/${pizzaId}`]: () => Response.json(pizzaWithDough), ...answers })

const lineMenu = (app: App, line: number) => findMenuButton(app.root, `More for Ingredient ${line} of ingredient group 1`)!
const rows = () => [...document.body.querySelectorAll('[data-link-recipe-row]')].map((row) => readText(row))

const lineRows = ['Edit pizza dough', 'Edit 200 g mozzarella']
const openLine = async (app: App, line: number) => {
  if (!lineMenu(app, line)) await openRow(app.root, lineRows[line - 1]!)
}

async function makeEntriesOf(app: App, line: number) {
  await openLine(app, line)
  await openMenu(lineMenu(app, line))
  const names = findMenuEntries().map((entry) => readText(entry))
  await closeMenu()
  return names
}

async function pick(app: App, line: number, title: string) {
  await openLine(app, line)
  await chooseFromMenu(lineMenu(app, line), 'Link a recipe')
  await vi.waitFor(() => expect(rows()).toContain(title))
  ;[...document.body.querySelectorAll<HTMLElement>('[data-link-recipe-row]')].find((row) => readText(row) === title)!.click()
  await vi.waitFor(() => expect(findDialog()).toBeNull())
  await app.settle()
}

const save = (app: App) => pressAndWait(app.button('Save recipe'))

// A save opens this page; its first load can take longer than a wait allows.
beforeAll(() => import('./RecipePage.vue'))

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})

describe('the menu of an ingredient line', () => {
  it('offers Link a recipe on a line that is not linked', async () => {
    const app = await editPizza()

    expect(await makeEntriesOf(app, 2)).toEqual(['Put a heading above', 'Link a recipe'])
  })

  it('offers Change the linked recipe and Remove the recipe link on a linked line', async () => {
    const app = await editPizza()

    expect(await makeEntriesOf(app, 1)).toEqual(['Put a heading above', 'Change the linked recipe', 'Remove the recipe link'])
  })

  it('offers no link items to a household editing a shared cookbook, which still shows the link', async () => {
    const bakeId = '44444444-0000-4000-8000-000000000001'
    const shared = `${recipes.replace('/recipes', '')}/shared-cookbooks/${bakeId}`
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${pizzaId}/edit`, {
      [`GET ${shared}`]: () => Response.json({ id: bakeId, name: 'Pizza night', householdName: "Casey Cook's household", role: 'Editor', recipes: [makeItem(pizzaId, 'Pizza Margherita')], sections: [] }),
      [`GET ${shared}/recipes/${pizzaId}`]: () => Response.json(pizzaWithDough),
      [`PUT ${shared}/recipes/${pizzaId}`]: () => Response.json(pizzaWithDough),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-editor]')).not.toBeNull())

    expect(await makeEntriesOf(app, 1)).toEqual(['Put a heading above'])
    expect(readText(app.root.querySelector('[data-sub-recipe]'))).toBe('Recipe: Pizza dough')
    await save(app)
    const sent = (await app.requests.find((r) => r.method === 'PUT')!.json()) as RecipeUpdate
    expect(sent.ingredientGroups![0]!.lines![0]).toMatchObject({ id: 'dough', subRecipeId: doughId })
  })
})

describe('the picker', () => {
  it('is a dialog titled Link a recipe with one field, listing the recipes without the one being edited', async () => {
    const app = await editPizza()

    await openLine(app, 2)
    await chooseFromMenu(lineMenu(app, 2), 'Link a recipe')
    await vi.waitFor(() => expect(rows()).toHaveLength(2))

    expect(readText(findDialog()!.querySelector('h2, [role="heading"]'))).toBe('Link a recipe')
    expect(findDialog()!.querySelectorAll('input')).toHaveLength(1)
    expect(readText(findDialog()!.querySelector('label'))).toBe('Search recipes')
    expect(rows()).toEqual(['Pizza dough', 'Starter'])
  })

  it('searches the household\'s recipes as the text is typed and says when none match', async () => {
    const app = await editPizza()
    await openLine(app, 2)
    await chooseFromMenu(lineMenu(app, 2), 'Link a recipe')
    await vi.waitFor(() => expect(rows()).toHaveLength(2))
    const field = findDialog()!.querySelector<HTMLInputElement>('input')!

    field.value = 'star'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    await vi.waitFor(() => expect(rows()).toEqual(['Starter']))
    field.value = 'zzz'
    field.dispatchEvent(new Event('input', { bubbles: true }))

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-link-recipe-none]'))).toBe('No recipes match.'))
  })

  it('links the line to the chosen recipe, closes, says so under the line and sends the id on save', async () => {
    const app = await editPizza({ [`PUT ${recipes}/${pizzaId}`]: () => Response.json(pizzaWithDough) })

    await pick(app, 2, 'Starter')

    expect(readText(app.root.querySelectorAll('[data-sub-recipe]')[1])).toBe('Recipe: Starter')
    await save(app)
    const sent = (await app.requests.find((r) => r.method === 'PUT')!.json()) as RecipeUpdate
    expect(sent.ingredientGroups![0]!.lines![1]).toMatchObject({ text: '200 g mozzarella', subRecipeId: 's' })
    expect(sent.ingredientGroups![0]!.lines![0]).toMatchObject({ subRecipeId: doughId })
  })

  it('changes the recipe a linked line uses', async () => {
    const app = await editPizza()
    await openLine(app, 1)
    await chooseFromMenu(lineMenu(app, 1), 'Change the linked recipe')
    await vi.waitFor(() => expect(rows()).toContain('Starter'))
    ;[...document.body.querySelectorAll<HTMLElement>('[data-link-recipe-row]')].find((row) => readText(row) === 'Starter')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await app.settle()

    expect(readText(app.root.querySelector('[data-sub-recipe]'))).toBe('Recipe: Starter')
  })
})

describe('removing the link', () => {
  it('keeps the line and its text and sends no recipe for it', async () => {
    const app = await editPizza({ [`PUT ${recipes}/${pizzaId}`]: () => Response.json({ ...pizzaWithDough, version: 3 }) })

    await openLine(app, 1)
    await chooseFromMenu(lineMenu(app, 1), 'Remove the recipe link')

    await vi.waitFor(() => expect(app.root.querySelector('[data-sub-recipe]')).toBeNull())
    expect(app.input('Ingredient 1').value).toBe('1 batch pizza dough')
    await save(app)
    const sent = (await app.requests.find((r) => r.method === 'PUT')!.json()) as RecipeUpdate
    expect(sent.ingredientGroups![0]!.lines![0]).toMatchObject({ id: 'dough', text: '1 batch pizza dough' })
    expect(sent.ingredientGroups![0]!.lines![0]).not.toHaveProperty('subRecipeId')
  })
})

describe('a refused link', () => {
  it.each(['The linked recipe is not a recipe of this household.', 'A recipe cannot use itself.', 'That recipe already uses this one.'])(
    'shows %s at the line',
    async (sentence) => {
      const app = await editPizza({
        [`PUT ${recipes}/${pizzaId}`]: () =>
          Response.json(
            { type: 'urn:kungfood:problem:recipe-invalid', title: 'recipe-invalid', status: 400, detail: sentence, field: 'ingredientGroups[0].lines[0].subRecipeId' },
            { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
          ),
      })
      await openLine(app, 1)
      app.type(app.input('Ingredient 1'), '2 batches pizza dough')
      await app.settle()

      await save(app)

      const shown = app.root.querySelector('[data-sub-recipe-error]')
      expect(readText(shown)).toBe(sentence)
      expect(shown!.closest('li')!.querySelector('input')!.getAttribute('name')).toBe('ingredientGroups[0].lines[0].text')
    },
  )
})
