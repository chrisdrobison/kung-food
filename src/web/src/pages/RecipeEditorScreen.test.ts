import 'fake-indexeddb/auto'
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, RecipeUpdate } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { findAnnouncement, findBarWords, findField, findNamedButton, findRowNames, openRow, pressButton, pressKey, settleEditor, typeInto } from '@/test/editor'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'

const drag = vi.hoisted(() => ({ active: false }))
vi.mock('@/ui/sortable', async (load) => ({ ...(await load<typeof import('@/ui/sortable')>()), isDragging: () => drag.active }))

const recipes = `/api/households/${householdId}/recipes`
type App = Awaited<ReturnType<typeof mountRoutedApp>>
const mounted: App[] = []

async function open(recipe?: Partial<RecipeDetail>, answers: Parameters<typeof mountRoutedApp>[1] = {}) {
  const stored = { ...soup, ...recipe }
  const app = await mountRoutedApp(recipe ? `/recipes/${soupId}/edit` : '/recipes/new', {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${recipes}/${soupId}`]: () => Response.json(stored),
    [`PUT ${recipes}/${soupId}`]: () => Response.json({ ...stored, version: 2 }),
    ...answers,
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-editor-bar]')).not.toBeNull())
  await settleEditor()
  return app
}

const undo = (app: App) => pressButton(app.root, 'Undo')
const isUndoDisabled = (app: App) => findNamedButton(app.root, 'Undo')!.disabled
const save = (app: App) => pressAndWait(findNamedButton(app.root, 'Save recipe')!)

async function readSent<T>(app: App, method: string) {
  const request = app.requests.find((r) => r.method === method && new URL(r.url).pathname.startsWith(recipes))
  return (await request!.json()) as T
}

const countTextFields = (app: App) => app.root.querySelectorAll('textarea, input:not([type=file]):not([type=hidden])').length
const lineName = 'ingredientGroups[0].lines[0].text'

// Cancel opens this page; its first load can take longer than a wait allows.
beforeAll(() => import('./RecipePage.vue'))

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('the recipe page as the editor', () => {
  it('shows every line and step as text, with fields only for the title, the facts and a tag', async () => {
    const app = await open({})
    expect(countTextFields(app)).toBe(6)
    expect(findRowNames(app.root)).toEqual(
      expect.arrayContaining(['Edit heading Soup', 'Edit ⅓ cup flour, sifted', 'Edit a handful of parsley, torn', 'Edit step 1: Warm the oil.']),
    )
    expect(app.root.querySelector('[data-row]')!.closest('form')).not.toBeNull()
  })

  it('counts a change in the bar and takes it back', async () => {
    const app = await open({})
    expect(isUndoDisabled(app)).toBe(true)
    await openRow(app.root, 'Edit 4 garlic')
    await typeInto(findField(app.root, 'ingredientGroups[0].lines[1].text'), '5 garlic')
    expect(findBarWords(app.root)).toContain('1 change')

    await undo(app)
    expect(findRowNames(app.root)).not.toContain('Edit 5 garlic')
    expect(findField(app.root, 'ingredientGroups[0].lines[1].text').value).toBe('4 garlic')
    expect(isUndoDisabled(app)).toBe(true)
    expect(findAnnouncement(app.root)).toBe('Undone. No changes left.')
  })

  it('has one item open at a time, closed by Escape with the focus back on its row', async () => {
    const app = await open({})
    await openRow(app.root, 'Edit ⅓ cup flour, sifted')
    await openRow(app.root, 'Edit 4 garlic')
    expect(app.root.querySelectorAll('[data-open-item]')).toHaveLength(1)
    await pressKey(document.activeElement!, 'Escape')
    expect(app.root.querySelector('[data-open-item]')).toBeNull()
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit 4 garlic')
  })

  it('opens a new line on Enter after the last one, and drops it when left empty', async () => {
    const app = await open({})
    const before = findRowNames(app.root)
    await openRow(app.root, 'Edit 1 tbsp olive oil')
    await pressKey(document.activeElement!, 'Enter')
    expect(document.activeElement?.getAttribute('name')).toBe('ingredientGroups[1].lines[1].text')
    await pressButton(app.root, 'Done')
    expect(findRowNames(app.root)).toEqual(before)
    expect(isUndoDisabled(app)).toBe(true)
  })

  it('takes back four kinds of change one at a time, then asks nothing on leaving', async () => {
    const app = await open({ tags: ['Winter'] })
    const before = findRowNames(app.root)
    await openRow(app.root, 'Edit 4 garlic')
    await pressButton(app.root, 'Remove 4 garlic')
    await openRow(app.root, 'Edit step 1: Warm the oil.')
    await pressButton(app.root, 'Move down')
    await typeInto(app.input('Add a tag') as HTMLInputElement, 'Quick')
    await pressKey(app.input('Add a tag'), 'Enter')
    await openRow(app.root, 'Edit ⅓ cup flour, sifted')
    const paste = new Event('paste', { bubbles: true, cancelable: true })
    Object.assign(paste, { clipboardData: { getData: () => '2 eggs\n1 cup cream' } })
    findField(app.root, lineName).dispatchEvent(paste)
    await settleEditor()
    expect(findAnnouncement(app.root)).toBe('Added 2 lines')
    expect(findBarWords(app.root)).toContain('4 changes')

    for (let left = 4; left > 0; left--) await undo(app)
    await pressButton(app.root, 'Done')
    expect(findRowNames(app.root)).toEqual(before)
    const confirm = vi.spyOn(window, 'confirm')
    ;[...app.root.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Cancel')!.click()
    await settleEditor()
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${soupId}`))
    expect(confirm).not.toHaveBeenCalled()
  })

  it('undoes with Ctrl+Z, but leaves typing in a field to the browser', async () => {
    const app = await open({})
    await openRow(app.root, 'Edit 4 garlic')
    const field = findField(app.root, 'ingredientGroups[0].lines[1].text')
    await typeInto(field, '5 garlic')
    await pressKey(field, 'z', { ctrlKey: true })
    expect(field.value).toBe('5 garlic')
    await pressButton(app.root, 'Done')
    await pressKey(document.activeElement!, 'z', { metaKey: true })
    expect(findRowNames(app.root)).toContain('Edit 4 garlic')
  })

  it('puts a heading above a line', async () => {
    const app = await open({})
    await openRow(app.root, 'Edit ½ to 1 tsp chilli flakes')
    await chooseFromMenu(findMenuButton(app.root, 'More for Ingredient 3 of ingredient group 1')!, 'Put a heading above')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('name')).toBe('ingredientGroups[1].name'))
    await typeInto(document.activeElement as HTMLInputElement, 'Spices')
    await pressButton(app.root, 'Done')
    const names = findRowNames(app.root)
    expect(names.indexOf('Edit heading Spices')).toBe(names.indexOf('Edit ½ to 1 tsp chilli flakes') - 1)
  })

  it('focuses the first row left when an empty first heading is removed', async () => {
    const app = await open({ ingredientGroups: [{ ...soup.ingredientGroups[0]!, lines: [] }, soup.ingredientGroups[1]!] })
    await openRow(app.root, 'Edit heading Soup')
    await pressButton(app.root, 'Remove heading Soup')
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit heading Finish')
  })

  it('reads what it makes and the times as typed, and keeps an untouched yield', async () => {
    const stored = { amount: { numerator: 6, denominator: 1 }, amountTo: { numerator: 8, denominator: 1 }, unit: 'servings' }
    const app = await open({ yield: stored })
    expect(findField(app.root, 'yield').value).toBe('6 to 8 servings')
    await typeInto(findField(app.root, 'prepMinutes'), '75')
    findField(app.root, 'prepMinutes').blur()
    await settleEditor()
    expect(findField(app.root, 'prepMinutes').value).toBe('1 hr 15 min')
    await save(app)
    expect(await readSent<RecipeUpdate>(app, 'PUT')).toMatchObject({ yield: stored, prepMinutes: 75 })
  })

  it('refuses a time it cannot read at the field', async () => {
    const app = await open({})
    await typeInto(findField(app.root, 'cookMinutes'), 'soon')
    await save(app)
    expect(app.root.textContent).toContain('Enter the cook time such as 45 min or 1 hr 15 min, or leave it empty.')
    expect(document.activeElement?.getAttribute('name')).toBe('cookMinutes')
  })

  it('adds an ingredient to a step from the menu and takes it off again', async () => {
    const app = await open({})
    await openRow(app.root, 'Edit step 2: Add the lentils.')
    await chooseFromMenu(findNamedButton(app.root, 'Add an ingredient to step 2')!, 'olive oil')
    await settleEditor()
    expect(findField<HTMLTextAreaElement>(app.root, 'stepGroups[0].steps[1]').value).toBe('Add the lentils. (olive oil)')
    await pressButton(app.root, 'Take olive oil off this step')
    expect(findNamedButton(app.root, 'Take olive oil off this step')).toBeUndefined()
    expect(document.activeElement).toBe(findField(app.root, 'stepGroups[0].steps[1]'))
  })

  it('starts a new recipe with one blank line open, without taking the focus', async () => {
    const app = await open()
    expect(app.root.querySelectorAll('[data-open-item]')).toHaveLength(1)
    expect(findField(app.root, lineName).value).toBe('')
    expect(document.activeElement).not.toBe(findField(app.root, lineName))
  })

  it('adds the first step, line and heading to a recipe stored with none', async () => {
    const app = await open({ ingredientGroups: [], stepGroups: [] })
    await pressButton(app.root, 'Add a step')
    await typeInto(findField(app.root, 'stepGroups[0].steps[0]'), 'Stir.')
    await pressButton(app.root, 'Add a heading to ingredients')
    await typeInto(findField(app.root, 'ingredientGroups[0].name'), 'Base')
    await pressButton(app.root, 'Add an ingredient')
    await typeInto(findField(app.root, lineName), '1 cup flour')
    await save(app)
    expect(await readSent<RecipeUpdate>(app, 'PUT')).toMatchObject({
      ingredientGroups: [{ name: 'Base', lines: [{ text: '1 cup flour' }] }],
      stepGroups: [{ steps: [{ text: 'Stir.' }] }],
    })
  })

  it('sends a recipe stored with no steps back with none', async () => {
    const app = await open({ stepGroups: [] })
    await typeInto(findField(app.root, 'title'), 'Stew')
    await save(app)
    expect((await readSent<RecipeUpdate>(app, 'PUT')).stepGroups).toEqual([])
  })

  it.each([
    ['ingredients', 'Add an ingredient', 'ingredientGroups[1].lines[1].text'],
    ['instructions', 'Add a step', 'stepGroups[1].steps[1]'],
  ])('adds to the last group of the %s when a new heading was left blank', async (list, add, name) => {
    const app = await open({})
    await pressButton(app.root, `Add a heading to ${list}`)
    await pressButton(app.root, add)
    expect(document.activeElement?.getAttribute('name')).toBe(name)
  })

  it.each([
    ['ingredients', 'add-ingredient'],
    ['instructions', 'add-step'],
  ])('takes Enter in a blank new heading of the %s as Done', async (list, name) => {
    const app = await open({})
    await pressButton(app.root, `Add a heading to ${list}`)
    await pressKey(document.activeElement!, 'Enter')
    expect(app.root.querySelector('[data-open-item]')).toBeNull()
    expect(document.activeElement?.getAttribute('name')).toBe(name)
  })

  it('goes back to the line when a heading put above it is left blank', async () => {
    const app = await open({})
    await openRow(app.root, 'Edit ½ to 1 tsp chilli flakes')
    await chooseFromMenu(findMenuButton(app.root, 'More for Ingredient 3 of ingredient group 1')!, 'Put a heading above')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('name')).toBe('ingredientGroups[1].name'))
    await pressButton(app.root, 'Done')
    expect(isUndoDisabled(app)).toBe(true)
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit ½ to 1 tsp chilli flakes')
  })

  it('keeps the focus in the editor when Ctrl+Z takes the focused row away', async () => {
    const app = await open({})
    await typeInto(findField(app.root, 'title'), 'Stew')
    await openRow(app.root, 'Edit 1 tbsp olive oil')
    await pressKey(document.activeElement!, 'Enter')
    await typeInto(document.activeElement as HTMLInputElement, '2 eggs')
    await pressKey(document.activeElement!, 'Escape')
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit 2 eggs')
    await pressKey(document.activeElement!, 'z', { ctrlKey: true })
    expect(findBarWords(app.root)).toContain('1 change')
    expect(document.activeElement?.hasAttribute('data-page-heading')).toBe(true)
  })

  it('leaves the focus in an open field when Ctrl+Z takes the last change back', async () => {
    const app = await open({})
    await typeInto(findField(app.root, 'title'), 'Stew')
    await openRow(app.root, 'Edit 4 garlic')
    await pressKey(document.activeElement!, 'z', { ctrlKey: true })
    expect(findField(app.root, 'title').value).toBe(soup.title)
    expect(document.activeElement?.getAttribute('name')).toBe('ingredientGroups[0].lines[1].text')
  })

  it('does not undo while a row is being dragged', async () => {
    const app = await open({})
    await typeInto(findField(app.root, 'title'), 'Stew')
    findField(app.root, 'title').blur()
    drag.active = true
    await pressKey(document.body, 'z', { ctrlKey: true })
    drag.active = false
    expect(findField(app.root, 'title').value).toBe('Stew')
  })

  it('takes the messages of a refused save away with Undo', async () => {
    const app = await open({})
    await typeInto(findField(app.root, 'cookMinutes'), 'soon')
    await save(app)
    expect(findField(app.root, 'cookMinutes').getAttribute('aria-invalid')).toBe('true')
    await undo(app)
    expect(findField(app.root, 'cookMinutes').getAttribute('aria-invalid')).not.toBe('true')
  })

  it('takes no changes while a save runs, and takes them again when the save fails', async () => {
    let refuse!: () => void
    const app = await open({}, {
      [`PUT ${recipes}/${soupId}`]: () => new Promise((_answer, fail) => (refuse = () => fail(new TypeError('Failed to fetch')))),
    })
    const title = findField(app.root, 'title')
    await typeInto(title, 'Stew')
    findNamedButton(app.root, 'Save recipe')!.click()
    await vi.waitFor(() => expect(refuse).toBeDefined())
    const lists = [...app.root.querySelectorAll('[data-editor-list]')]
    expect([title, ...lists].every((part) => part.closest('[inert]'))).toBe(true)
    expect(isUndoDisabled(app)).toBe(true)
    // A browser takes the focus from a field that goes inert; jsdom does not.
    title.blur()
    await pressKey(document.body, 'z', { ctrlKey: true })
    expect(title.value).toBe('Stew')

    refuse()
    await vi.waitFor(() => expect(app.root.querySelector('[inert]')).toBeNull())
    await settleEditor()
    expect(document.activeElement).toBe(title)
    await undo(app)
    expect(title.value).toBe(soup.title)
  })

  it.each([
    ['title', 'title', 'Stew'],
    ['what it makes', 'yield', '9 squares'],
    ['a time', 'prepMinutes', '20 min'],
  ])('scrolls to %s when its change is undone', async (_what, name, text) => {
    const app = await open({})
    await typeInto(findField(app.root, name), text)
    const scrolled = vi.fn()
    findField(app.root, name).scrollIntoView = scrolled
    await undo(app)
    expect(scrolled).toHaveBeenCalled()
  })
})
