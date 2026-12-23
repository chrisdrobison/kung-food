import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CookLogEntryDetail, RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findEntryNamed, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const logPath = `${base}/recipes/${soupId}/cook-log`
const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Robin', hasLogin: false, dietaryFlags: [] }
const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Sam', hasLogin: true, dietaryFlags: [] }

const entry: CookLogEntryDetail = {
  id: 'bbbbbbbb-0000-4000-8000-000000000001',
  cookedOn: '2026-12-01',
  scale: { numerator: 2, denominator: 1 },
  recordedBy: cook.id,
  recordedAt: '2026-12-01T19:00:00Z',
  verdicts: [{ eaterId: robin.id, eaterName: 'Robin', verdict: 'Refused', note: 'Too spicy' }],
  note: 'Doubled for a party',
}
const summary = {
  lastCookedOn: '2026-12-01',
  timesCooked: 1,
  verdicts: [{ eaterId: robin.id, eaterName: 'Robin', verdict: 'Refused' as const, cookedOn: '2026-12-01', note: 'Too spicy' }],
}

let entries: CookLogEntryDetail[]
let detail: RecipeDetail

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(detail),
  [`GET ${base}/eaters`]: () => Response.json([robin, sam]),
  [`GET ${logPath}`]: () => Response.json(entries),
  ...extra,
})

const mounted: { stop: () => void; unmount: () => void }[] = []

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, buildAnswerRoutes(extra), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).toContain('Cooked'))
  return app
}

const sheet = () => document.body.querySelector<HTMLElement>('[data-cook-log-form]')

