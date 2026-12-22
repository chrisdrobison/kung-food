import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CalendarFeedAddress, CalendarFeedStatus } from '@/api'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const feedPath = `${base}/calendar-feed`
const weekPath = `${base}/week-plans/2026-12-14`
const secret = 'Zm9vYmFyYmF6cXV4Zm9vYmFyYmF6cXV4Zm9vYmFyYmE'
const newSecret = 'bmV3c2VjcmV0bmV3c2VjcmV0bmV3c2VjcmV0bmV3c2U'

type Answer = (request: Request) => Response | Promise<Response>

let feed: CalendarFeedStatus
let sent: string[]
let secrets: string[]

const makeAddressOf = (value: string): CalendarFeedAddress => ({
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
      Response.json({ week: '2026-12-14', eaters: [], meals: [], addedToShoppingAt: null }),
    [`GET ${base}/week-plans/2026-12-07`]: () =>
      Response.json({ week: '2026-12-07', eaters: [], meals: [], addedToShoppingAt: null }),
    [`GET ${feedPath}`]: () => Response.json(feed),
    [`POST ${feedPath}`]: () => {
      sent.push('POST')
      feed = { on: true, turnedOnAt: '2026-12-16T10:00:00Z' }
      return Response.json(makeAddressOf(secrets.shift()!), { status: 201 })
    },
    [`POST ${feedPath}/replacement`]: () => {
      sent.push('POST replacement')
      return Response.json({ ...makeAddressOf(secrets.shift()!), turnedOnAt: feed.turnedOnAt })
    },
    [`DELETE ${feedPath}`]: () => {
      sent.push('DELETE')
      feed = { on: false, turnedOnAt: null }
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/plan', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')).not.toBeNull())
  return app
}

async function openFeed(extra: Record<string, Answer> = {}) {
  const app = await open(extra)
  await chooseFromMenu(findMenuButton(app.root, 'More for the plan')!, 'Calendar feed')
  await vi.waitFor(() => expect(section().getAttribute('data-state')).not.toBe('loading'))
  return app
}

const section = () => document.body.querySelector<HTMLElement>('[data-calendar-feed]')!
const hook = (name: string) => section().querySelector<HTMLElement>(`[data-calendar-${name}]`)
const findDialogs = () => [...document.body.querySelectorAll<HTMLElement>('[role="dialog"]')]
const dialog = () => findDialogs().at(-1) ?? null
const inDialog = (hookName: string) => dialog()!.querySelector<HTMLButtonElement>(`[data-calendar-${hookName}]`)!
const escape = () => document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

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

