import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { frac, household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`

const withFacts = (over: Partial<RecipeDetail> = {}): RecipeDetail => ({
  ...soup,
  yield: { amount: frac(6), amountTo: null, unit: 'servings' },
  prepMinutes: 10,
  cookMinutes: 30,
  notes: ['Better the next day.', '<b>not bold</b>'],
  ...over,
})

const answering = (recipe: RecipeDetail) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(recipe),
})

async function openRecipe(recipe: RecipeDetail, answers: Record<string, () => Response> = answering(recipe)) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof openRecipe>>

const text = (app: Mounted, selector: string) => app.root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim()
const facts = (app: Mounted) =>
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
const choose = async (app: Mounted, label: string) => {
  const radio = [...app.root.querySelectorAll<HTMLElement>('[role="radiogroup"][aria-label="Scale"] [role="radio"]')].find(
    (r) => r.closest('label')?.textContent?.trim() === label,
  )
  radio!.click()
  await flushPromises()
}
const checked = (app: Mounted) =>
  [...app.root.querySelectorAll<HTMLElement>('[role="radiogroup"][aria-label="Scale"] [role="radio"]')]
    .filter((r) => r.getAttribute('aria-checked') === 'true')
    .map((r) => r.closest('label')?.textContent?.trim())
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
  it('shows the yield, prep, cook and total as a description list with real labels, near the title', async () => {
    const app = await openRecipe(withFacts({ totalMinutes: 45 }))

    expect(facts(app)).toEqual([
      ['yield', 'Yield', '6 servings'],
      ['prep', 'Prep', '10 min'],
      ['cook', 'Cook', '30 min'],
      ['total', 'Total', '45 min'],
    ])
    const list = app.root.querySelector('[data-recipe-facts]')!
    expect(list.tagName).toBe('DL')
    expect(list.closest('main')!.querySelector('h1')!.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows the sum of prep and cook as the total when the recipe gives none, and never stores it', async () => {
    const app = await openRecipe(withFacts({ prepMinutes: 40, cookMinutes: 50 }))

    expect(facts(app).find(([key]) => key === 'total')).toEqual(['total', 'Total', '1 hr 30 min'])
  })

  it('shows no total when only one of prep and cook is given', async () => {
    const app = await openRecipe(withFacts({ prepMinutes: 10, cookMinutes: null }))

    expect(facts(app).map(([key]) => key)).toEqual(['yield', 'prep'])
  })

  it('shows hours without minutes as "2 hr"', async () => {
    const app = await openRecipe(withFacts({ prepMinutes: 120, cookMinutes: null }))

    expect(facts(app).find(([key]) => key === 'prep')![2]).toBe('2 hr')
  })

  it('shows only the facts the recipe has, and no list for a recipe with none', async () => {
    const app = await openRecipe(soup)

    expect(app.root.querySelector('[data-recipe-facts]')).toBeNull()
    expect(stepper(app)).toBeNull()
  })

  it('shows a yield with no unit as "Servings"', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: frac(6), amountTo: null, unit: null } }))

    expect(facts(app)[0]).toEqual(['yield', 'Servings', '6'])
  })

  it('shows a range as the page gave it', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: frac(4), amountTo: frac(6), unit: 'servings' } }))

    expect(facts(app)[0]).toEqual(['yield', 'Yield', '4 to 6 servings'])
  })
})

describe('the notes of a recipe', () => {
  it('are shown in order in the Notes section, as text and never as markup', async () => {
    const app = await openRecipe(withFacts())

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
  it('offers a labelled Servings stepper that starts at the yield and beside the factor choices', async () => {
    const app = await openRecipe(withFacts())

    expect(stepper(app)!.value).toBe('6')
    const label = [...app.root.querySelectorAll('label')].find((l) => l.getAttribute('for') === stepper(app)!.id)
    expect(label!.textContent!.trim()).toBe('Servings')
    expect(app.root.querySelector('[data-servings-fewer]')!.getAttribute('aria-label')).toBe('Fewer servings')
    expect(app.root.querySelector('[data-servings-more]')!.getAttribute('aria-label')).toBe('More servings')
    expect(checked(app)).toEqual(['1×'])
  })

  it('takes its label from the yield, and "Servings" when the yield has no unit', async () => {
    const cookies = await openRecipe(withFacts({ yield: { amount: frac(24), amountTo: null, unit: 'cookies' } }))
    const label = (app: Mounted) => [...app.root.querySelectorAll('label')].find((l) => l.getAttribute('for') === stepper(app)!.id)!.textContent!.trim()
    expect(label(cookies)).toBe('Cookies')
    cookies.stop()
    cookies.root.remove()

    const bare = await openRecipe(withFacts({ yield: { amount: frac(6), amountTo: null, unit: null } }))
    expect(label(bare)).toBe('Servings')
  })

  it('makes every amount one and a half times its base when the servings are set from 6 to 9, and the yield reads 9 servings', async () => {
    const app = await openRecipe(withFacts())
    const before = amounts(app)

    await typeServings(app, '9')

    expect(before[1]).toBe('4')
    expect(amounts(app)[1]).toBe('6')
    expect(amounts(app)[0]).toBe('½ cup')
    expect(facts(app)[0]).toEqual(['yield', 'Yield', '9 servings'])
    expect(stepper(app)!.value).toBe('9')
  })

  it('selects no factor choice and says nothing more when 9 servings is not one of the choices', async () => {
    const app = await openRecipe(withFacts())

    await typeServings(app, '9')

    expect(checked(app)).toEqual([])
    expect(app.root.querySelector('[data-scale-words]')).toBeNull()
  })

  it('says "Scaled by" when a factor no choice stands for is kept on a recipe with no servings field', async () => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '3/2' }))
    const app = await openRecipe(withFacts({ yield: undefined }))

    expect(stepper(app)).toBeNull()
    expect(checked(app)).toEqual([])
    expect(app.root.querySelector('[data-scale-words]')!.textContent!.trim()).toBe('Scaled by 1½×')
  })

  it('says nothing of the scale on a recipe with no servings field when a choice stands for it', async () => {
    const app = await openRecipe(withFacts({ yield: undefined }))

    expect(app.root.querySelector('[data-scale-words]')).toBeNull()
  })

  it('selects the matching factor choice when the servings make one', async () => {
    const app = await openRecipe(withFacts())

    await typeServings(app, '12')

    expect(checked(app)).toEqual(['2×'])
    expect(app.root.querySelector('[data-scale-words]')).toBeNull()
    expect(facts(app)[0]![2]).toBe('12 servings')
  })

  it('sets the servings when a factor is chosen, base times factor', async () => {
    const app = await openRecipe(withFacts())

    await choose(app, '3×')

    expect(stepper(app)!.value).toBe('18')
    expect(facts(app)[0]![2]).toBe('18 servings')
    await choose(app, '½×')
    expect(stepper(app)!.value).toBe('3')
  })

  it('steps by whole servings with the plus and minus buttons', async () => {
    const app = await openRecipe(withFacts())

    await press(app, 'data-servings-more')
    expect(stepper(app)!.value).toBe('7')
    await press(app, 'data-servings-fewer')
    await press(app, 'data-servings-fewer')
    expect(stepper(app)!.value).toBe('5')
    expect(facts(app)[0]![2]).toBe('5 servings')
  })

  it('cannot go below 1 serving', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: frac(2), amountTo: null, unit: 'servings' } }))

    await press(app, 'data-servings-fewer')
    expect(stepper(app)!.value).toBe('1')
    expect(app.root.querySelector<HTMLButtonElement>('[data-servings-fewer]')!.disabled).toBe(true)
  })

  it('puts back the servings when what is typed is not at least 1', async () => {
    const app = await openRecipe(withFacts())

    await typeServings(app, '0')
    expect(stepper(app)!.value).toBe('6')
    await typeServings(app, 'lots')
    expect(stepper(app)!.value).toBe('6')
    expect(amounts(app)[1]).toBe('4')
  })

  it('shows the scaled yield of a range, scaled by its low end', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: frac(4), amountTo: frac(6), unit: 'servings' } }))

    await typeServings(app, '8')

    expect(facts(app)[0]![2]).toBe('8 to 12 servings')
  })

  it('works from a base that is not a whole number, such as 1 1/2 dozen', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: frac(3, 2), amountTo: null, unit: 'dozen' } }))

    expect(facts(app)[0]![2]).toBe('1½ dozen')
    await press(app, 'data-servings-more')
    expect(stepper(app)!.value).toBe('2')
    expect(facts(app)[0]![2]).toBe('2 dozen')
  })

  it('offers only the factor choices for a yield in words, which cannot drive servings', async () => {
    const app = await openRecipe(withFacts({ yield: { amount: null, amountTo: null, unit: 'one 9-inch pie' } }))

    expect(facts(app)[0]).toEqual(['yield', 'Yield', 'one 9-inch pie'])
    expect(stepper(app)).toBeNull()
    await choose(app, '2×')
    expect(facts(app)[0]![2]).toBe('one 9-inch pie')
    expect(amounts(app)[1]).toBe('8')
  })

  it('opens at the servings last set, as the factor is kept for the recipe', async () => {
    const first = await openRecipe(withFacts())
    await typeServings(first, '9')
    first.stop()
    first.root.remove()

    const second = await openRecipe(withFacts())

    expect(stepper(second)!.value).toBe('9')
    expect(amounts(second)[1]).toBe('6')
  })
})

describe('the facts offline', () => {
  const offline = () => {
    throw new TypeError('Failed to fetch')
  }

  it('show from the saved copy, and scaling by servings works from it', async () => {
    const first = await openRecipe(withFacts())
    first.stop()
    first.root.remove()

    localStorage.setItem('kf-signed-in', '1')
    const second = await openRecipe(withFacts(), { 'GET /api/auth/me': offline, 'GET /api/households': offline, [recipePath]: offline })
    expect(second.root.querySelector('main')!.textContent).toContain('saved on this device')
    expect(facts(second)[0]).toEqual(['yield', 'Yield', '6 servings'])

    await typeServings(second, '9')
    expect(facts(second)[0]![2]).toBe('9 servings')
    expect(amounts(second)[1]).toBe('6')
    expect(text(second, '[data-notes]')).toContain('Better the next day.')
  })

  it('show nothing and break nothing for a copy saved before these existed', async () => {
    const first = await openRecipe(soup)
    first.stop()
    first.root.remove()

    localStorage.setItem('kf-signed-in', '1')
    const second = await openRecipe(soup, { 'GET /api/auth/me': offline, 'GET /api/households': offline, [recipePath]: offline })

    expect(second.root.querySelector('[data-recipe-facts]')).toBeNull()
    expect(second.root.querySelector('main')!.textContent).not.toContain('No notes yet.')
  })
})
