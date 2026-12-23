import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFactor, findScaleMenuButton, readScaleWords } from '@/test/recipeToolbar'
import { makeFraction, household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`

const openImportWithFacts = (over: Partial<RecipeDetail> = {}): RecipeDetail => ({
  ...soup,
  yield: { amount: makeFraction(6), amountTo: null, unit: 'servings' },
  prepMinutes: 10,
  cookMinutes: 30,
  notes: ['Better the next day.', '<b>not bold</b>'],
  ...over,
})

const buildRecipeRoutes = (recipe: RecipeDetail) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(recipe),
})

async function openRecipe(recipe: RecipeDetail, answers: Record<string, () => Response> = buildRecipeRoutes(recipe)) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof openRecipe>>

const text = (app: Mounted, selector: string) => app.root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim()
const readFacts = (app: Mounted) =>
  [...app.root.querySelectorAll('[data-recipe-facts] [data-fact]')].map((fact) => [
    fact.getAttribute('data-fact'),
    fact.querySelector('dt')!.textContent!.trim(),
    fact.querySelector('dd')!.textContent!.trim(),
  ])
const amounts = (app: Mounted) => [...app.root.querySelectorAll('[data-ingredient] [data-amount]')].map((a) => a.textContent!.trim())
const stepper = (app: Mounted) => app.root.querySelector<HTMLInputElement>('input[name="servings"]')
const press = async (app: Mounted, attribute: string) => {
  app.root.querySelector<HTMLButtonElement>(`[${attribute}]`)!.click()
  await flushPromises()
}
const factorOn = async (app: Mounted) => (await readMenuEntries(findScaleMenuButton(app.root))).filter((e) => e.getAttribute('aria-checked') === 'true').map((e) => e.textContent!.trim())
const servingsUnit = (app: Mounted) => text(app, '[data-stepper-unit]')
const typeServings = async (app: Mounted, value: string) => {
  const input = stepper(app)!
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
  input.dispatchEvent(new Event('change', { bubbles: true }))
  await flushPromises()
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the facts of a recipe', () => {
  it('shows prep, cook and total as a description list with real labels, near the title, and leaves the servings to their field', async () => {
    const app = await openRecipe(openImportWithFacts({ totalMinutes: 45 }))

    expect(readFacts(app)).toEqual([
      ['prep', 'Prep', '10 min'],
      ['cook', 'Cook', '30 min'],
      ['total', 'Total', '45 min'],
    ])
    const list = app.root.querySelector('[data-recipe-facts]')!
    expect(list.tagName).toBe('DL')
    expect(list.closest('main')!.querySelector('h1')!.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows no total that is only the sum of prep and cook, whether the recipe gives it or not', async () => {
    const derived = await openRecipe(openImportWithFacts({ prepMinutes: 40, cookMinutes: 50 }))
    expect(readFacts(derived).map(([key]) => key)).toEqual(['prep', 'cook'])

    const stored = await openRecipe(openImportWithFacts({ prepMinutes: 40, cookMinutes: 50, totalMinutes: 90 }))
    expect(readFacts(stored).map(([key]) => key)).toEqual(['prep', 'cook'])
  })

  it('shows no total when only one of prep and cook is given', async () => {
    const app = await openRecipe(openImportWithFacts({ prepMinutes: 10, cookMinutes: null }))

    expect(readFacts(app).map(([key]) => key)).toEqual(['prep'])
  })

  it('shows hours without minutes as "2 hr"', async () => {
    const app = await openRecipe(openImportWithFacts({ prepMinutes: 120, cookMinutes: null }))

    expect(readFacts(app).find(([key]) => key === 'prep')![2]).toBe('2 hr')
  })

  it('shows only the facts the recipe has, and no list for a recipe with none', async () => {
    const app = await openRecipe(soup)

    expect(app.root.querySelector('[data-recipe-facts]')).toBeNull()
    expect(stepper(app)).toBeNull()
  })

  it.each([
    ['servings', ['yield', 'Yield', '4 to 6 servings']],
    [null, ['yield', 'Servings', '4 to 6']],
  ])('shows a range with the unit %s as the page gave it, as the servings field has only its low end', async (unit, shown) => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(4), amountTo: makeFraction(6), unit } }))

    expect(readFacts(app)[0]).toEqual(shown)
  })
})

describe('the notes of a recipe', () => {
  it('are shown in order in the Notes section, as text and never as markup', async () => {
    const app = await openRecipe(openImportWithFacts())

    const notes = [...app.root.querySelectorAll('[data-notes] li')]
    expect(notes.map((n) => n.textContent)).toEqual(['Better the next day.', '<b>not bold</b>'])
    expect(app.root.querySelector('[data-notes] b')).toBeNull()
    expect(app.root.querySelector('main')!.textContent).not.toContain('No notes yet.')
  })

  it('show no notes section when there are none', async () => {
    const app = await openRecipe(soup)

    expect(app.root.querySelector('[data-notes]')).toBeNull()
    expect(app.root.querySelector('main')!.textContent).not.toContain('No notes yet.')
  })
})

describe('scaling by servings', () => {
  it('offers a Servings stepper that starts at the yield, with the factors in the menu beside it', async () => {
    const app = await openRecipe(openImportWithFacts())

    expect(stepper(app)!.value).toBe('6')
    expect(stepper(app)!.getAttribute('aria-label')).toBe('Servings')
    expect(servingsUnit(app)).toBe('servings')
    expect(app.root.querySelector('[data-stepper-fewer]')!.getAttribute('aria-label')).toBe('Fewer servings')
    expect(app.root.querySelector('[data-stepper-more]')!.getAttribute('aria-label')).toBe('More servings')
    const entries = await readMenuEntries(findScaleMenuButton(app.root))
    expect(entries.map((e) => e.textContent!.trim())).toEqual(['½×', '1×', '2×', '3×', 'Scale from what you have'])
    expect(await factorOn(app)).toEqual(['1×'])
  })

  it('takes its name from the yield, and "Servings" when the yield has no unit', async () => {
    const cookies = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(24), amountTo: null, unit: 'cookies' } }))
    const readNames = (app: Mounted) => [stepper(app)!.getAttribute('aria-label'), servingsUnit(app)]
    expect(readNames(cookies)).toEqual(['Cookies', 'cookies'])
    cookies.stop()
    cookies.root.remove()

    const bare = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(6), amountTo: null, unit: null } }))
    expect(readNames(bare)).toEqual(['Servings', 'servings'])
  })

  it('makes every amount one and a half times its base when the servings are set from 6 to 9', async () => {
    const app = await openRecipe(openImportWithFacts())
    const before = amounts(app)

    await typeServings(app, '9')

    expect(before[1]).toBe('4')
    expect(amounts(app)[1]).toBe('6')
    expect(amounts(app)[0]).toBe('½ cup')
    expect(stepper(app)!.value).toBe('9')
  })

  it('says the factor with a way back whenever the recipe is scaled, and nothing when it is not', async () => {
    const app = await openRecipe(openImportWithFacts())
    expect(readScaleWords(app.root)).toBeUndefined()

    await typeServings(app, '9')
    expect(await factorOn(app)).toEqual([])
    expect(readScaleWords(app.root)).toContain('1½×')

    const reset = app.root.querySelector<HTMLButtonElement>('[data-scale-reset]')!
    expect(reset.textContent!.trim()).toBe('Reset')
    reset.focus()
    reset.click()
    await flushPromises()
    expect(stepper(app)!.value).toBe('6')
    expect(amounts(app)[1]).toBe('4')
    expect(readScaleWords(app.root)).toBeUndefined()
    expect(document.activeElement).toBe(findScaleMenuButton(app.root))
  })

  it('has a Scale button in place of the stepper on a recipe with no yield, and still says the factor', async () => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '3/2' }))
    const app = await openRecipe(openImportWithFacts({ yield: undefined }))

    expect(stepper(app)).toBeNull()
    expect(findScaleMenuButton(app.root).textContent!.trim()).toBe('Scale')
    expect(readScaleWords(app.root)).toContain('1½×')
  })

  it('opens the dialog of Scale from what you have from the menu', async () => {
    const app = await openRecipe(openImportWithFacts())

    await chooseFromMenu(findScaleMenuButton(app.root), 'Scale from what you have')

    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')?.textContent).toContain('Scale from what you have'))
  })

  it('says "serving" for one', async () => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(1), amountTo: null, unit: 'servings' } }))

    expect(servingsUnit(app)).toBe('serving')
  })

  it('selects the matching factor choice when the servings make one', async () => {
    const app = await openRecipe(openImportWithFacts())

    await typeServings(app, '12')

    expect(await factorOn(app)).toEqual(['2×'])
  })

  it('sets the servings when a factor is chosen, base times factor', async () => {
    const app = await openRecipe(openImportWithFacts())

    await chooseFactor(app.root, '3×')

    expect(stepper(app)!.value).toBe('18')
    await chooseFactor(app.root, '½×')
    expect(stepper(app)!.value).toBe('3')
  })

  it('steps by whole servings with the plus and minus buttons', async () => {
    const app = await openRecipe(openImportWithFacts())

    await press(app, 'data-stepper-more')
    expect(stepper(app)!.value).toBe('7')
    await press(app, 'data-stepper-fewer')
    await press(app, 'data-stepper-fewer')
    expect(stepper(app)!.value).toBe('5')
  })

  it('cannot go below 1 serving', async () => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(2), amountTo: null, unit: 'servings' } }))

    await press(app, 'data-stepper-fewer')
    expect(stepper(app)!.value).toBe('1')
    expect(app.root.querySelector<HTMLButtonElement>('[data-stepper-fewer]')!.disabled).toBe(true)
  })

  it('puts back the servings when what is typed is not at least 1', async () => {
    const app = await openRecipe(openImportWithFacts())

    await typeServings(app, '0')
    expect(stepper(app)!.value).toBe('6')
    await typeServings(app, 'lots')
    expect(stepper(app)!.value).toBe('6')
    expect(amounts(app)[1]).toBe('4')
  })

  it('shows the scaled yield of a range, scaled by its low end', async () => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(4), amountTo: makeFraction(6), unit: 'servings' } }))

    await typeServings(app, '8')

    expect(readFacts(app)[0]![2]).toBe('8 to 12 servings')
  })

  it('works from a base that is not a whole number, such as 1 1/2 dozen', async () => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: makeFraction(3, 2), amountTo: null, unit: 'dozen' } }))

    expect([stepper(app)!.value, servingsUnit(app)]).toEqual(['1.5', 'dozen'])
    await press(app, 'data-stepper-more')
    expect(stepper(app)!.value).toBe('2')
  })

  it('offers only the factor choices for a yield in words, which cannot drive servings', async () => {
    const app = await openRecipe(openImportWithFacts({ yield: { amount: null, amountTo: null, unit: 'one 9-inch pie' } }))

    expect(readFacts(app)[0]).toEqual(['yield', 'Yield', 'one 9-inch pie'])
    expect(stepper(app)).toBeNull()
    await chooseFactor(app.root, '2×')
    expect(readFacts(app)[0]![2]).toBe('one 9-inch pie')
    expect(amounts(app)[1]).toBe('8')
  })

  it('opens at the servings last set, as the factor is kept for the recipe', async () => {
    const first = await openRecipe(openImportWithFacts())
    await typeServings(first, '9')
    first.stop()
    first.root.remove()

    const second = await openRecipe(openImportWithFacts())

    expect(stepper(second)!.value).toBe('9')
    expect(amounts(second)[1]).toBe('6')
  })
})

describe('the facts offline', () => {
  const throwOfflineError = () => {
    throw new TypeError('Failed to fetch')
  }

  it('show from the saved copy, and scaling by servings works from it', async () => {
    const first = await openRecipe(openImportWithFacts())
    first.stop()
    first.root.remove()

    localStorage.setItem('kf-signed-in', '1')
    const second = await openRecipe(openImportWithFacts(), { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError, [recipePath]: throwOfflineError })
    expect(second.root.querySelector('main')!.textContent).toContain('saved on this device')
    expect(stepper(second)!.value).toBe('6')

    await typeServings(second, '9')
    expect(amounts(second)[1]).toBe('6')
    expect(text(second, '[data-notes]')).toContain('Better the next day.')
  })

  it('show nothing and break nothing for a copy saved before these existed', async () => {
    const first = await openRecipe(soup)
    first.stop()
    first.root.remove()

    localStorage.setItem('kf-signed-in', '1')
    const second = await openRecipe(soup, { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError, [recipePath]: throwOfflineError })

    expect(second.root.querySelector('[data-recipe-facts]')).toBeNull()
    expect(second.root.querySelector('main')!.textContent).not.toContain('No notes yet.')
  })
})
