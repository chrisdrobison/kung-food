import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

type Answer = (request: Request) => Response | Promise<Response>
type Role = 'Owner' | 'Member'

const base = `/api/households/${householdId}`
const noticeId = '9a1f0000-0000-4000-8000-000000000001'
let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const preview = (over: Partial<{ members: number; recipes: number; photos: number; bytes: number }> = {}) => ({
  name: 'Rivera Kitchen',
  members: 3,
  recipes: 12,
  photos: 40,
  bytes: 212 * 1024 * 1024,
  ...over,
})

const open = async (role: Role = 'Owner', extra: Record<string, Answer> = {}, previewed = preview()) => {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([{ ...household, name: 'Rivera Kitchen', role }]),
      'GET /api/households/deletion-notices': () => Response.json([]),
      [`GET ${base}/eaters`]: () => Response.json([]),
      [`GET ${base}/deletion`]: () => Response.json(previewed),
      ...extra,
    },
    true,
  )
  apps.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-household-name]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-delete-household]')
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const dialogText = () => dialog()?.textContent?.replace(/\s+/g, ' ').trim()
const press = (label: string) => [...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!
const field = () => dialog()!.querySelector<HTMLInputElement>('input[name="confirm-household-name"]')!
const typeInto = async (value: string) => {
  field().value = value
  field().dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(field().value).toBe(value))
}
const calls = (app: Mounted, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const opened = async (app: Mounted) => {
  section(app)!.querySelector<HTMLButtonElement>('[data-delete-household-open]')!.click()
  await vi.waitFor(() => expect(dialogText()).toContain('are deleted for everyone'))
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
  vi.unstubAllGlobals()
})

describe('deleting the household from the account page', () => {
  it('is a section for an owner, between Your data and Delete your account, with a sentence and the button', async () => {
    const app = await open()

    const titles = [...app.root.querySelectorAll('main h2')].map((h) => h.textContent)
    expect(titles.slice(-3)).toEqual(['Your data', 'Delete this household', 'Delete your account'])
    expect(section(app)!.textContent).toContain('It goes for every member.')
    expect(section(app)!.querySelector('button')!.textContent).toContain('Delete household')
  })

  it('is not shown to a member who is not an owner', async () => {
    const app = await open('Member')

    expect(section(app)).toBeNull()
    expect(app.root.textContent).not.toContain('Delete this household')
  })

  it('names the household, counts what goes, offers the export first and asks for the name', async () => {
    const app = await open()

    await opened(app)

    expect(dialogText()).toContain('Delete Rivera Kitchen?')
    expect(dialogText()).toContain('3 members, 12 recipes, 40 photos and 212 MB of files are deleted for everyone. This cannot be undone.')
    expect(dialogText()).toContain('Download everything first to keep a copy.')
    const download = [...dialog()!.querySelectorAll('a')].find((a) => a.textContent?.includes('Download everything'))!
    expect(download.getAttribute('href')).toBe(`${base}/export`)
    expect(dialogText()).toContain('Type Rivera Kitchen to confirm')
  })

  it('uses the singular for one of each and 0 MB for nothing stored', async () => {
    const app = await open('Owner', {}, preview({ members: 1, recipes: 1, photos: 1, bytes: 0 }))

    await opened(app)

    expect(dialogText()).toContain('1 member, 1 recipe, 1 photo and 0 MB of files are deleted for everyone.')
  })

  it('enables Delete household only for the exact name, then deletes, closes and reads the households again', async () => {
    let gone = false
    const app = await open('Owner', {
      [`POST ${base}/deletion`]: () => ((gone = true), new Response(null, { status: 202 })),
      'GET /api/households': () => Response.json(gone ? [{ ...household, id: 'b0000000-0000-4000-8000-00000000000b', name: 'Other', role: 'Owner' }] : [{ ...household, name: 'Rivera Kitchen', role: 'Owner' }]),
    })
    await opened(app)

    expect(press('Delete household').disabled).toBe(true)
    await typeInto('rivera kitchen')
    expect(press('Delete household').disabled).toBe(true)
    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    const reads = calls(app, 'GET', '/api/households').length
    press('Delete household').click()

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(await calls(app, 'POST', `${base}/deletion`)[0]!.json()).toEqual({ name: 'Rivera Kitchen' })
    await vi.waitFor(() => expect(calls(app, 'GET', '/api/households').length).toBeGreaterThan(reads))
    await vi.waitFor(() => expect(app.root.querySelector('[data-household-name]')?.textContent).toBe('Other'))
  })

  it('shows what the server refuses with and stays', async () => {
    const app = await open('Owner', { [`POST ${base}/deletion`]: () => problem(400, 'household-name-mismatch', "That is not the household's name.") })
    await opened(app)

    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    press('Delete household').click()

    await expectToast("That is not the household's name.")
    expect(dialog()).not.toBeNull()
  })

  it('asks to sign in again when the sign-in is old, and deletes by itself after a passkey', async () => {
    let asked = 0
    const app = await open('Owner', {
      [`POST ${base}/deletion`]: () => (++asked === 1 ? problem(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 202 })),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => Response.json(cook),
    })
    await opened(app)

    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    press('Delete household').click()
    await vi.waitFor(() => expect(dialogText()).toContain('Sign in again'))
    press('Use a passkey').click()

    await vi.waitFor(() => expect(asked).toBe(2))
    await vi.waitFor(() => expect(dialog()).toBeNull())
  })
})

describe('the notice that an owner deleted a household', () => {
  const notices = (list: unknown[]) => ({ 'GET /api/households/deletion-notices': () => Response.json(list) })
  const alerts = (app: Mounted) => [...app.root.querySelectorAll('[data-household-deletion-notice]')]

  it('shows each notice with a Dismiss button in the shell, and removes it once dismissed', async () => {
    let dismissed = false
    const app = await open('Member', {
      ...notices([{ id: noticeId, householdName: 'Rivera Kitchen', deletedBy: 'Ana', deletedAt: '2026-12-20T12:00:00Z' }]),
      [`DELETE /api/households/deletion-notices/${noticeId}`]: () => ((dismissed = true), new Response(null, { status: 204 })),
    })

    await vi.waitFor(() => expect(alerts(app)).toHaveLength(1))
    expect(alerts(app)[0]!.textContent).toContain('Rivera Kitchen was deleted by Ana.')
    ;[...alerts(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Dismiss')!.click()

    await vi.waitFor(() => expect(alerts(app)).toHaveLength(0))
    expect(dismissed).toBe(true)
  })

  it('shows nothing when there are none', async () => {
    const app = await open('Member')

    expect(alerts(app)).toHaveLength(0)
    expect(app.requests.some((r) => new URL(r.url).pathname === '/api/households/deletion-notices')).toBe(true)
  })
})