describe('the calendar feed on the plan page', () => {
  it('opens from the plan menu in a dialog, reads the feed only then and, with the feed off, offers Turn on', async () => {
    const app = await open()
    expect(app.root.querySelector('[data-calendar-feed]')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === feedPath)).toBe(false)

    await chooseFromMenu(findMenuButton(app.root, 'More for the plan')!, 'Calendar feed')
    await vi.waitFor(() => expect(section().getAttribute('data-state')).toBe('off'))

    expect(readText(dialog()!.querySelector('h2, [role="heading"]'))).toBe('Calendar feed')
    expect(app.requests.filter((r) => new URL(r.url).pathname === feedPath)).toHaveLength(1)
    expect(hook('explanation')).toBeNull()
    expect(hook('about')!.getAttribute('aria-label')).toBe('About the calendar feed')
    expect(hook('turn-on')!.textContent).toContain('Turn on')
    expect(hook('address')).toBeNull()
  })

  it('closes with Close, and with Escape', async () => {
    await openFeed()

    clickElement(dialog()!.querySelector('[data-calendar-close]'))
    await vi.waitFor(() => expect(dialog()).toBeNull())

    await chooseFromMenu(findMenuButton(document.body, 'More for the plan')!, 'Calendar feed')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    escape()
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })

  it('turns on, shows the address once in a read-only field with Copy and a webcal Subscribe link, and says so', async () => {
    await openFeed()

    clickElement(hook('turn-on'))
    await vi.waitFor(() => expect(hook('address')).not.toBeNull())

    const field = hook('address') as HTMLInputElement
    expect(field.readOnly).toBe(true)
    expect(field.value).toBe(`${window.location.origin}/api/calendar/${secret}.ics`)
    expect(field.labels?.[0]?.textContent).toContain('Calendar address')
    const subscribe = hook('subscribe') as HTMLAnchorElement
    expect(subscribe.getAttribute('href')).toBe(`webcal://${window.location.host}/api/calendar/${secret}.ics`)
    expect(hook('copy')!.getAttribute('aria-label')).toBe('Copy the calendar address')
    expect(readText(hook('shown-once'))).toContain('shown only now')
    expect(readText(hook('warning'))).toBe('Anyone with the address can read your meal plan, with no sign-in.')
    expect(hook('turn-on')).toBeNull()
    expect(sent).toEqual(['POST'])
  })

  it('copies the address and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    await openFeed()
    clickElement(hook('turn-on'))
    await vi.waitFor(() => expect(hook('copy')).not.toBeNull())

    clickElement(hook('copy'))

    await vi.waitFor(() => expect(readText(hook('announcement'))).toBe('The address was copied.'))
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/api/calendar/${secret}.ics`)
  })

  it('says it could not copy when the browser refuses, and leaves the address to copy by hand', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    await openFeed()
    clickElement(hook('turn-on'))
    await vi.waitFor(() => expect(hook('copy')).not.toBeNull())

    clickElement(hook('copy'))

    await vi.waitFor(() => expect(readText(hook('announcement'))).toContain('could not be copied'))
    expect(hook('address')).not.toBeNull()
  })

  it('shows a feed that is already on with its date and no address, because the address is never given again', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    await openFeed()

    expect(section().getAttribute('data-state')).toBe('on')
    expect(hook('address')).toBeNull()
    expect(hook('subscribe')).toBeNull()
    expect(hook('replace')).not.toBeNull()
    expect(hook('off')).not.toBeNull()
    expect(readText(hook('warning'))).toContain('Anyone with the address can read your meal plan')
  })

  it('asks before making a new address, then shows the new one and drops the old', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    await openFeed()

    clickElement(hook('replace'))
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(2))
    expect(readText(dialog())).toContain('The old address stops working at once')
    expect(sent).toEqual([])
    clickElement(inDialog('replace-cancel'))
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(1))
    expect(readText(dialog())).toContain('Calendar feed')
    expect(sent).toEqual([])

    clickElement(hook('replace'))
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(2))
    secrets = [newSecret]
    clickElement(inDialog('replace-yes'))

    await vi.waitFor(() => expect((hook('address') as HTMLInputElement | null)?.value).toContain(newSecret))
    expect(sent).toEqual(['POST replacement'])
  })

  it('asks before turning off, then is off and offers Turn on again', async () => {
    feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
    await openFeed()

    clickElement(hook('off'))
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(2))
    expect(readText(dialog())).toContain('The address stops working')
    expect(sent).toEqual([])
    escape()
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(1))
    expect(sent).toEqual([])
    clickElement(hook('off'))
    await vi.waitFor(() => expect(findDialogs()).toHaveLength(2))
    clickElement(inDialog('off-yes'))

    await vi.waitFor(() => expect(section().getAttribute('data-state')).toBe('off'))
    expect(sent).toEqual(['DELETE'])
    expect(hook('turn-on')).not.toBeNull()
    expect(hook('address')).toBeNull()
  })

  it('shows what the server refused with, and reads the feed again when it was already on', async () => {
    await openFeed({
      [`POST ${feedPath}`]: () => {
        feed = { on: true, turnedOnAt: '2026-12-11T09:00:00Z' }
        return Response.json(
          { type: 'urn:kungfood:problem:calendar-feed-already-on', title: 'The calendar feed is already on', status: 409, detail: 'The calendar feed is already on. Make a new address to get one.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        )
      },
    })

    clickElement(hook('turn-on'))

    await vi.waitFor(() => expect(section().getAttribute('data-state')).toBe('on'))
    await expectToast('already on')
  })

  it('says the feed could not be read, and tries again', async () => {
    let fail = true
    await openFeed({
      [`GET ${feedPath}`]: () => (fail ? Response.error() : Response.json(feed)),
    })
    expect(section().getAttribute('data-state')).toBe('failed')
    expect(hook('load-failed')).not.toBeNull()

    fail = false
    clickElement(hook('retry'))

    await vi.waitFor(() => expect(section().getAttribute('data-state')).toBe('off'))
  })

  it('says it needs a connection while offline and changes nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await openFeed()

    expect(section().getAttribute('data-state')).toBe('offline')
    expect(readText(hook('offline'))).toBe('The calendar feed needs a connection.')
    expect(hook('turn-on')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === feedPath)).toBe(false)
  })
})
