import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CookLogEntryDetail, RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findEntryNamed, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { makeFraction, household, householdId, soup, soupId } from '@/test/recipeFakes'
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
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-header]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>

const findPanel = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const findForm = () => document.body.querySelector<HTMLFormElement>('[data-cook-log-form]')
const listEntries = () => [...document.body.querySelectorAll<HTMLElement>('[data-cook-log-entry]')]
const readPanelTitle = () => readText(findPanel()!.querySelector('h2'))
const findVerdictLine = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-verdict-line]')
const pressInPanel = (selector: string) => findPanel()!.querySelector<HTMLButtonElement>(selector)!.click()
const pressVerdict = (name: string) => pressInPanel(`button[aria-label="${name}"]`)
const findVerdict = (name: string) => findPanel()!.querySelector<HTMLButtonElement>(`button[aria-label="${name}"]`)!

async function openHistory(app: App) {
  findVerdictLine(app)!.click()
  await vi.waitFor(() => expect(listEntries().length).toBeGreaterThan(0))
}

async function openFormFromMenu(app: App) {
  await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'I cooked this')
  await vi.waitFor(() => expect(findForm()?.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
}

function typeInto(selector: string, value: string) {
  const field = findForm()!.querySelector<HTMLInputElement>(selector)!
  field.value = value
  field.dispatchEvent(new Event('input', { bubbles: true }))
}

const older: CookLogEntryDetail = { ...entry, id: 'bbbbbbbb-0000-4000-8000-000000000002', cookedOn: '2025-11-20', scale: { numerator: 1, denominator: 1 }, verdicts: [], note: null }

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-23T12:00:00') })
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
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the verdict line of a recipe', () => {
  it('shows each latest verdict and the count, and opens How it went with the cooks newest first', async () => {
    entries = [entry, older]
    detail = { ...soup, cookLog: { ...summary, timesCooked: 2 } }
    const app = await open()

    const line = findVerdictLine(app)!
    expect(readText(line.querySelector('[data-latest-verdict]'))).toContain('Robin refused it')
    expect(readText(line.querySelector('[data-cook-count]'))).toBe('Cooked 2 times')
    expect(app.requests.some((request) => request.url.endsWith('/cook-log'))).toBe(false)
    line.focus()
    await openHistory(app)

    expect(readPanelTitle()).toBe('How it went')
    expect(listEntries().map((row) => readText(row.querySelector('[data-cook-date]')))).toEqual(['1 December', '20 November 2025'])
    expect(readText(listEntries()[0]!)).toContain('Doubled for a party')
    expect(readText(listEntries()[0]!)).toContain('Robin · Too spicy')
    pressInPanel('button[aria-label="Close"]')
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(line))
  })

  it('is absent for a recipe never cooked, which keeps I cooked this in the menu', async () => {
    detail = { ...soup }
    entries = []
    const app = await open()

    expect(findVerdictLine(app)).toBeNull()
    expect(app.root.textContent).not.toContain('Not cooked yet.')
    await openFormFromMenu(app)

    expect(readPanelTitle()).toBe('How was it?')
    expect(readText(findPanel())).toContain(soup.title)
    pressInPanel('[data-cook-log-cancel]')
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  it('stays on the copy on the device, where the panel says the list needs a connection', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    const app = await open()

    expect(readText(findVerdictLine(app)!.querySelector('[data-cook-count]'))).toBe('Cooked once')
    findVerdictLine(app)!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-cook-log-offline]'))).toBe('The list of cooks needs a connection.'))
    expect(findPanel()!.querySelector<HTMLButtonElement>('[data-cook-log-add]')!.disabled).toBe(true)
  })
})

