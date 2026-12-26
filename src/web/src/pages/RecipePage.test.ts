import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFactor, chooseUnits } from '@/test/recipeToolbar'
import { readText } from '@/test/queries'
import { doughId, household, householdId, linkedSoup, pizzaWithDough, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(soup),
}

async function openRecipe(windowWidth: number, contentWidth: number, answers: Record<string, () => Response> = online) {
  stubViewport(windowWidth)
  stubContainerWidth(contentWidth)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof openRecipe>>


const readLines = (app: Mounted) =>
  [...app.root.querySelectorAll('[data-ingredient]')].map((li) => [
    li.querySelector('[data-amount]')!.textContent!.trim(),
    li.querySelector('[data-name]')!.textContent!.trim(),
  ])

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the source of an imported recipe', () => {
  const imported = {
    ...soup,
    provenance: {
      sourceUrl: 'https://www.recipes.example/lentil-soup',
      method: 'JsonLd' as const,
      importId: 'import-1',
      importedAt: '2026-12-08T10:00:01Z',
      parserVersion: 1,
    },
  }

  it('is a link to the page, by its host, beside the title, and opens in a new tab', async () => {
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(imported) })

    const link = app.root.querySelector<HTMLAnchorElement>('[data-recipe-source] a')!
    expect(app.root.querySelector('[data-recipe-source]')!.textContent).toContain('Imported from recipes.example')
    expect(link.getAttribute('href')).toBe('https://www.recipes.example/lentil-soup')
    expect(link.getAttribute('target')).toBe('_blank')
    expect(link.getAttribute('rel')).toBe('noopener noreferrer')
  })

  it('names no source for a recipe imported from a file', async () => {
    const fromFile = {
      ...imported,
      provenance: { ...imported.provenance, sourceUrl: null, method: 'DocumentText' as const, kind: 'File' as const, fileName: '<b>stew</b>.pdf' },
    }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(fromFile) })

    expect(app.root.querySelector('[data-recipe-source]')).toBeNull()
    expect(app.root.querySelector('main')!.textContent).not.toContain('stew')
  })

  it('says an assistant saved the recipe, naming its token as text, with no import behind it', async () => {
    const byAssistant = {
      ...soup,
      provenance: {
        sourceUrl: null,
        method: 'AssistantSaved' as const,
        importId: null,
        importedAt: '2026-12-08T10:00:01Z',
        parserVersion: 2,
        kind: 'Assistant' as const,
        assistantTokenName: '<b>Claude Code</b> on my laptop',
      },
    }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(byAssistant) })

    const source = app.root.querySelector('[data-recipe-source-assistant]')!
    expect(source.textContent?.replace(/\s+/g, ' ').trim()).toBe('Saved by an assistant (token: <b>Claude Code</b> on my laptop)')
    expect(source.hasAttribute('data-recipe-source')).toBe(true)
    expect(source.querySelector('a, b')).toBeNull()
  })

  it('adds the address the assistant gave, as a link that opens in a new tab', async () => {
    const byAssistant = {
      ...soup,
      provenance: {
        sourceUrl: 'https://www.recipes.example/lentil-soup',
        method: 'AssistantSaved' as const,
        importId: null,
        importedAt: '2026-12-08T10:00:01Z',
        parserVersion: 2,
        kind: 'Assistant' as const,
        assistantTokenName: 'Laptop',
      },
    }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(byAssistant) })

    const source = app.root.querySelector('[data-recipe-source-assistant]')!
    const link = source.querySelector<HTMLAnchorElement>('a')!
    expect(source.textContent?.replace(/\s+/g, ' ').trim()).toContain('Saved by an assistant (token: Laptop) from recipes.example')
    expect(link.getAttribute('href')).toBe('https://www.recipes.example/lentil-soup')
    expect(link.getAttribute('rel')).toBe('noopener noreferrer')
  })

  it('is not shown for a recipe written by hand', async () => {
    const app = await openRecipe(1360, 1120)

    expect(app.root.querySelector('[data-recipe-source]')).toBeNull()
  })

  it('is not made a link when the address is not a web address', async () => {
    const hostile = { ...imported, provenance: { ...imported.provenance, sourceUrl: 'javascript:alert(1)' } }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(hostile) })

    expect(app.root.querySelector('[data-recipe-source]')).toBeNull()
  })
})

