import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { formatMoney } from './modelUsageText'

const usagePath = `/api/households/${householdId}/model-usage`

let usage: ModelUsageDetail
let browser: ReturnType<typeof stubPasskeyBrowser>

async function open(answer: () => Response = () => Response.json(usage)) {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([household]),
      [`GET /api/households/${householdId}/eaters`]: () => Response.json([]),
      [`GET ${usagePath}`]: answer,
    },
    true,
  )
  await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-model-usage]')!
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const sentence = (app: Mounted) => text(section(app).querySelector('[data-model-usage-sentence]'))

beforeEach(() => {
  usage = { modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0.37, capUsd: 1, calls: 12, resetsAt: '2027-01-01T00:00:00Z' }
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  browser.restore()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('model usage on the account page', () => {
  it('says what the household used this month against its cap, in dollars', async () => {
    const app = await open()

    expect(section(app).querySelector('h2')!.textContent).toBe('Model usage')
    expect(sentence(app)).toBe('Used $0.37 of $1.00')
    expect(text(section(app).querySelector('li'))).toContain('This month')
    expect(section(app).querySelector('[data-model-usage-spent]')).toBeNull()
  })

  it('says so, and when it starts again, once the cap is spent', async () => {
    usage = { ...usage, budgetSpent: true, spentUsd: 1.0002 }

    const app = await open()

    expect(sentence(app)).toBe('The budget is spent. It starts again on 1 January (UTC).')
  })

  it('says AI is paused on the server, and until when, when the server ceiling is reached', async () => {
    usage = { ...usage, serverPaused: true }

    const app = await open()

    expect(sentence(app)).toBe('AI is paused on this server until 1 January (UTC).')
  })

  it('says the server is paused before a spent budget, and not included before both', async () => {
    usage = { ...usage, serverPaused: true, budgetSpent: true }
    expect(sentence(await open())).toBe('AI is paused on this server until 1 January (UTC).')
    document.body.innerHTML = ''

    usage = { ...usage, capUsd: 0 }
    expect(sentence(await open())).toBe('AI is not included for this household.')
  })

  it('says AI is not included, not a spent budget, when the household budget is zero', async () => {
    usage = { ...usage, capUsd: 0, budgetSpent: true, spentUsd: 0, calls: 0 }

    const app = await open()

    expect(sentence(app)).toBe('AI is not included for this household.')
    expect(section(app).textContent).not.toContain('$0.00')
  })

  it('says that no model is set up and shows no figures', async () => {
    usage = { ...usage, modelConfigured: false, capUsd: 0, spentUsd: 0, calls: 0 }

    const app = await open()

    expect(sentence(app)).toBe('No model is set up on this server.')
    expect(section(app).textContent).not.toContain('$')
  })

  it('is read only: it has no control but the explanation', async () => {
    const app = await open()

    expect([...section(app).querySelectorAll('button, input, select, textarea')].map((e) => e.getAttribute('aria-label'))).toEqual([
      'About model usage',
    ])
  })

  it('says it could not be loaded when the server cannot be reached', async () => {
    const app = await open(() => {
      throw new TypeError('Failed to fetch')
    })

    expect(section(app).getAttribute('data-state')).toBe('failed')
    expect(sentence(app)).toBe('Could not load model usage.')
  })
})

describe('showing a money amount', () => {
  it('rounds only for display, and never shows a small spend as nothing', () => {
    expect(formatMoney(0.0001489)).toBe('less than $0.01')
    expect(formatMoney(0)).toBe('$0.00')
    expect(formatMoney(0.374)).toBe('$0.37')
    expect(formatMoney(1)).toBe('$1.00')
    expect(formatMoney(12.5)).toBe('$12.50')
  })
})
