import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { NewRecipe, RecipeDetail, RecipeUpdate } from '@/api'
import { clearOffline, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { chooseFromMenu, readEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, linkedSoup, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'

const recipes = `/api/households/${householdId}/recipes`
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeRefusalResponse = (status: number, slug: string, detail: string, extra: object = {}) =>
  Response.json(
    { type: `urn:kungfood:problem:${slug}`, title: slug, status, detail, ...extra },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )

const saveRecipeInEditor = (over: Partial<RecipeDetail> = {}): RecipeDetail => ({
  ...soup,
  id: 'new-recipe',
  title: 'Flatbread',
  version: 1,
  ...over,
})

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>

const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const bodyOf = async <T>(app: App, method: string) => {
  const request = app.requests.find((r) => r.method === method && new URL(r.url).pathname.startsWith(recipes))
  return request ? ((await request.json()) as T) : undefined
}

const save = (app: App) => pressAndWait(app.button('Save recipe'))

const typeLine = async (app: App, text: string) => {
  app.type(app.input('Ingredient 1'), text)
  await app.settle()
}

const lineMenu = (app: App, line = 1, group = 1) => findMenuButton(app.root, `More for Ingredient ${line} of ingredient group ${group}`)!

const showParts = async (app: App, line = 1) => {
  await chooseFromMenu(lineMenu(app, line), 'Show the parts')
  await vi.waitFor(() => expect(app.input('Quantity')).not.toBeNull())
}

const findAllFieldsOf = (app: App, label: string) =>
  [...app.root.querySelectorAll('label')].filter((l) => l.textContent?.trim() === label)

// A save opens this page; its first load can take longer than a wait allows.
beforeAll(() => import('./RecipePage.vue'))

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('the chips on a line', () => {
  it('appear as the text is typed, without separate boxes being filled', async () => {
    const app = await open('/recipes/new')
    app.type(app.input('Ingredient 1'), '1 1/2 cups flour, sifted')
    await app.settle()
    await showParts(app)
    expect(app.input('Quantity').value).toBe('1 1/2')
    expect((app.root.querySelector('select[name="ingredientGroups[0].lines[0].unit"]') as HTMLSelectElement).value).toBe('cup')
    expect(app.input('Food').value).toBe('flour')
    expect(app.input('Note').value).toBe('sifted')
  })

  it('keep a correction and send it with the original text', async () => {
    const app = await open('/recipes/new', { [`POST ${recipes}`]: () => Response.json(saveRecipeInEditor(), { status: 201 }) })
    app.type(app.input('Title'), 'Flatbread')
    await typeLine(app, '2 cups flour')
    await showParts(app)
    app.type(app.input('Quantity'), '2 1/2')
    await save(app)
    const line = (await bodyOf<NewRecipe>(app, 'POST'))!.ingredientGroups![0]!.lines![0]
    expect(line).toMatchObject({ text: '2 cups flour', quantity: { numerator: 5, denominator: 2 }, unit: 'cup', food: 'flour' })
  })

  it('say so when editing the text replaces a correction', async () => {
    const app = await open('/recipes/new')
    await typeLine(app, '2 cups flour')
    await showParts(app)
    app.type(app.input('Food'), 'rye flour')
    await app.settle()
    await typeLine(app, '3 cups flour')
    await app.settle()
    expect(app.root.textContent).toContain('The text changed, so its parts were read again.')
    expect(app.input('Food').value).toBe('flour')
  })
})

describe('saving a new recipe', () => {
  it('sends the recipe, keeps the offline copy and shows the recipe', async () => {
    const created = saveRecipeInEditor()
    const app = await open('/recipes/new', {
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    await writeOffline(`recipes:${householdId}`, [{ id: 'z', title: 'Zucchini', createdAt: created.createdAt }])
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Ingredient 1'), '1 1/2 cups flour, sifted')
    app.type(app.input('Step 1'), 'Knead.')
    await save(app)

    expect(await bodyOf<NewRecipe>(app, 'POST')).toEqual({
      title: 'Flatbread',
      ingredientGroups: [
        {
          name: null,
          lines: [
            {
              text: '1 1/2 cups flour, sifted',
              quantity: { numerator: 3, denominator: 2 },
              quantityTo: null,
              unit: 'cup',
              food: 'flour',
              note: 'sifted',
            },
          ],
        },
      ],
      stepGroups: [{ name: null, steps: [{ text: 'Knead.', links: [] }] }],
    })
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/new-recipe'))
    expect(await readOffline<RecipeDetail>(`recipe:${householdId}:new-recipe`)).toMatchObject({ title: 'Flatbread' })
    const list = await readOffline<{ title: string }[]>(`recipes:${householdId}`)
    expect(list?.map((r) => r.title)).toEqual(['Flatbread', 'Zucchini'])
  })

  it('names the missing title, moves focus to it and sends nothing', async () => {
    const app = await open('/recipes/new')
    await save(app)
    const title = app.input('Title')
    expect(title.getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(title)
    expect(app.root.textContent).toContain('Enter a title for the recipe.')
    await vi.waitFor(() => expect(app.root.querySelector('[role="alert"]')).not.toBeNull())
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
    expect(app.where().fullPath).toBe('/recipes/new')
  })

  it('keeps the blank rows after a failed save, so the line can be typed without adding one', async () => {
    const app = await open('/recipes/new', { [`POST ${recipes}`]: () => Response.json(saveRecipeInEditor(), { status: 201 }) })
    await save(app)
    expect(findAllFieldsOf(app, 'Ingredient 1')).toHaveLength(1)
    expect(findAllFieldsOf(app, 'Step 1')).toHaveLength(1)
    app.type(app.input('Title'), 'Flatbread')
    await typeLine(app, '2 cups flour')
    await save(app)
    const body = (await bodyOf<NewRecipe>(app, 'POST'))!
    expect(body.ingredientGroups![0]!.lines![0]).toMatchObject({ text: '2 cups flour', food: 'flour' })
    expect(body.ingredientGroups![0]!.lines).toHaveLength(1)
  })

  it('shows a recipe-invalid message at the field the problem names and focuses it', async () => {
    const app = await open('/recipes/new', {
      [`POST ${recipes}`]: () =>
        makeRefusalResponse(400, 'recipe-invalid', "The recipe's ingredientGroups[0].lines[0].unit needs a quantity.", {
          field: 'ingredientGroups[0].lines[0].unit',
        }),
    })
    app.type(app.input('Title'), 'Flatbread')
    await typeLine(app, '2 cups flour')
    await showParts(app)
    app.type(app.input('Quantity'), '')
    await save(app)
    const unit = app.root.querySelector<HTMLSelectElement>('select[name="ingredientGroups[0].lines[0].unit"]')!
    expect(unit.getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(unit)
    expect(document.getElementById(unit.getAttribute('aria-describedby')!)?.textContent).toContain('needs a quantity')
    expect(app.where().fullPath).toBe('/recipes/new')
  })

  it('shows an error on the quantity chip when the amount cannot be read', async () => {
    const app = await open('/recipes/new')
    app.type(app.input('Title'), 'Flatbread')
    await typeLine(app, '2 cups flour')
    await showParts(app)
    app.type(app.input('Quantity'), 'lots')
    await save(app)
    expect(document.activeElement).toBe(app.input('Quantity'))
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('says the recipe was not saved when the server cannot be reached, and keeps the form', async () => {
    const app = await open('/recipes/new')
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Step 1'), 'Knead.')
    await save(app)
    await expectToast(/The recipe was not saved.*What you typed is still here/)
    expect(app.input('Title').value).toBe('Flatbread')
    expect(app.input('Step 1').value).toBe('Knead.')
    expect(app.where().fullPath).toBe('/recipes/new')
  })
})

describe('editing a recipe', () => {
  const openRecipeEditor = (answers: Answers = {}) =>
    open(`/recipes/${soupId}/edit`, { [`GET ${recipes}/${soupId}`]: () => Response.json(soup), ...answers })

  it('fills the form from the saved recipe', async () => {
    const app = await openRecipeEditor()
    expect(app.input('Title').value).toBe('Lentil soup')
    expect(app.input('Ingredient 1').value).toBe('1/3 cup flour')
    expect(app.input('Step 2').value).toBe('Add the lentils.')
  })

  it('sends the version and the ids it kept, then shows the recipe', async () => {
    let current = soup
    const app = await openRecipeEditor({
      [`GET ${recipes}/${soupId}`]: () => Response.json(current),
      [`PUT ${recipes}/${soupId}`]: () => Response.json((current = { ...soup, title: 'Better soup', version: 2 })),
    })
    app.type(app.input('Title'), 'Better soup')
    await save(app)
    const body = (await bodyOf<RecipeUpdate>(app, 'PUT'))!
    expect(body.version).toBe(1)
    expect(body.title).toBe('Better soup')
    expect(body.ingredientGroups!.map((g) => g.id)).toEqual(['g1', 'g2'])
    expect(body.ingredientGroups![0]!.lines!.map((l) => l.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(body.stepGroups![0]!.steps!.map((s) => s.id)).toEqual(['a', 'b'])
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/${soupId}`))
    expect(await readOffline<RecipeDetail>(`recipe:${householdId}:${soupId}`)).toMatchObject({ title: 'Better soup', version: 2 })
  })

  it('says someone else saved first, keeps what was typed and offers the latest version', async () => {
    let reads = 0
    const app = await openRecipeEditor({
      [`GET ${recipes}/${soupId}`]: () => Response.json(reads++ === 0 ? soup : { ...soup, title: 'Their soup', version: 3 }),
      [`PUT ${recipes}/${soupId}`]: () => makeRefusalResponse(409, 'recipe-changed', 'The recipe was changed.'),
    })
    app.type(app.input('Title'), 'My soup')
    await save(app)
    expect(app.root.textContent).toContain('Someone else saved this recipe first')
    expect(app.input('Title').value).toBe('My soup')
    expect(app.where().fullPath).toBe(`/recipes/${soupId}/edit`)

    app.button('Load the latest version').click()
    await vi.waitFor(() => expect(app.input('Title').value).toBe('Their soup'))
    expect(app.root.textContent).not.toContain('Someone else saved this recipe first')
  })

  it('does not open for editing from the copy saved on the device', async () => {
    await writeOffline(`recipe:${householdId}:${soupId}`, soup)
    await writeOffline('household', householdId)
    const app = await open(`/recipes/${soupId}/edit`, { 'GET /api/households': () => Response.json([household]) })
    await app.settle()
    expect(app.root.textContent).toContain('Editing needs a connection')
    expect(app.root.querySelector('form')).toBeNull()
  })
})

describe('leaving with unsaved changes', () => {
  it('asks first, and stays when the person says no', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    const app = await open('/recipes/new')
    app.type(app.input('Title'), 'Flatbread')
    await app.router.push('/recipes').catch(() => undefined)
    await flushPromises()
    expect(confirm).toHaveBeenCalledOnce()
    expect(app.where().fullPath).toBe('/recipes/new')
  })

  it('leaves when the person agrees', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    const app = await open('/recipes/new', { [`GET ${recipes}`]: () => Response.json([]) })
    app.type(app.input('Title'), 'Flatbread')
    await app.router.push('/recipes')
    expect(app.where().fullPath).toBe('/recipes')
  })

  it('does not ask when nothing changed', async () => {
    const confirm = vi.spyOn(window, 'confirm')
    const app = await open('/recipes/new', { [`GET ${recipes}`]: () => Response.json([]) })
    await app.router.push('/recipes')
    expect(confirm).not.toHaveBeenCalled()
  })

  it('asks the browser before the page unloads, only when something changed', async () => {
    const app = await open('/recipes/new')
    const dispatchUnload = () => {
      const event = new Event('beforeunload', { cancelable: true })
      window.dispatchEvent(event)
      return event.defaultPrevented
    }
    expect(dispatchUnload()).toBe(false)
    app.type(app.input('Title'), 'Flatbread')
    expect(dispatchUnload()).toBe(true)
  })
})

describe('adding and removing', () => {
  it('adds the next line on Enter in the last line and removes a line', async () => {
    const app = await open('/recipes/new')
    const first = app.input('Ingredient 1')
    app.type(first, '1 cup rice')
    first.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    await app.settle()
    expect(findAllFieldsOf(app, 'Ingredient 2')).toHaveLength(1)
    expect(document.activeElement).toBe(app.input('Ingredient 2'))

    await chooseFromMenu(lineMenu(app, 2), 'Remove')
    await vi.waitFor(() => expect(findAllFieldsOf(app, 'Ingredient 2')).toHaveLength(0))
  })

  it('adds an ingredient group and a step group', async () => {
    const app = await open('/recipes/new')
    app.root.querySelector<HTMLButtonElement>('button[aria-label="Add a group to ingredients"]')!.click()
    app.root.querySelector<HTMLButtonElement>('button[aria-label="Add a group to steps"]')!.click()
    await app.settle()
    expect(app.root.querySelector('[aria-label="ingredient group 2"]')).not.toBeNull()
    expect(app.root.querySelector('[aria-label="step group 2"]')).not.toBeNull()
  })
})

describe('linking an ingredient in a step', () => {
  const typeAt = async (app: App, label: string, text: string) => {
    const area = app.input(label)
    area.value = text
    area.setSelectionRange(text.length, text.length)
    area.dispatchEvent(new Event('input', { bubbles: true }))
    await app.settle()
    return area
  }

  const findAllOptions = (app: App) => [...app.root.querySelectorAll<HTMLElement>('[role="option"]')]

  const pick = async (app: App, at: number) => {
    const option = findAllOptions(app)[at]!
    option.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }))
    option.click()
    await app.settle()
  }

  it('shows the picked line inline as a chip, and sends the link by ref with the new line', async () => {
    const created = saveRecipeInEditor()
    const app = await open('/recipes/new', {
      [`POST ${recipes}`]: () => Response.json(created, { status: 201 }),
      [`GET ${recipes}/new-recipe`]: () => Response.json(created),
    })
    app.type(app.input('Title'), 'Omelette')
    app.type(app.input('Ingredient 1'), '2 eggs')
    await typeAt(app, 'Step 1', 'Whisk @e')
    expect(findAllOptions(app).map((o) => o.textContent)).toEqual(['eggs2 eggs'])

    await pick(app, 0)

    expect(app.input('Step 1').value).toBe('Whisk eggs')
    expect(app.root.querySelector('[aria-label="Ingredients linked in step 1"]')?.textContent).toContain('eggs')
    await save(app)
    const body = (await bodyOf<NewRecipe>(app, 'POST'))!
    const link = body.stepGroups![0]!.steps![0]!.links![0]!
    expect(body.stepGroups![0]!.steps![0]).toMatchObject({ text: 'Whisk eggs' })
    expect(link).toMatchObject({ lineId: null, start: 6, length: 4 })
    expect(body.ingredientGroups![0]!.lines![0]).toMatchObject({ text: '2 eggs', ref: link.lineRef })
  })

  it('removes only the link when its chip is removed', async () => {
    const app = await open(`/recipes/${soupId}/edit`, { [`GET ${recipes}/${soupId}`]: () => Response.json(linkedSoup) })
    const list = () => app.root.querySelector('[aria-label="Ingredients linked in step 1"]')
    expect(list()?.textContent).toContain('olive oil')

    app.root.querySelector<HTMLButtonElement>('[aria-label="Remove the link to olive oil from step 1"]')!.click()
    await app.settle()

    expect(list()).toBeNull()
    expect(app.input('Step 1').value).toBe('Warm the oil.')
  })

  it('keeps the step text and drops the link when the linked line is removed, and saves', async () => {
    const app = await open(`/recipes/${soupId}/edit`, {
      [`GET ${recipes}/${soupId}`]: () => Response.json(linkedSoup),
      [`PUT ${recipes}/${soupId}`]: () => Response.json({ ...linkedSoup, version: 2 }),
    })
    await chooseFromMenu(lineMenu(app, 1, 2), 'Remove')
    await vi.waitFor(() => expect(app.root.querySelector('[aria-label="Ingredients linked in step 1"]')).toBeNull())
    expect(app.input('Step 1').value).toBe('Warm the oil.')

    await save(app)

    const body = (await bodyOf<RecipeUpdate>(app, 'PUT'))!
    expect(body.stepGroups![0]!.steps![0]).toEqual({ id: 'a', text: 'Warm the oil.', links: [] })
    expect(body.stepGroups![0]!.steps![1]!.links).toHaveLength(2)
  })

  it('opens a recipe cached before links existed', async () => {
    const cached = JSON.parse(JSON.stringify(soup)) as RecipeDetail
    for (const group of cached.stepGroups) for (const step of group.steps) delete (step as { links?: unknown }).links
    const app = await open(`/recipes/${soupId}/edit`, { [`GET ${recipes}/${soupId}`]: () => Response.json(cached) })
    expect(app.input('Step 1').value).toBe('Warm the oil.')
    expect(app.root.querySelector('[aria-label^="Ingredients linked in step"]')).toBeNull()
  })

  it('shows a refused link at the step it is in', async () => {
    const app = await open(`/recipes/${soupId}/edit`, {
      [`GET ${recipes}/${soupId}`]: () => Response.json(linkedSoup),
      [`PUT ${recipes}/${soupId}`]: () =>
        makeRefusalResponse(400, 'recipe-invalid', "The recipe's stepGroups[0].steps[0].links[0].lineId is not a line of this recipe.", {
          field: 'stepGroups[0].steps[0].links[0].lineId',
        }),
    })
    await save(app)
    expect(app.root.textContent).toContain('is not a line of this recipe')
    expect(app.input('Step 1').getAttribute('aria-invalid')).toBe('true')
  })
})

describe('yield, times and notes', () => {
  const created = () => ({ [`POST ${recipes}`]: () => Response.json(saveRecipeInEditor(), { status: 201 }), [`GET ${recipes}/new-recipe`]: () => Response.json(saveRecipeInEditor()) })

  it('keeps the editor bar small on a phone: a smaller heading, Save for the visible word, Save recipe as its name, no outline on the heading', async () => {
    const app = await open('/recipes/new')

    const bar = app.root.querySelector<HTMLElement>('[data-editor-bar]')!
    const heading = bar.querySelector('h1')!
    expect(heading.className).toContain('text-base')
    expect(heading.className).toContain('sm:text-2xl')
    expect(heading.className).toContain('outline-none')
    const save = bar.querySelector<HTMLButtonElement>('button[type="submit"]')!
    expect(save.getAttribute('aria-label')).toBe('Save recipe')
    expect(save.querySelector('.sm\\:hidden')!.textContent).toBe('Save')
    expect(save.querySelector('.max-sm\\:hidden')!.textContent).toBe('Save recipe')
  })

  it('puts the six fields across only when the row is wide enough for every label, else three by two', async () => {
    const app = await open('/recipes/new')

    const row = app.root.querySelector<HTMLElement>('[data-yield-and-times]')!
    expect(row.className).toContain('@container')
    const grid = row.firstElementChild as HTMLElement
    expect(grid.className).toContain('grid-cols-3')
    expect(grid.className).toContain('@3xl:grid-cols-6')
    expect(grid.className).not.toMatch(/(^|\s)lg:grid-cols-6/)
  })

  it('offers a Yield and times group and a Notes list, labelled', async () => {
    const app = await open('/recipes/new')

    expect(app.root.querySelector('[data-yield-and-times] h2')).toBeNull()
    for (const label of ['Servings', 'Up to (optional)', 'Unit (optional)', 'Prep, minutes', 'Cook, minutes', 'Total, minutes'])
      expect(app.input(label), label).toBeTruthy()
    expect(app.root.querySelector('[data-notes-editor] h2')!.textContent).toBe('Notes')
    expect(app.button('Add a note')).toBeTruthy()
  })

  it('sends the yield, times and notes it was given', async () => {
    const app = await open('/recipes/new', created())
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Ingredient 1'), '2 cups flour')
    app.type(app.input('Servings'), '1 1/2')
    app.type(app.input('Unit (optional)'), 'dozen')
    app.type(app.input('Prep, minutes'), '15')
    app.type(app.input('Cook, minutes'), '30')
    app.button('Add a note').click()
    await app.settle()
    app.type(app.input('Note 1'), 'Keeps two days.')
    await save(app)

    expect(await bodyOf<NewRecipe>(app, 'POST')).toMatchObject({
      yield: { amount: { numerator: 3, denominator: 2 }, amountTo: null, unit: 'dozen' },
      prepMinutes: 15,
      cookMinutes: 30,
      notes: ['Keeps two days.'],
    })
  })

  it('sends none of them when they are left empty', async () => {
    const app = await open('/recipes/new', created())
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Ingredient 1'), '2 cups flour')
    await save(app)

    const body = (await bodyOf<NewRecipe>(app, 'POST'))!
    expect(Object.keys(body)).not.toContain('yield')
    expect(Object.keys(body)).not.toContain('prepMinutes')
    expect(Object.keys(body)).not.toContain('notes')
  })

  it('shows the typed error at the field, sends nothing and focuses the first one', async () => {
    const app = await open('/recipes/new', created())
    app.type(app.input('Title'), 'Flatbread')
    app.type(app.input('Ingredient 1'), '2 cups flour')
    app.type(app.input('Servings'), 'lots')
    app.type(app.input('Prep, minutes'), '0')
    await save(app)

    expect(await bodyOf<NewRecipe>(app, 'POST')).toBeUndefined()
    expect(app.root.textContent).toContain('Enter an amount such as 6 or 1 1/2, or leave it empty.')
    expect(app.root.textContent).toContain('Enter the prep time as whole minutes from 1 to 10080, or leave it empty.')
    expect(document.activeElement).toBe(app.input('Servings'))
  })

  it('fills the form from the saved recipe, and clears what is emptied', async () => {
    const withFacts = { ...soup, yield: { amount: { numerator: 6, denominator: 1 }, amountTo: null, unit: 'servings' }, prepMinutes: 10, notes: ['A', 'B'] }
    const app = await open(`/recipes/${soupId}/edit`, {
      [`GET ${recipes}/${soupId}`]: () => Response.json(withFacts),
      [`PUT ${recipes}/${soupId}`]: () => Response.json(withFacts),
    })
    expect(app.input('Servings').value).toBe('6')
    expect(app.input('Unit (optional)').value).toBe('servings')
    expect(app.input('Prep, minutes').value).toBe('10')
    expect([app.input('Note 1').value, app.input('Note 2').value]).toEqual(['A', 'B'])

    app.type(app.input('Servings'), '')
    app.type(app.input('Unit (optional)'), '')
    app.type(app.input('Prep, minutes'), '')
    await app.settle()
    await save(app)

    const body = (await bodyOf<RecipeUpdate>(app, 'PUT'))!
    expect(Object.keys(body)).not.toContain('yield')
    expect(Object.keys(body)).not.toContain('prepMinutes')
    expect(body.notes).toEqual(['A', 'B'])
  })

  it('moves a note up and down by buttons and removes it', async () => {
    const withNotes = { ...soup, notes: ['A', 'B', 'C'] }
    const app = await open(`/recipes/${soupId}/edit`, { [`GET ${recipes}/${soupId}`]: () => Response.json(withNotes) })
    const notes = () => [...app.root.querySelectorAll<HTMLTextAreaElement>('[data-note] textarea')].map((t) => t.value)

    const noteMenu = (n: number) => findMenuButton(app.root, `More for note ${n}`)!
    await chooseFromMenu(noteMenu(3), 'Move up')
    await vi.waitFor(() => expect(notes()).toEqual(['A', 'C', 'B']))
    await chooseFromMenu(noteMenu(1), 'Move down')
    await vi.waitFor(() => expect(notes()).toEqual(['C', 'A', 'B']))
    await openMenu(noteMenu(1))
    expect(readEntryNamed('Move up')!.hasAttribute('data-disabled')).toBe(true)
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).toBeNull())
    await chooseFromMenu(noteMenu(2), 'Remove')
    await vi.waitFor(() => expect(notes()).toEqual(['C', 'B']))
  })

  it('stops adding at 20 notes', async () => {
    const full = { ...soup, notes: Array.from({ length: 20 }, (_, i) => `n${i}`) }
    const app = await open(`/recipes/${soupId}/edit`, { [`GET ${recipes}/${soupId}`]: () => Response.json(full) })

    expect(app.button('Add a note').disabled).toBe(true)
  })
})