describe('opening a recipe', () => {
  it('names each ingredient group, so a screen reader can tell them apart', async () => {
    const app = await openRecipe(1360, 1120)
    const names = [...app.root.querySelectorAll('main [role="group"]')].map((g) => g.getAttribute('aria-label'))
    expect(names).toEqual(['Soup', 'Finish'])
  })

  it('shows the title, the ingredient groups and the step groups in order', async () => {
    const app = await openRecipe(1360, 1120)
    expect(app.root.querySelector('main h1')?.textContent).toBe('Lentil soup')
    const headings = [...app.root.querySelectorAll('main h3')].map((h) => h.textContent?.trim())
    expect(headings).toEqual(['Soup', 'Finish', 'Cook'])
    expect(readLines(app).map(([, name]) => name)).toEqual([
      'flour, sifted',
      'garlic',
      'chilli flakes',
      'salt, to taste',
      'a handful of parsley, torn',
      'olive oil',
    ])
    expect([...app.root.querySelectorAll('main [data-step-text]')].map((step) => step.textContent?.trim())).toEqual([
      'Warm the oil.',
      'Add the lentils.',
      'Serve hot.',
    ])
    expect([...app.root.querySelectorAll('main ol')].map((ol) => ol.getAttribute('start'))).toEqual(['1', '3'])
  })

  it('offers an Edit control that opens the editor', async () => {
    const app = await openRecipe(1360, 1120)
    await openMenu(findMenuButton(app.root, 'More for this recipe')!)
    expect(findEntryNamed('Edit')!.getAttribute('href')).toBe(`/recipes/${soupId}/edit`)
  })

  it('offers a Versions link that opens the versions of the recipe', async () => {
    const app = await openRecipe(1360, 1120)
    await openMenu(findMenuButton(app.root, 'More for this recipe')!)
    expect(findEntryNamed('Versions')!.getAttribute('href')).toBe(`/recipes/${soupId}/history`)
  })

  it('shows 1/3, a range, a count and a line with no quantity', async () => {
    const app = await openRecipe(1360, 1120)
    expect(readLines(app).map(([amount]) => amount)).toEqual(['⅓ cup', '4', '½ to 1 tsp', '', '', '1 tbsp'])
  })

  it('on a 1360 px window shows ingredients and method side by side, and no Cooked heading for a recipe never cooked', async () => {
    const app = await openRecipe(1360, 1120)
    expect([...app.root.querySelectorAll('main h2')].map((h) => h.textContent?.trim())).toEqual(['Ingredients', 'Instructions'])
    expect(app.root.querySelector('main [role="tablist"]')).toBeNull()
  })

  it('on a 390 px window shows ingredients, method and notes as tabs, with the bottom bar visible', async () => {
    const app = await openRecipe(390, 390)
    expect([...app.root.querySelectorAll('main [role="tab"]')].map((t) => t.textContent?.trim())).toEqual(['Ingredients', 'Instructions'])
    expect([...app.root.querySelectorAll('[data-shell="phone"] nav a')].map((a) => a.getAttribute('aria-label') ?? a.textContent?.trim())).toEqual(['Tonight', 'Recipes', 'Plan', 'Pantry', 'Shopping'])
  })

  it('says so when there is no such recipe', async () => {
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => makeProblemResponse(404, 'recipe-not-found', 'No such recipe.') })
    expect(app.root.querySelector('main h1')?.textContent).toBe('Recipe not found')
  })

  it('shows the problem the API gives when the recipe cannot be read', async () => {
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => makeProblemResponse(500, 'boom', 'The kitchen is on fire.') })
    expect(app.root.querySelector('main')!.textContent).toContain('The kitchen is on fire.')
  })
})

describe('scaling and units', () => {
  it('scales the exact fractions and renders them at 3x', async () => {
    const app = await openRecipe(1360, 1120)
    await chooseFactor(app.root, '3×')
    expect(readLines(app).map(([amount]) => amount)).toEqual(['1 cup', '12', '1½ tsp to 1 tbsp', '', '', '3 tbsp'])
  })

  it('shows metric amounts in the metric view', async () => {
    const app = await openRecipe(1360, 1120)
    await chooseUnits(app.root, 'Metric')
    expect(readLines(app)[0]![0]).toMatch(/mL$/)
  })

  it('returns to the starting amounts at 1x', async () => {
    const app = await openRecipe(1360, 1120)
    const before = readLines(app)
    await chooseFactor(app.root, '2×')
    expect(readLines(app)).not.toEqual(before)
    await chooseFactor(app.root, '1×')
    expect(readLines(app)).toEqual(before)
  })

  it('opens at the scale and units last chosen for this recipe', async () => {
    const first = await openRecipe(1360, 1120)
    await chooseFactor(first.root, '3×')
    await chooseUnits(first.root, 'Metric')
    const chosen = readLines(first)
    first.stop()
    first.root.remove()
    const second = await openRecipe(1360, 1120)
    expect(readLines(second)).toEqual(chosen)
  })
})

describe('opening a recipe offline', () => {
  const throwOfflineError = () => {
    throw new TypeError('Failed to fetch')
  }

  it('shows the copy saved when it was opened online', async () => {
    const first = await openRecipe(1360, 1120)
    const seen = readLines(first)
    first.stop()
    first.root.remove()

    localStorage.setItem('kf-signed-in', '1')
    const second = await openRecipe(1360, 1120, {
      'GET /api/auth/me': throwOfflineError,
      'GET /api/households': throwOfflineError,
      [recipePath]: throwOfflineError,
    })
    expect(readLines(second)).toEqual(seen)
    expect(second.root.querySelector('main')!.textContent).toContain('saved on this device')
  })

  it('says it could not reach the server for a recipe never opened', async () => {
    localStorage.setItem('kf-signed-in', '1')
    const app = await openRecipe(1360, 1120, { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError, [recipePath]: throwOfflineError })
    expect(app.root.querySelector('main')!.textContent).toContain('Could not reach Kung Food')
  })
})

