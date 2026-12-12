import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CalendarFeedAddress, CalendarFeedStatus } from '@/api'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const feedPath = `${base}/calendar-feed`
const weekPath = `${base}/week-plans/2026-12-14`
const secret = 'Zm9vYmFyYmF6cXV4Zm9vYmFyYmF6cXV4Zm9vYmFyYmE'
const newSecret = 'bmV3c2VjcmV0bmV3c2VjcmV0bmV3c2VjcmV0bmV3c2U'

type Answer = (request: Request) => Response | Promise<Response>

let feed: CalendarFeedStatus
let sent: string[]
let secrets: string[]

const addressOf = (value: string): CalendarFeedAddress => ({
  secret: value,
  path: `/api/calendar/${value}.ics`,
  turnedOnAt: '2026-12-16T10:00:00Z',
})

async function open(extra: Record<string, Answer> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/recipes`]: () => Response.json([]),
    [`GET ${weekPath}`]: () =>
      Response.json({ week: '2026-12-14', eaters: [], meals: [], addedToShoppingAt: null, householdAvoidsFoods: false }),
    [`GET ${base}/week-plans/2026-12-07`]: () =>
      Response.json({ week: '2026-12-07', eaters: [], meals: [], addedToShoppingAt: null, householdAvoidsFoods: false }),
    [`GET ${feedPath}`]: () => Response.json(feed),
    [`POST ${feedPath}`]: () => {
      sent.push('POST')
      feed = { on: true, turnedOnAt: '2026-12-16T10:00:00Z' }
      return Response.json(addressOf(secrets.shift()!), { status: 201 })
    },
    [`POST ${feedPath}/replacement`]: () => {
      sent.push('POST replacement')
      return Response.json({ ...addressOf(secrets.shift()!), turnedOnAt: feed.turnedOnAt })
    },
    [`DELETE ${feedPath}`]: () => {
      sent.push('DELETE')
      feed = { on: false, turnedOnAt: null }
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/plan', answers, true)
  await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-calendar-feed]')!
const hook = (app: Mounted, name: string) => section(app).querySelector<HTMLElement>(`[data-calendar-${name}]`)
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (hookName: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-calendar-${hookName}]`)!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  feed = { on: false, turnedOnAt: null }
  sent = []
  secrets = [secret, newSecret]
  localStorage.clear()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the calendar feed section on the plan page', () => {
  it('sits below the week and, with the feed off, explains it and offers Turn on', async () => {
    const app = await open()

    expect(section(app).getAttribute('data-state')).toBe('off')
    expect(section(app).querySelector('h2')!.textContent).toBe('Calendar feed')
    expect(text(hook(app, 'explanation'))).toBe('See your planned meals in a calendar app.')
    expect(hook(app, 'about')!.getAttribute('aria-label')).toBe('About the calendar feed')
    expect(hook(app, 'turn-on')!.textContent).toContain('Turn on')
    expect(hook(app, 'address')).toBeNull()
    expect(app.root.querySelector('[data-plan-week]')!.compareDocumentPosition(section(app)) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('turns on, shows the address once in a read-only field with Copy and a webcal Subscribe link, and says so', async () => {
    const app = await open()

    click(hook(app, 'turn-on'))
    await vi.waitFor(() => expect(hook(app, 'address')).not.toBeNull())

    const field = hook(app, 'address') as HTMLInputElement
    expect(field.readOnly).toBe(true)
    expect(field.value).toBe(`${window.location.origin}/api/calendar/${secret}.ics`)
    expect(field.labels?.[0]?.textContent).toContain('Calendar address')
    const subscribe = hook(app, 'subscribe') as HTMLAnchorElement
    expect(subscribe.getAttribute('href')).toBe(`webcal://${window.location.host}/api/calendar/${secret}.ics`)
    expect(hook(app, 'copy')!.getAttribute('aria-label')).toBe('Copy the calendar address')
    expect(text(hook(app, 'shown-once'))).toContain('shown only now')
    expect(text(hook(app, 'since'))).toBe('On since 16 December 2026')
    expect(text(hook(app, 'warning'))).toBe('Anyone with the address can read your meal plan, with no sign-in.')
    expect(hook(app, 'turn-on')).toBeNull()
    expect(sent).toEqual(['POST'])
  })

  it('copies the address and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    const app = await open()
    click(hook(app, 'turn-on'))
    await vi.waitFor(() => expect(hook(app, 'copy')).not.toBeNull())

    click(hook(app, 'copy'))

    await vi.waitFor(() => expect(text(hook(app, 'announcement'))).toBe('The address was copied.'))
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/api/calendar/${secret}.ics`)
  })

  it('says it could not copy when the browser refuses, and leaves the address to copy by hand', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await open()
    click(hook(app, 'turn-on'))
    await vi.waitFor(() => expect(hook(app, 'copy')).not.toBeNull())

    click(hook(app, 'copy'))

    await vi.waitFor(() => expect(text(hook(app, 'announcement'))).toContain('could not be copied'))
    expect(hook(app, 'address')).not.toBeNull()
  })

  it('shows a feed that is already on with its date and no address, because the address is never given again', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    const app = await open()

    expect(section(app).getAttribute('data-state')).toBe('on')
    expect(text(hook(app, 'since'))).toBe('On since 11 December 2026')
    expect(hook(app, 'address')).toBeNull()
    expect(hook(app, 'subscribe')).toBeNull()
    expect(hook(app, 'replace')).not.toBeNull()
    expect(hook(app, 'off')).not.toBeNull()
    expect(text(hook(app, 'warning'))).toContain('Anyone with the address can read your meal plan')
  })

  it('asks before making a new address, then shows the new one and drops the old', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    const app = await open()

    click(hook(app, 'replace'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog())).toContain('The old address stops working at once')
    expect(sent).toEqual([])
    click(inDialog('replace-cancel'))
    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(sent).toEqual([])

    click(hook(app, 'replace'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    secrets = [newSecret]
    click(inDialog('replace-yes'))

    await vi.waitFor(() => expect((hook(app, 'address') as HTMLInputElement | null)?.value).toContain(newSecret))
    expect(sent).toEqual(['POST replacement'])
    expect(text(hook(app, 'since'))).toBe('On since 11 December 2026')
  })

  it('asks before turning off, then is off and offers Turn on again', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    const app = await open()

    click(hook(app, 'off'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog())).toContain('The address stops working')
    expect(sent).toEqual([])
    click(inDialog('off-yes'))

    await vi.waitFor(() => expect(section(app).getAttribute('data-state')).toBe('off'))
    expect(sent).toEqual(['DELETE'])
    expect(hook(app, 'turn-on')).not.toBeNull()
    expect(hook(app, 'address')).toBeNull()
  })

  it('shows what the server refused with, and reads the feed again when it was already on', async () => {
    const app = await open({
      [`POST ${feedPath}`]: () => {
        feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
        return Response.json(
          { type: 'urn:kungfood:problem:calendar-feed-already-on', title: 'The calendar feed is already on', status: 409, detail: 'The calendar feed is already on. Make a new address to get one.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        )
      },
    })

    click(hook(app, 'turn-on'))

    await vi.waitFor(() => expect(section(app).getAttribute('data-state')).toBe('on'))
    expect(text(hook(app, 'problem'))).toContain('already on')
  })

  it('says the feed could not be read, and tries again', async () => {
    let fail = true
    const app = await open({
      [`GET ${feedPath}`]: () => (fail ? Response.error() : Response.json(feed)),
    })
    expect(section(app).getAttribute('data-state')).toBe('failed')
    expect(hook(app, 'load-failed')).not.toBeNull()

    fail = false
    click(hook(app, 'retry'))

    await vi.waitFor(() => expect(section(app).getAttribute('data-state')).toBe('off'))
  })

  it('says it needs a connection while offline and changes nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    expect(section(app).getAttribute('data-state')).toBe('offline')
    expect(text(hook(app, 'offline'))).toBe('The calendar feed needs a connection.')
    expect(hook(app, 'turn-on')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === feedPath)).toBe(false)
  })
})