beforeEach(async () => {
  entries = [entry]
  detail = { ...soup, cookLog: summary }
  localStorage.clear()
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

describe('the cook log on a recipe', () => {
  it('shows when it was last cooked, how often and each eater latest verdict as words', async () => {
    const app = await open()

    const section = app.root.querySelector('[data-cook-log-summary]')!
    expect(readText(section)).not.toContain('Last cooked')
    expect(readText(app.root.querySelector('[data-recipe-facts]'))).toMatch(/Cooked .+ ago/)
    expect(readText(section.querySelector('[data-cook-count]'))).toBe('Cooked once')
    expect(readText(section.querySelector('[data-latest-verdict]'))).toBe('Robin: Refused')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))
    expect(readText(app.root.querySelector('[data-cook-log-entry]'))).toContain('Doubled for a party')
  })

  it('shows nothing about cooking in the facts when the recipe was never cooked', async () => {
    detail = { ...soup }
    entries = []
    const app = await open()

    expect(app.root.querySelector('[data-cook-log-summary]')).toBeNull()
    expect(app.root.querySelector('[data-cook-log-none]')).toBeNull()
    expect(app.root.textContent).not.toContain('Not cooked yet.')
    expect(readText(app.root.querySelector('main'))).not.toMatch(/Cooked .+ ago/)
  })

  it('records a cook with a verdict for one eater and shows the new summary', async () => {
    let sent: unknown = null
    const app = await open({
      [`POST ${logPath}`]: async (request) => {
        sent = await request.json()
        const saved: CookLogEntryDetail = {
          ...entry,
          id: 'bbbbbbbb-0000-4000-8000-000000000002',
          cookedOn: '2026-12-09',
          scale: { numerator: 1, denominator: 1 },
          verdicts: [{ eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved' }],
          note: null,
        }
        entries = [saved, entry]
        detail = {
          ...soup,
          cookLog: {
            lastCookedOn: '2026-12-09',
            timesCooked: 2,
            verdicts: [
              { eaterId: robin.id, eaterName: 'Robin', verdict: 'Refused', cookedOn: '2026-12-01' },
              { eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved', cookedOn: '2026-12-09' },
            ],
          },
        }
        return Response.json(saved, { status: 201 })
      },
    })

    app.root.querySelector<HTMLButtonElement>('[data-cooked-this]')!.click()
    await vi.waitFor(() => expect(sheet()!.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
    const select = sheet()!.querySelector<HTMLSelectElement>(`[data-verdict-eater="${sam.id}"] select`)!
    select.value = 'Loved'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    sheet()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-count]')?.textContent).toBe('Cooked 2 times'))
    expect(sent).toMatchObject({ scale: { numerator: 1, denominator: 1 }, verdicts: [{ eaterId: sam.id, verdict: 'Loved' }] })
    expect(app.root.querySelectorAll('[data-latest-verdict]')).toHaveLength(2)
  })

  it('refuses a missing scale without asking the server', async () => {
    const app = await open({ [`POST ${logPath}`]: () => makeProblemResponse(500, 'never', 'Should not be asked.') })

    app.root.querySelector<HTMLButtonElement>('[data-cooked-this]')!.click()
    await vi.waitFor(() => expect(sheet()).not.toBeNull())
    const field = sheet()!.querySelector<HTMLInputElement>('input[name="cook-scale"]')!
    field.value = 'lots'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    sheet()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await vi.waitFor(() => expect(readText(sheet())).toContain('whole number or a fraction'))
    expect(app.requests.some((request) => request.method === 'POST')).toBe(false)
  })

  it('clears the scale message when the scale is changed', async () => {
    const app = await open()
    app.root.querySelector<HTMLButtonElement>('[data-cooked-this]')!.click()
    await vi.waitFor(() => expect(sheet()).not.toBeNull())
    const field = sheet()!.querySelector<HTMLInputElement>('input[name="cook-scale"]')!
    field.value = 'lots'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    sheet()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()
    await vi.waitFor(() => expect(readText(sheet())).toContain('whole number or a fraction'))

    field.value = '2'
    field.dispatchEvent(new Event('input', { bubbles: true }))

    await vi.waitFor(() => expect(readText(sheet())).not.toContain('whole number or a fraction'))
  })

  it('names no planned meal when recorded from the recipe page', async () => {
    let sent: Record<string, unknown> = {}
    const app = await open({
      [`POST ${logPath}`]: async (request) => {
        sent = (await request.json()) as Record<string, unknown>
        return Response.json(entry, { status: 201 })
      },
    })
    app.root.querySelector<HTMLButtonElement>('[data-cooked-this]')!.click()
    await vi.waitFor(() => expect(sheet()!.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
    expect(sheet()!.querySelector('[data-verdict-add]')).toBeNull()

    sheet()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await vi.waitFor(() => expect(Object.keys(sent).length).toBeGreaterThan(0))
    expect('plannedMeal' in sent).toBe(false)
  })

  it('shows on the recipe list when a recipe was last cooked, and says so of one never cooked', async () => {
    const item = { id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] }
    const never = { ...item, id: '22222222-0000-4000-8000-000000000009', title: 'Soda bread' }
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp('/recipes', buildAnswerRoutes({ [`GET ${base}/recipes`]: () => Response.json([{ ...item, lastCookedOn: '2000-01-01' }, never]) }), true)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-recipe-list] li')).toHaveLength(2))

    const marks = app.root.querySelectorAll('[data-recipe-line]')
    expect([...marks].map((mark) => readText(mark))).toEqual(['Cooked on 1 January 2000', 'Never cooked'])
  })

  it('keeps Edit and Delete of an entry in a menu named for its date, Delete last and as a danger', async () => {
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))
    const entryRow = app.root.querySelector('[data-cook-log-entry]')!
    expect(entryRow.querySelector('[data-cook-log-edit], [data-cook-log-delete]')).toBeNull()

    await openMenu(findMenuButton(entryRow, 'More for the cook on 1 December 2026')!)

    expect(findMenuEntries().map((item) => item.textContent?.trim())).toEqual(['Edit', 'Delete'])
    expect(findEntryNamed('Delete')!.className).toContain('text-error')
  })

  it('opens the editor from the menu', async () => {
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))

    await chooseFromMenu(findMenuButton(app.root, 'More for the cook on 1 December 2026')!, 'Edit')

    await vi.waitFor(() => expect(sheet()).not.toBeNull())
  })

  it('disables Edit and Delete in the menu when the connection is lost', async () => {
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-log-offline]')).not.toBeNull())

    await openMenu(findMenuButton(app.root, 'More for the cook on 1 December 2026')!)

    expect(findEntryNamed('Edit')!.getAttribute('data-disabled')).not.toBeNull()
    expect(findEntryNamed('Delete')!.getAttribute('data-disabled')).not.toBeNull()
  })

  it('deletes an entry after asking and puts focus on the next entry menu', async () => {
    const second = { ...entry, id: 'bbbbbbbb-0000-4000-8000-000000000002', cookedOn: '2026-11-20' }
    entries = [entry, second]
    detail = { ...soup, cookLog: { ...summary, timesCooked: 2 } }
    const app = await open({
      [`DELETE ${logPath}/${entry.id}`]: () => {
        entries = [second]
        detail = { ...soup, cookLog: { ...summary, timesCooked: 1, lastCookedOn: '2026-11-20' } }
        return new Response(null, { status: 204 })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(2))

    await chooseFromMenu(findMenuButton(app.root, 'More for the cook on 1 December 2026')!, 'Delete')
    await vi.waitFor(() => expect(document.body.querySelector('[data-cook-log-confirm-delete]')).not.toBeNull())
    document.body.querySelector<HTMLButtonElement>('[data-cook-log-confirm-delete]')!.click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for the cook on 20 November 2026')))
  })

  it('puts focus on the Cooked this button after the last entry is deleted', async () => {
    const app = await open({
      [`DELETE ${logPath}/${entry.id}`]: () => {
        entries = []
        detail = { ...soup }
        return new Response(null, { status: 204 })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(1))

    await chooseFromMenu(findMenuButton(app.root, 'More for the cook on 1 December 2026')!, 'Delete')
    await vi.waitFor(() => expect(document.body.querySelector('[data-cook-log-confirm-delete]')).not.toBeNull())
    document.body.querySelector<HTMLButtonElement>('[data-cook-log-confirm-delete]')!.click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-cook-log-entry]')).toHaveLength(0))
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-cooked-this]')))
  })

  it('draws no Cooked section for a recipe never cooked', async () => {
    detail = { ...soup }
    entries = []
    const app = await open()

    expect(app.root.querySelector('[data-cook-log-section]')).toBeNull()
    expect([...app.root.querySelectorAll('h2')].map((heading) => heading.textContent?.trim())).not.toContain('Cooked')
  })

  it('keeps the Cooked section and its offline line offline when there is a summary', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    const app = await open()

    expect(app.root.querySelector('[data-cook-log-section] h2')?.textContent).toBe('Cooked')
    expect(app.root.querySelector('[data-cook-log-summary]')).not.toBeNull()
    expect(readText(app.root.querySelector('[data-cook-log-offline]'))).toBe('The list of cooks and changing it need a connection.')
  })
})