describe('the list of cooks', () => {
  it.each([
    { recipeYield: { amount: makeFraction(6), amountTo: null, unit: 'servings' }, made: '12 servings' },
    { recipeYield: undefined, made: '2×' },
  ])('says what a doubled cook made: $made', async ({ recipeYield, made }) => {
    detail = { ...soup, cookLog: summary, yield: recipeYield } as RecipeDetail
    const app = await open()

    await openHistory(app)

    expect(readText(listEntries()[0]!.querySelector('[data-cook-made]'))).toBe(made)
  })

  it('says the list could not be read and reads it again on Try again', async () => {
    // A recipe of its own: the entries of one already read stay on show when a later read fails.
    const otherId = '22222222-0000-4000-8000-00000000000f'
    let failing = true
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp(
      `/recipes/${otherId}`,
      buildAnswerRoutes({
        [`GET ${base}/recipes/${otherId}`]: () => Response.json({ ...detail, id: otherId }),
        [`GET ${base}/recipes/${otherId}/cook-log`]: () => (failing ? makeProblemResponse(500, 'broken', 'The server broke.') : Response.json(entries)),
      }),
      true,
    )
    mounted.push(app)
    await vi.waitFor(() => expect(findVerdictLine(app)).not.toBeNull())

    findVerdictLine(app)!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('The server broke.'))
    failing = false
    ;[...findPanel()!.querySelectorAll('button')].find((button) => readText(button) === 'Try again')!.click()

    await vi.waitFor(() => expect(listEntries()).toHaveLength(1))
  })

  it('records a cook from the history, shows the history again with it on top and updates the page', async () => {
    let sent: Record<string, unknown> = {}
    const app = await open({
      [`POST ${logPath}`]: async (request) => {
        sent = (await request.json()) as Record<string, unknown>
        const saved: CookLogEntryDetail = { ...older, id: 'bbbbbbbb-0000-4000-8000-000000000003', cookedOn: '2026-12-23', verdicts: [{ eaterId: sam.id, eaterName: 'Sam', verdict: 'Loved' }] }
        entries = [saved, entry]
        detail = { ...soup, cookLog: { ...summary, timesCooked: 2, lastCookedOn: '2026-12-23' } }
        return Response.json(saved, { status: 201 })
      },
    })
    await openHistory(app)

    pressInPanel('[data-cook-log-add]')
    await vi.waitFor(() => expect(findForm()?.querySelectorAll('[data-verdict-eater]')).toHaveLength(2))
    expect(document.body.querySelectorAll('[role="dialog"]')).toHaveLength(1)
    await vi.waitFor(() => expect(findForm()!.contains(document.activeElement)).toBe(true))
    pressVerdict('Sam: Loved')
    await vi.waitFor(() => expect(findVerdict('Sam: Loved').getAttribute('aria-pressed')).toBe('true'))
    pressInPanel('[data-cook-log-save]')

    await vi.waitFor(() => expect(listEntries().map((row) => readText(row.querySelector('[data-cook-date]')))).toEqual(['23 December', '1 December']))
    expect(readPanelTitle()).toBe('How it went')
    await vi.waitFor(() => expect(document.activeElement).toBe(findPanel()!.querySelector('[data-cook-log-add]')))
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-cook-count]'))).toBe('Cooked 2 times'))
    expect(sent).toMatchObject({ scale: { numerator: 1, denominator: 1 }, verdicts: [{ eaterId: sam.id, verdict: 'Loved' }] })
    expect('plannedMeal' in sent).toBe(false)
  })

  it('takes a verdict off when it is pressed again, and sends none', async () => {
    let sent: { verdicts?: unknown[] } = {}
    const app = await open({
      [`POST ${logPath}`]: async (request) => {
        sent = (await request.json()) as { verdicts: unknown[] }
        return Response.json(entry, { status: 201 })
      },
    })
    await openFormFromMenu(app)

    pressVerdict('Sam: Loved')
    await vi.waitFor(() => expect(findForm()!.querySelector('[data-verdict-add-note]')).not.toBeNull())
    pressVerdict('Sam: Loved')
    await vi.waitFor(() => expect(findVerdict('Sam: Loved').getAttribute('aria-pressed')).toBe('false'))
    expect(findForm()!.querySelector('[data-verdict-add-note]')).toBeNull()
    pressInPanel('[data-cook-log-save]')

    await vi.waitFor(() => expect(sent.verdicts).toEqual([]))
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  it('gives a verdict a note field on Add a note', async () => {
    const app = await open()
    await openFormFromMenu(app)

    pressVerdict('Sam: Liked')
    await vi.waitFor(() => expect(findForm()!.querySelector('[data-verdict-add-note]')).not.toBeNull())
    pressInPanel('[data-verdict-add-note]')

    await vi.waitFor(() => expect(document.activeElement?.getAttribute('name')).toBe(`verdict-note-${sam.id}`))
  })

  it('shows the note a verdict already has when the cook is changed, and saves it changed', async () => {
    let sent: { verdicts?: unknown[] } = {}
    const app = await open({
      [`PUT ${logPath}/${entry.id}`]: async (request) => {
        sent = (await request.json()) as { verdicts: unknown[] }
        return Response.json(entry)
      },
    })
    await openHistory(app)

    await chooseFromMenu(findMenuButton(document.body, 'More for the cook on 1 December 2026')!, 'Edit')
    await vi.waitFor(() => expect(findForm()?.querySelector(`input[name="verdict-note-${robin.id}"]`)).not.toBeNull())
    expect(findForm()!.querySelector<HTMLInputElement>(`input[name="verdict-note-${robin.id}"]`)!.value).toBe('Too spicy')
    expect(findVerdict('Robin: Refused').getAttribute('aria-pressed')).toBe('true')
    typeInto(`input[name="verdict-note-${robin.id}"]`, 'Far too spicy')
    pressInPanel('[data-cook-log-save]')

    await vi.waitFor(() => expect(sent.verdicts).toEqual([{ eaterId: robin.id, verdict: 'Refused', note: 'Far too spicy' }]))
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(document.body, 'More for the cook on 1 December 2026')))
  })

  it('cannot be saved before the household is read, so a changed cook keeps its verdicts', async () => {
    let answerEaters = () => {}
    const app = await open({
      [`GET ${base}/eaters`]: () => new Promise<Response>((resolve) => (answerEaters = () => resolve(Response.json([robin, sam])))),
      [`PUT ${logPath}/${entry.id}`]: () => Response.json(entry),
    })
    await openHistory(app)
    await chooseFromMenu(findMenuButton(document.body, 'More for the cook on 1 December 2026')!, 'Edit')
    await vi.waitFor(() => expect(findForm()).not.toBeNull())

    expect(findPanel()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.disabled).toBe(true)
    findForm()!.requestSubmit()
    await vi.waitFor(() => expect(readText(findForm())).toContain('Loading the household'))
    expect(app.requests.some((request) => request.method === 'PUT')).toBe(false)

    answerEaters()
    await vi.waitFor(() => expect(findPanel()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.disabled).toBe(false))
    expect(findVerdict('Robin: Refused').getAttribute('aria-pressed')).toBe('true')
  })

  it('refuses a scale that is no number without asking the server, until it is changed', async () => {
    const app = await open()
    await openFormFromMenu(app)

    typeInto('input[name="cook-scale"]', 'lots')
    pressInPanel('[data-cook-log-save]')
    await vi.waitFor(() => expect(readText(findForm())).toContain('whole number or a fraction'))
    expect(app.requests.some((request) => request.method === 'POST')).toBe(false)

    typeInto('input[name="cook-scale"]', '2')
    await vi.waitFor(() => expect(readText(findForm())).not.toContain('whole number or a fraction'))
  })

  it('keeps Edit and Delete of a cook in a menu named for its date, both off without a connection', async () => {
    const app = await open()
    await openHistory(app)
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-cook-log-offline]')).not.toBeNull())

    await openMenu(findMenuButton(document.body, 'More for the cook on 1 December 2026')!)

    expect(findMenuEntries().map((item) => item.textContent?.trim())).toEqual(['Edit', 'Delete'])
    expect(findEntryNamed('Delete')!.className).toContain('text-error')
    expect(findEntryNamed('Edit')!.getAttribute('data-disabled')).not.toBeNull()
    expect(findEntryNamed('Delete')!.getAttribute('data-disabled')).not.toBeNull()
  })

  async function deleteCook(date: string) {
    await chooseFromMenu(findMenuButton(document.body, `More for the cook on ${date}`)!, 'Delete')
    await vi.waitFor(() => expect(document.body.querySelector('[data-cook-log-confirm-delete]')).not.toBeNull())
    document.body.querySelector<HTMLButtonElement>('[data-cook-log-confirm-delete]')!.click()
  }

  it('deletes a cook after asking and puts focus on the menu of the next', async () => {
    entries = [entry, older]
    detail = { ...soup, cookLog: { ...summary, timesCooked: 2 } }
    const app = await open({
      [`DELETE ${logPath}/${entry.id}`]: () => {
        entries = [older]
        detail = { ...soup, cookLog: { ...summary, timesCooked: 1 } }
        return new Response(null, { status: 204 })
      },
    })
    await openHistory(app)

    await deleteCook('1 December 2026')

    await vi.waitFor(() => expect(listEntries()).toHaveLength(1))
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(document.body, 'More for the cook on 20 November 2025')))
  })

  it('says Not cooked yet and puts focus on I cooked this after the last cook is deleted', async () => {
    const app = await open({
      [`DELETE ${logPath}/${entry.id}`]: () => {
        entries = []
        detail = { ...soup }
        return new Response(null, { status: 204 })
      },
    })
    await openHistory(app)

    await deleteCook('1 December 2026')

    await vi.waitFor(() => expect(readText(findPanel()!.querySelector('[data-cook-log-none]'))).toBe('Not cooked yet.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findPanel()!.querySelector('[data-cook-log-add]')))
  })
})

describe('the recipe list', () => {
  it('shows when a recipe was last cooked, and says so of one never cooked', async () => {
    const item = { id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] }
    const never = { ...item, id: '22222222-0000-4000-8000-000000000009', title: 'Soda bread' }
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp('/recipes', buildAnswerRoutes({ [`GET ${base}/recipes`]: () => Response.json([{ ...item, lastCookedOn: '2000-01-01' }, never]) }), true)
    mounted.push(app)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-recipe-list] li')).toHaveLength(2))

    const marks = app.root.querySelectorAll('[data-recipe-line]')
    expect([...marks].map((mark) => readText(mark))).toEqual(['Cooked on 1 January 2000', 'Never cooked'])
  })
})
