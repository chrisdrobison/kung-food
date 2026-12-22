import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail, SubstituteSuggestionsDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const makeUsage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z', ...over })
const makeLine = (lineId: string, fit: string, similar: string[] = []) => ({ lineId, fit, substitute: fit === 'Substitute' ? 'Use the same amount of butter.' : null, similar })

let fit: unknown
let suggested: () => Response | Promise<Response>
let asked: number
let model: ModelUsageDetail

const apps: { unmount: () => void }[] = []

async function open() {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    `/recipes/${soupId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
      [`GET ${base}/pantry/recipes/${soupId}`]: () => Response.json(fit),
      [`GET ${base}/model-usage`]: () => Response.json(model),
      [`POST ${base}/pantry/recipes/${soupId}/suggestions`]: () => {
        asked += 1
        return suggested()
      },
    },
    true,
  )
  apps.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const button = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-suggest-substitutes]')
const findRow = (app: App, lineId: string) => [...app.root.querySelectorAll('[data-ingredient]')][['flour', 'garlic', 'chilli', 'salt', 'loose', 'oil'].indexOf(lineId)]!
const answer = (suggestions: SubstituteSuggestionsDetail['suggestions']) => () => Response.json({ suggestions })

beforeEach(async () => {
  fit = {
    stocked: true,
    missing: ['Garlic', 'Flour'],
    substituted: ['Oil'],
    unrecognised: 0,
    useSoon: [],
    lines: [makeLine('flour', 'ToBuy', ['Trout']), makeLine('garlic', 'ToBuy'), makeLine('oil', 'Substitute')],
  }
  model = makeUsage()
  asked = 0
  suggested = answer([{ lineId: 'flour', foods: ['Yogurt'], sentence: 'The sauce will be sharper.' }])
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('suggesting substitutes on a recipe', () => {
  it('asks nothing until the button is pressed, then marks the line a suggestion and says how, in place of the similar foods', async () => {
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())
    expect(asked).toBe(0)
    expect(readText(findRow(app, 'flour').querySelector('[data-fit-similar]'))).toBe('Similar: trout')

    button(app)!.click()

    await vi.waitFor(() => expect(readText(findRow(app, 'flour').querySelector('[data-fit-mark]'))).toBe('Suggestion'))
    expect(asked).toBe(1)
    expect(readText(findRow(app, 'flour').querySelector('[data-fit-suggestion]'))).toBe('Try yogurt. The sauce will be sharper.')
    expect(findRow(app, 'flour').querySelector('[data-fit-similar]')).toBeNull()
    expect(readText(findRow(app, 'garlic').querySelector('[data-fit-mark]'))).toBe('To buy')
    expect(readText(findRow(app, 'oil').querySelector('[data-fit-mark]'))).toBe('Substitute')
    expect(readText(app.root.querySelector('[data-fit-words]'))).toBe('Buy garlic and flour · 1 substitute')
  })

  it('is busy while the model is asked and cannot be pressed twice', async () => {
    let finish: (response: Response) => void = () => {}
    suggested = () => new Promise<Response>((resolve) => (finish = resolve))
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())

    button(app)!.click()

    await vi.waitFor(() => expect(button(app)!.disabled).toBe(true))
    button(app)!.click()
    finish(Response.json({ suggestions: [] }))
    await vi.waitFor(() => expect(button(app)!.disabled).toBe(false))
    expect(asked).toBe(1)
  })

  it('says so when nothing is left to show', async () => {
    suggested = answer([])
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())

    button(app)!.click()

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-suggest-none]'))).toBe('No suggestion for these foods.'))
    expect(app.root.querySelector('[data-fit-suggestion]')).toBeNull()
  })

  it('shows the sentence the server gives when it refuses', async () => {
    suggested = () => makeProblemResponse(429, 'model-budget-spent', 'This household has spent its model budget for the month.')
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())

    button(app)!.click()

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-suggest-refusal]'))).toBe('This household has spent its model budget for the month.'))
    expect(readText(findRow(app, 'flour').querySelector('[data-fit-mark]'))).toBe('To buy')
  })

  it('has the suggestions only while the page is open', async () => {
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())
    button(app)!.click()
    await vi.waitFor(() => expect(readText(findRow(app, 'flour').querySelector('[data-fit-mark]'))).toBe('Suggestion'))

    await app.router.push('/recipes')
    await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).toBeNull())
    await app.router.push(`/recipes/${soupId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).not.toBeNull())

    expect(app.root.querySelector('[data-fit-suggestion]')).toBeNull()
    expect(readText(findRow(app, 'flour').querySelector('[data-fit-mark]'))).toBe('To buy')
  })

  it('adds one sentence to the words about the pantry marks', async () => {
    const app = await open()

    findMenuButton(app.root, 'About the pantry marks')!.click()

    await vi.waitFor(() => expect(document.body.textContent).toContain('Suggestion means a model proposed it, so check it first.'))
  })

  it.each([
    ['no line is to buy', false, () => (fit = { stocked: true, missing: [], substituted: ['Oil'], unrecognised: 0, useSoon: [], lines: [makeLine('flour', 'OnHand'), makeLine('oil', 'Substitute')] })],
    ['no model is configured', true, () => (model = makeUsage({ modelConfigured: false }))],
    ['the budget is spent', true, () => (model = makeUsage({ budgetSpent: true }))],
  ])('does not offer the button when %s', async (_, readsModel, arrange) => {
    arrange()
    const app = await open()
    if (readsModel) await vi.waitFor(() => expect(app.requests.some((request) => request.url.endsWith('/model-usage'))).toBe(true))
    await app.settle()

    expect(button(app)).toBeNull()
  })

  it('stops offering the button when the device goes offline', async () => {
    const app = await open()
    await vi.waitFor(() => expect(button(app)).not.toBeNull())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(button(app)).toBeNull())
  })
})