describe('keeping the screen on', () => {
  it('asks for a screen wake lock while the recipe is open and lets it go on leaving', async () => {
    const release = vi.fn(async () => {})
    const request = vi.fn(async () => ({ released: false, release }))
    vi.stubGlobal('navigator', { ...navigator, wakeLock: { request } })
    const app = await openRecipe(1360, 1120)
    expect(request).toHaveBeenCalledWith('screen')
    await app.router.push('/recipes')
    await flushPromises()
    expect(release).toHaveBeenCalled()
  })
})

describe('a step that links ingredients', () => {
  it('marks each linked piece of the text inline, with the whole ingredient line as its description', async () => {
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(linkedSoup) })
    const steps = [...app.root.querySelectorAll('main ol li')]
    expect(steps[0]!.textContent).toContain('Warm the oil.')
    const marks = [...app.root.querySelectorAll<HTMLElement>('[data-step-link]')]
    expect(marks.map((m) => m.textContent)).toEqual(['oil', 'chilli', 'flour'])
    expect(marks.map((m) => document.getElementById(m.getAttribute('aria-describedby')!)?.textContent)).toEqual([
      'Ingredient: 1 tbsp olive oil',
      'Ingredient: ½ to 1 tsp chilli flakes',
      'Ingredient: ⅓ cup flour, sifted',
    ])
    expect(steps[1]!.textContent).toContain('Add chilli and flour.')
  })

  it('finds an ingredient a step names and opens its line at the scale and units shown', async () => {
    const app = await openRecipe(1360, 1120)
    const findMark = () => app.root.querySelector<HTMLButtonElement>('button[data-step-link]')!
    const readPopover = () => [...document.body.querySelectorAll('[data-step-ingredient-lines] li')].map(readText)
    expect(findMark().textContent).toBe('oil')
    expect(app.root.querySelector('[data-step-text]')!.textContent).toBe('Warm the oil.')
    expect(document.getElementById(findMark().getAttribute('aria-describedby')!)!.textContent).toBe('Ingredient: 1 tbsp olive oil')

    findMark().click()
    await vi.waitFor(() => expect(readPopover()).toEqual(['1 tbsp olive oil']))
    findMark().click()
    await vi.waitFor(() => expect(readPopover()).toEqual([]))

    await chooseFactor(app.root, '2×')
    await chooseUnits(app.root, 'Metric')
    findMark().click()
    await vi.waitFor(() => expect(readPopover()).toEqual(['30 mL olive oil']))
    expect(document.getElementById(findMark().getAttribute('aria-describedby')!)!.textContent).toBe('Ingredient: 30 mL olive oil')
  })

  it('names the group of each line when a step could mean two', async () => {
    const line = soup.ingredientGroups.flatMap((group) => group.lines).find((candidate) => candidate.food === 'olive oil')!
    const twice = {
      ...soup,
      ingredientGroups: [{ id: 'g1', name: 'Soup', lines: [line] }, { id: 'g2', name: 'To serve', lines: [{ ...line, id: 'other' }] }],
    }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(twice) })
    app.root.querySelector<HTMLButtonElement>('button[data-step-link]')!.click()
    await vi.waitFor(() => expect([...document.body.querySelectorAll('[data-step-ingredient-lines] li')].map(readText)).toEqual(['1 tbsp olive oil Soup', '1 tbsp olive oil To serve']))
    const mark = app.root.querySelector('button[data-step-link]')!
    expect(document.getElementById(mark.getAttribute('aria-describedby')!)!.textContent).toBe('Ingredient: 1 tbsp olive oil (Soup), 1 tbsp olive oil (To serve)')
  })

  it('shows a step that names no ingredient as plain text', async () => {
    const unnamed = { ...soup, stepGroups: [{ id: 's1', name: null, steps: [{ id: 'a', text: 'Serve hot.', links: [] }] }] }
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(unnamed) })
    expect(app.root.querySelector('[data-step-link]')).toBeNull()
  })

  it('opens a recipe saved on the device before links existed', async () => {
    const cached = JSON.parse(JSON.stringify(soup)) as typeof soup
    for (const group of cached.stepGroups) for (const step of group.steps) delete (step as { links?: unknown }).links
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(cached) })
    expect([...app.root.querySelectorAll('main [data-step-text]')].map((step) => step.textContent?.trim())).toEqual([
      'Warm the oil.',
      'Add the lentils.',
      'Serve hot.',
    ])
  })
})

describe('a line that uses another recipe', () => {
  it('shows Recipe: and its title after the line, as a link to that recipe', async () => {
    const app = await openRecipe(1360, 1120, { ...online, [recipePath]: () => Response.json(pizzaWithDough) })

    const [dough, cheese] = [...app.root.querySelectorAll('[data-ingredient]')]
    const link = dough!.querySelector<HTMLAnchorElement>('[data-sub-recipe] a')!
    expect(link.textContent!.trim()).toBe('Recipe: Pizza dough')
    expect(link.getAttribute('href')).toBe(`/recipes/${doughId}`)
    expect(cheese!.querySelector('[data-sub-recipe]')).toBeNull()
  })
})
