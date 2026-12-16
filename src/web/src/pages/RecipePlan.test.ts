import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const plannedPath = `${base}/recipes/${soupId}/planned`

let next: string | null

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${plannedPath}`]: () => Response.json({ on: next }),
  ...extra,
})

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(`/recipes/${soupId}`, answers(extra), true)
}

const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  next = null
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('planning from the recipe page', () => {
  it('plans the recipe at the scale shown on a day of this week and says when it is planned', async () => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '2', units: 'us' }))
    let sent: { url: string; body: unknown } | null = null
    const app = await open({
      [`POST ${base}/week-plans/2026-12-14/meals`]: async (request) => {
        sent = { url: request.url, body: await request.json() }
        next = '2026-12-17'
        return Response.json({ week: '2026-12-14', eaters: [], meals: [] })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-this]')).not.toBeNull())
    expect(app.root.querySelector('[data-recipe-planned]')).toBeNull()

    app.root.querySelector<HTMLButtonElement>('[data-plan-this]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-this-day] select')).not.toBeNull())
    expect(text(dialog()!.querySelector('h2, [role="heading"]'))).toBe('Plan Lentil soup')
    const select = dialog()!.querySelector<HTMLSelectElement>('[data-plan-this-day] select')!
    expect([...select.options].map((o) => o.value)).toEqual([
      ...Array.from({ length: 7 }, (_, at) => `2026-12-${14 + at}`),
      ...Array.from({ length: 7 }, (_, at) => `2026-12-${21 + at}`),
    ])
    expect(select.value).toBe('2026-12-16')
    select.value = '2026-12-17'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    document.body.querySelector<HTMLButtonElement>('[data-plan-this-confirm]')!.click()

    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-this-done]')).not.toBeNull())
    expect(sent!.body).toEqual({ day: '2026-12-17', kind: 'Recipe', recipeId: soupId, scale: { numerator: 2, denominator: 1 } })
    expect(text(dialog()!.querySelector('[data-plan-this-done]'))).toContain('Planned for Thursday 17 December')
    await vi.waitFor(() => expect(text(app.root.querySelector('[data-recipe-planned]'))).toBe('Planned for Thursday'))
    expect(app.root.querySelector('[data-recipe-planned] a')!.getAttribute('href')).toBe('/plan/2026-12-14')
  })

  it('offers next week too and files the meal under that week', async () => {
    let url = ''
    const app = await open({
      [`POST ${base}/week-plans/2026-12-21/meals`]: (request) => {
        url = request.url
        return Response.json({ week: '2026-12-21', eaters: [], meals: [] })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-this]')).not.toBeNull())

    app.root.querySelector<HTMLButtonElement>('[data-plan-this]')!.click()
    await vi.waitFor(() => expect(dialog()!.querySelector('[data-plan-this-day] select')).not.toBeNull())
    const select = dialog()!.querySelector<HTMLSelectElement>('[data-plan-this-day] select')!
    select.value = '2026-12-23'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    document.body.querySelector<HTMLButtonElement>('[data-plan-this-confirm]')!.click()

    await vi.waitFor(() => expect(url).toContain('/week-plans/2026-12-21/meals'))
  })

  it('says when it is next planned, with the date when that is more than a week away', async () => {
    next = '2026-12-30'
    const app = await open()

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-recipe-planned]'))).toBe('Planned for Wednesday 30 December'))
    expect(app.root.querySelector('[data-recipe-planned] a')!.getAttribute('href')).toBe('/plan/2026-12-28')
    const asked = app.requests.find((r) => new URL(r.url).pathname === plannedPath)!
    expect(new URL(asked.url).searchParams.get('from')).toBe('2026-12-16')
  })

  it('says a connection is needed offline and plans nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-this]')).not.toBeNull())
    expect(app.root.querySelector<HTMLButtonElement>('[data-plan-this]')!.disabled).toBe(true)
    expect(app.root.querySelector('[data-plan-this]')!.getAttribute('aria-describedby')).toBe('recipe-offline-needs')
    expect(text(app.root.querySelector('#recipe-offline-needs'))).toContain('plan')
  })
})
