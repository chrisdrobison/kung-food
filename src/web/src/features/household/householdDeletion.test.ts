import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readDialogText } from '@/test/queries'

type Answer = (request: Request) => Response | Promise<Response>
type Role = 'Owner' | 'Member'

const base = `/api/households/${householdId}`
const noticeId = '9a1f0000-0000-4000-8000-000000000001'
let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const makePreview = (over: Partial<{ members: number; recipes: number; photos: number; bytes: number }> = {}) => ({
  name: 'Rivera Kitchen',
  members: 3,
  recipes: 12,
  photos: 40,
  bytes: 212 * 1024 * 1024,
  ...over,
})

const open = async (role: Role = 'Owner', extra: Record<string, Answer> = {}, previewed = makePreview()) => {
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
const press = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!
const field = () => findDialog()!.querySelector<HTMLInputElement>('input[name="confirm-household-name"]')!
const typeInto = async (value: string) => {
  field().value = value
  field().dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(field().value).toBe(value))
}
const calls = (app: Mounted, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const openPage = async (app: Mounted) => {
  section(app)!.querySelector<HTMLButtonElement>('[data-delete-household-open]')!.click()
  await vi.waitFor(() => expect(readDialogText()).toContain('are deleted for everyone'))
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

    await openPage(app)

    expect(readDialogText()).toContain('Delete Rivera Kitchen?')
    expect(readDialogText()).toContain('3 members, 12 recipes, 40 photos and 212 MB of files are deleted for everyone. This cannot be undone.')
    expect(readDialogText()).toContain('Download everything first to keep a copy.')
    const download = [...findDialog()!.querySelectorAll('a')].find((a) => a.textContent?.includes('Download everything'))!
    expect(download.getAttribute('href')).toBe(`${base}/export`)
    expect(readDialogText()).toContain('Type Rivera Kitchen to confirm')
  })

  it('uses the singular for one of each and 0 MB for nothing stored', async () => {
    const app = await open('Owner', {}, makePreview({ members: 1, recipes: 1, photos: 1, bytes: 0 }))

    await openPage(app)

    expect(readDialogText()).toContain('1 member, 1 recipe, 1 photo and 0 MB of files are deleted for everyone.')
  })

  it('enables Delete household only for the exact name, then deletes, closes and reads the households again', async () => {
    let gone = false
    const app = await open('Owner', {
      [`POST ${base}/deletion`]: () => ((gone = true), new Response(null, { status: 202 })),
      'GET /api/households': () => Response.json(gone ? [{ ...household, id: 'b0000000-0000-4000-8000-00000000000b', name: 'Other', role: 'Owner' }] : [{ ...household, name: 'Rivera Kitchen', role: 'Owner' }]),
    })
    await openPage(app)

    expect(press('Delete household').disabled).toBe(true)
    await typeInto('rivera kitchen')
    expect(press('Delete household').disabled).toBe(true)
    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    const reads = calls(app, 'GET', '/api/households').length
    press('Delete household').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(await calls(app, 'POST', `${base}/deletion`)[0]!.json()).toEqual({ name: 'Rivera Kitchen' })
    await vi.waitFor(() => expect(calls(app, 'GET', '/api/households').length).toBeGreaterThan(reads))
    await vi.waitFor(() => expect(app.root.querySelector('[data-household-name]')?.textContent).toBe('Other'))
  })

  it('shows what the server refuses with and stays', async () => {
    const app = await open('Owner', { [`POST ${base}/deletion`]: () => makeProblemResponse(400, 'household-name-mismatch', "That is not the household's name.") })
    await openPage(app)

    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    press('Delete household').click()

    await expectToast("That is not the household's name.")
    expect(findDialog()).not.toBeNull()
  })

  it('asks to sign in again when the sign-in is old, and deletes by itself after a passkey', async () => {
    let asked = 0
    const app = await open('Owner', {
      [`POST ${base}/deletion`]: () => (++asked === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 202 })),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => Response.json(cook),
    })
    await openPage(app)

    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    press('Delete household').click()
    await vi.waitFor(() => expect(readDialogText()).toContain('Sign in again'))
    press('Use a passkey').click()

    await vi.waitFor(() => expect(asked).toBe(2))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })
})

describe('the notice that an owner deleted a household', () => {
  const notices = (list: unknown[]) => ({ 'GET /api/households/deletion-notices': () => Response.json(list) })
  const findAllAlerts = (app: Mounted) => [...app.root.querySelectorAll('[data-household-deletion-notice]')]

  it('shows each notice with a Dismiss button in the shell, and removes it once dismissed', async () => {
    let dismissed = false
    const app = await open('Member', {
      ...notices([{ id: noticeId, householdName: 'Rivera Kitchen', deletedBy: 'Ana', deletedAt: '2026-12-20T12:00:00Z' }]),
      [`DELETE /api/households/deletion-notices/${noticeId}`]: () => ((dismissed = true), new Response(null, { status: 204 })),
    })

    await vi.waitFor(() => expect(findAllAlerts(app)).toHaveLength(1))
    expect(findAllAlerts(app)[0]!.textContent).toContain('Rivera Kitchen was deleted by Ana.')
    ;[...findAllAlerts(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Dismiss')!.click()

    await vi.waitFor(() => expect(findAllAlerts(app)).toHaveLength(0))
    expect(dismissed).toBe(true)
  })

  it('shows nothing when there are none', async () => {
    const app = await open('Member')

    expect(findAllAlerts(app)).toHaveLength(0)
    expect(app.requests.some((r) => new URL(r.url).pathname === '/api/households/deletion-notices')).toBe(true)
  })
})

describe('an owner who leaves while the household is being deleted', () => {
  async function leaveWhileDeleting(answer: () => Response) {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open('Owner', { [`POST ${base}/deletion`]: async () => (await passed, answer()) })
    await openPage(app)
    await typeInto('Rivera Kitchen')
    await vi.waitFor(() => expect(press('Delete household').disabled).toBe(false))
    press('Delete household').click()
    await app.settle()
    const held = press('Cancel').disabled
    await app.router.push('/about')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    return { app, held, release }
  }

  it('holds Cancel while it runs, and still reads the households again', async () => {
    const { app, held, release } = await leaveWhileDeleting(() => new Response(null, { status: 202 }))
    expect(held).toBe(true)
    const reads = calls(app, 'GET', '/api/households').length

    release()

    await vi.waitFor(() => expect(calls(app, 'GET', '/api/households').length).toBeGreaterThan(reads))
  })

  it('names the household when it is refused', async () => {
    const { release } = await leaveWhileDeleting(() => makeProblemResponse(409, 'x', 'Not now.'))

    release()

    await expectToast('Rivera Kitchen: Not now.')
  })
})
