import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { getTodayDate } from '@/features/planning/weekDates'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { makeFraction, household, householdId, makeLine, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const online = (detail: RecipeDetail = soup, extra: Record<string, () => Response> = {}) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(detail),
  [`GET ${base}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  ...extra,
})

const mounted: { stop: () => void; unmount: () => void }[] = []

function close(app: { stop: () => void; unmount: () => void }) {
  mounted.splice(mounted.indexOf(app), 1)
  app.stop()
  app.unmount()
}

async function open(detail: RecipeDetail = soup, extra: Record<string, () => Response> = {}, width = 1120) {
  stubViewport(width + 240)
  stubContainerWidth(width)
  const app = await mountRoutedApp(`/recipes/${soupId}`, online(detail, extra), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const moreForThisRecipe = (app: { root: HTMLElement }) => findMenuButton(app.root, 'More for this recipe')!
const readButtonNames = (app: { root: HTMLElement }) =>
  [...app.root.querySelectorAll('main button, main a')].map((e) => e.getAttribute('aria-label') ?? readText(e))

beforeEach(async () => {
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.unmount()
  })
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the buttons on a recipe', () => {
  it('are Start cooking, Plan and Shop, and a menu named More for this recipe', async () => {
    const app = await open()

    const names = readButtonNames(app)
    for (const name of ['Start cooking', 'Plan', 'Shop', 'More for this recipe']) expect(names).toContain(name)
    for (const gone of ['Edit', 'History', 'Versions', 'Delete', 'Download recipe', 'Cookbooks', 'Plan this', 'Add to shopping list', 'I cooked this'])
      expect(names).not.toContain(gone)
  })

  it('keep I cooked this, Edit, Cookbooks, Versions, Download and Print in the menu with Delete last', async () => {
    const app = await open()

    await openMenu(moreForThisRecipe(app))

    expect(findMenuEntries().map((entry) => readText(entry))).toEqual(['I cooked this', 'Edit', 'Cookbooks', 'Versions', 'Download', 'Print', 'Delete'])
    expect(findEntryNamed('Edit')!.getAttribute('href')).toBe(`/recipes/${soupId}/edit`)
    expect(findEntryNamed('Versions')!.getAttribute('href')).toBe(`/recipes/${soupId}/history`)
    const download = findEntryNamed('Download')!
    expect(download.getAttribute('href')).toBe(`${base}/recipes/${soupId}/export`)
    expect(download.hasAttribute('download')).toBe(true)
  })

  it('move Shop into the menu on a phone as Add to shopping, which opens the lines', async () => {
    const app = await open(soup, { [`GET ${base}/shopping-list`]: () => Response.json({ items: [] }) }, 150)

    expect(readButtonNames(app)).not.toContain('Shop')
    await openMenu(moreForThisRecipe(app))
    expect(findMenuEntries().map((entry) => readText(entry))).toContain('Add to shopping')
    findEntryNamed('Add to shopping')!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[role="dialog"] h2'))).toBe('Add to shopping list'))
  })

  it.each([
    { view: { scale: '3/2', units: 'metric', weightUnit: 'g' }, query: 'scale=3%2F2&units=Metric' },
    { view: { scale: '1', units: 'us', weightUnit: 'g' }, query: 'scale=1&units=Us' },
    { view: { scale: '2', units: 'weight', weightUnit: 'g' }, query: 'scale=2&units=Grams' },
    { view: { scale: '2', units: 'weight', weightUnit: 'oz' }, query: 'scale=2&units=Ounces' },
  ])('print the recipe in a new tab at the shown scale and units: $query', async ({ view, query }) => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify(view))
    const opened = vi.spyOn(window, 'open').mockReturnValue(null)
    const app = await open()

    await chooseFromMenu(moreForThisRecipe(app), 'Print')

    expect(opened).toHaveBeenCalledWith(`${base}/recipes/${soupId}/print?${query}`, '_blank')
  })

  it('leave Start cooking out of a recipe with no steps', async () => {
    const app = await open({ ...soup, stepGroups: [] })

    expect(readButtonNames(app)).not.toContain('Start cooking')
  })

  it('ask before deleting from the menu, and give focus back to the menu button on Cancel', async () => {
    const app = await open()
    const trigger = moreForThisRecipe(app)

    await chooseFromMenu(trigger, 'Delete')

    const dialog = await vi.waitFor(() => {
      const found = document.body.querySelector<HTMLElement>('[role="dialog"]')
      expect(found).not.toBeNull()
      return found!
    })
    expect(dialog.textContent).toContain('Delete this recipe?')
    const cancel = [...dialog.querySelectorAll('button')].find((b) => b.textContent?.includes('Cancel'))!
    await vi.waitFor(() => expect(document.activeElement).toBe(cancel))
    cancel.click()
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger))
  })

  it('open the cookbooks dialog from the menu and give focus back to the menu button when it closes', async () => {
    const app = await open(soup, { [`GET ${base}/cookbooks`]: () => Response.json([{ id: 'c1', name: 'Weeknights', recipeCount: 1 }]) })
    const trigger = moreForThisRecipe(app)

    await chooseFromMenu(trigger, 'Cookbooks')

    const dialog = await vi.waitFor(() => {
      const found = document.body.querySelector<HTMLElement>('[role="dialog"]')
      expect(found).not.toBeNull()
      return found!
    })
    expect(readText(dialog)).toContain('Weeknights')
    expect(readText(dialog)).not.toContain('Choose the cookbooks that hold')
    await vi.waitFor(() => expect(dialog.contains(document.activeElement)).toBe(true))
    ;[...dialog.querySelectorAll('button')].find((b) => b.textContent?.includes('Done'))!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(trigger))
  })
})

describe('the header of a recipe', () => {
  const conflict = { eaterId: 'e1', eaterName: 'Sam', food: 'peanut', foodName: 'Peanut', kind: 'Allergy' as const, lineIds: ['garlic'] }

  it('puts the warning about a food an eater must avoid above the buttons', async () => {
    const app = await open({ ...soup, foodConflicts: [conflict] } as RecipeDetail)

    const warning = app.root.querySelector('[data-recipe-conflict]')!
    const cookLink = [...app.root.querySelectorAll('a')].find((a) => readText(a) === 'Start cooking')!
    expect(warning.compareDocumentPosition(cookLink) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  const cookedFiveDaysAgo = () => {
    const week = new Date()
    week.setDate(week.getDate() - 5)
    return {
      ...soup,
      prepMinutes: 10,
      cookMinutes: 35,
      yield: { amount: makeFraction(4), amountTo: null, unit: 'servings' },
      cookLog: { lastCookedOn: getTodayDate(week), timesCooked: 3, verdicts: [] },
    } as RecipeDetail
  }

  it('shows Prep, Cook and Last cooked as labels over values, with no total that is only their sum', async () => {
    const app = await open(cookedFiveDaysAgo())

    const facts = app.root.querySelector('[data-recipe-facts]')!
    expect([...facts.querySelectorAll('[data-fact]')].map((fact) => readText(fact))).toEqual(['Prep10 min', 'Cook35 min', 'Last cooked5 days ago'])
  })

  it('shows the facts as one line on a phone', async () => {
    const app = await open(cookedFiveDaysAgo(), {}, 150)

    const facts = app.root.querySelector('[data-recipe-facts]')!
    expect([...facts.querySelectorAll('dt, dd')].map((part) => readText(part)).join(' ')).toBe('Prep 10 min Cook 35 min cooked 5 days ago')
  })

  it('show a cover in the place of the picture when there is no photo', async () => {
    const app = await open()

    const picture = app.root.querySelector('[data-recipe-header] [data-recipe-photo]')!
    expect(picture.getAttribute('data-photo-state')).toBe('none')
    expect(picture.querySelector('img')).toBeNull()
    expect(picture.querySelector('[data-recipe-cover]')).not.toBeNull()
  })

  it.each([
    { from: '/recipes?tag=soup', to: '/recipes?tag=soup' },
    { from: '/shopping', to: '/recipes' },
  ])('goes back from the picture on a phone to $to when the member came from $from', async ({ from, to }) => {
    window.history.replaceState({ back: from }, '')
    const app = await open(soup, {}, 150)

    expect(app.root.querySelector('[data-back-to-recipes]')!.getAttribute('href')).toBe(to)
    window.history.replaceState(null, '')
  })

  it('says nothing about where a pasted or file import came from', async () => {
    const pasted = {
      ...soup,
      provenance: { sourceUrl: null, method: 'DocumentText', importId: 'i', importedAt: '2026-12-08T10:00:01Z', parserVersion: 1, kind: 'Text' },
    } as RecipeDetail
    const app = await open(pasted)

    expect(app.root.querySelector('[data-recipe-source]')).toBeNull()
    expect(app.root.textContent).not.toContain('Imported from')
  })

  it('names the cookbooks only when the recipe is in one, and no line saying it is not', async () => {
    const none = await open()
    expect(none.root.querySelector('[data-recipe-cookbook-links]')).toBeNull()
    expect(none.root.textContent).not.toContain('Not in a cookbook yet')
    close(none)

    const held = await open(soup, {
      [`GET ${base}/recipes/${soupId}/cookbooks`]: () =>
        Response.json([
          { id: 'c1', name: 'Weeknights' },
          { id: 'c2', name: 'Baking' },
        ]),
      [`GET ${base}/cookbooks`]: () =>
        Response.json([
          { id: 'c1', name: 'Weeknights', recipeCount: 1 },
          { id: 'c2', name: 'Baking', recipeCount: 1 },
        ]),
    })
    await vi.waitFor(() => expect(held.root.querySelector('[data-recipe-cookbook-links]')).not.toBeNull())
    expect(readText(held.root.querySelector('[data-recipe-cookbook-links]'))).toBe('Weeknights and Baking')
  })
})

describe('a recipe shown from the copy on the device', () => {
  it('says once what needs a connection and disables those controls and no other', async () => {
    close(await open())
    const offlineApp = await open(soup, {
      [`GET ${base}/recipes/${soupId}`]: () => {
        throw new TypeError('Failed to fetch')
      },
    })

    const line = offlineApp.root.querySelector('[data-offline-needs]')!
    expect(readText(line)).toBe('These need a connection: plan, shopping, cooked, download, print and delete.')
    expect(offlineApp.root.querySelectorAll('[data-offline-needs]')).toHaveLength(1)
    const disabled = (label: string) => [...offlineApp.root.querySelectorAll('button')].find((b) => readText(b) === label)!.disabled
    expect(disabled('Plan')).toBe(true)
    expect(disabled('Shop')).toBe(true)
    await openMenu(moreForThisRecipe(offlineApp))
    expect(findEntryNamed('I cooked this')!.hasAttribute('data-disabled')).toBe(true)
    expect(findEntryNamed('Delete')!.hasAttribute('data-disabled')).toBe(true)
    expect(findEntryNamed('Download')!.hasAttribute('data-disabled')).toBe(true)
    expect(findEntryNamed('Print')!.hasAttribute('data-disabled')).toBe(true)
    expect(findEntryNamed('Edit')!.hasAttribute('data-disabled')).toBe(false)
    expect(findEntryNamed('Cookbooks')).toBeUndefined()
    expect(offlineApp.root.textContent).not.toContain('Deleting a recipe needs a connection')
    expect(offlineApp.root.textContent).not.toContain('Downloading needs a connection')
  })
})

describe('the ingredients and method of a recipe', () => {
  const withNotes = { ...soup, notes: ['Keeps for three days.'] } as RecipeDetail

  it('have no Notes heading or tab for a recipe with no notes, and no empty-notes sentence', async () => {
    const wide = await open()
    expect(readText(wide.root)).not.toContain('Notes')
    expect(readText(wide.root)).not.toContain('No notes yet')
    close(wide)

    const narrow = await open(soup, {}, 360)
    expect([...narrow.root.querySelectorAll('[role="tab"]')].map((tab) => readText(tab))).toEqual(['Ingredients', 'Instructions'])
  })

  it('put the notes under the method on a wide page and in a third tab on a narrow one', async () => {
    const wide = await open(withNotes)
    const method = wide.root.querySelector('[data-panel="method"]')!
    expect(method.querySelector('[data-notes]')).not.toBeNull()
    expect(wide.root.querySelector('[data-panel="ingredients"] [data-notes]')).toBeNull()
    close(wide)

    const narrow = await open(withNotes, {}, 360)
    expect([...narrow.root.querySelectorAll('[role="tab"]')].map((tab) => readText(tab))).toEqual(['Ingredients', 'Instructions', 'Notes'])
  })

  it('keep the ingredients in view on a wide page and let them scroll by themselves when tall', async () => {
    const app = await open()

    const ingredients = app.root.querySelector<HTMLElement>('[data-panel="ingredients"]')!
    expect(ingredients.className).toContain('sticky')
    expect(ingredients.className).toContain('overflow-y-auto')
    for (let at: HTMLElement | null = ingredients.parentElement; at && at !== document.body; at = at.parentElement)
      expect(at.className).not.toMatch(/overflow-(hidden|auto|scroll|y-auto)/)
  })
})

describe('what the mark on an estimated weight means', () => {
  const bakes = {
    ...soup,
    ingredientGroups: [
      {
        id: 'g1',
        name: null,
        lines: [makeLine('flour', { text: '2 cups flour', quantity: makeFraction(2), unit: 'cup', food: 'flour', weight: { grams: makeFraction(250), gramsTo: null, source: 'usda', estimate: true, basis: { measure: 'cup', preparation: null, grams: makeFraction(125) } } })],
      },
    ],
  } as RecipeDetail

  it('is under the ingredients when a line is an estimate', async () => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '1', units: 'weight', weightUnit: 'g' }))
    const app = await open(bakes)

    const note = app.root.querySelector('[data-weight-note]')!
    expect(app.root.querySelector('[data-ingredient]')!.compareDocumentPosition(note) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(readText(note)).toBe('~ means about: the weight is estimated from averages for that food.')
  })

  it('is not there when units are not weights', async () => {
    const app = await open(bakes)
    await flushPromises()

    expect(app.root.querySelector('[data-weight-note]')).toBeNull()
  })
})

describe('the plain sentences that are gone from a recipe', () => {
  it('are not shown for a recipe with no ingredients, steps or scale words', async () => {
    const app = await open({ ...soup, ingredientGroups: [], stepGroups: [] })

    for (const gone of ['This recipe has no ingredients.', 'This recipe has no steps.', 'Not cooked yet.'])
      expect(app.root.textContent).not.toContain(gone)
  })
})
