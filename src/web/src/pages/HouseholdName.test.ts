import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`

type Answer = (request: Request) => Response | Promise<Response>

let current: typeof household
let sent: unknown[]
let browser: ReturnType<typeof stubPasskeyBrowser>

async function open(role: 'Owner' | 'Member' = 'Owner', extra: Record<string, Answer> = {}) {
  current = { ...household, name: 'Coles', role }
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([current]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`PUT ${base}`]: async (request) => {
      const body = await request.json()
      sent.push(body)
      current = { ...current, name: String(body.name).trim() }
      return Response.json(current)
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-household-name]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-household]')!
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const input = (app: Mounted) => app.root.querySelector<HTMLInputElement>('input[data-household-name-input]')!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()

async function rename(app: Mounted, name: string) {
  click(section(app).querySelector('[data-household-rename]'))
  await vi.waitFor(() => expect(input(app)).not.toBeNull())
  app.type(input(app), name)
  click(section(app).querySelector('[data-household-save]'))
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the household name, on the account page', () => {
  it('lets an owner rename it, sending the trimmed name and showing the new one', async () => {
    const app = await open()
    expect(text(section(app).querySelector('[data-household-name]'))).toBe('Coles')

    await rename(app, '  The Coles  ')
    await vi.waitFor(() => expect(text(section(app).querySelector('[data-household-name]'))).toBe('The Coles'))

    expect(sent).toEqual([{ name: 'The Coles' }])
    expect(section(app).querySelector('[data-household-name-input]')).toBeNull()
    app.stop()
  })

  it('opens the rename from an icon button named for the household, with Save and Cancel only while it is open', async () => {
    const app = await open()
    const rename = section(app).querySelector<HTMLButtonElement>('[data-household-rename]')!

    expect(rename.getAttribute('aria-label')).toBe('Rename the household')
    expect(rename.textContent?.trim()).toBe('')
    expect(section(app).querySelector('[data-household-save]')).toBeNull()
    click(rename)
    await vi.waitFor(() => expect(section(app).querySelector('[data-household-save]')).not.toBeNull())
    expect(section(app).querySelector('[data-household-cancel]')).not.toBeNull()
    expect(text(section(app))).not.toContain('Up to 100 characters')
    click(section(app).querySelector('[data-household-cancel]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-household-save]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(section(app).querySelector('[data-household-rename]')))
    app.stop()
  })

  it('shows a member who is not an owner the name and no way to change it', async () => {
    const app = await open('Member')

    expect(text(section(app).querySelector('[data-household-name]'))).toBe('Coles')
    expect(section(app).querySelector('[data-household-rename]')).toBeNull()
    expect(section(app).querySelector('[data-household-offline]')).toBeNull()
    app.stop()
  })

  it('does not send an empty or too long name and says why beside the field', async () => {
    const app = await open()

    await rename(app, '   ')
    await vi.waitFor(() => expect(text(section(app))).toContain('A household needs a name.'))
    app.type(input(app), 'x'.repeat(101))
    click(section(app).querySelector('[data-household-save]'))
    await vi.waitFor(() => expect(text(section(app))).toContain("A household's name is at most 100 characters."))

    expect(sent).toEqual([])
    app.stop()
  })

  it('shows what the server refused beside the field and keeps what was typed', async () => {
    const app = await open('Owner', { [`PUT ${base}`]: () => problem(400, 'household-name-missing', 'A household needs a name.') })

    await rename(app, 'The Coles')
    await vi.waitFor(() => expect(text(section(app))).toContain('A household needs a name.'))

    expect(input(app).value).toBe('The Coles')
    app.stop()
  })

  it('says what the server refused when the owner is no longer one, and keeps the name', async () => {
    const app = await open('Owner', { [`PUT ${base}`]: () => problem(403, 'owner-only', 'Only an owner of the household may rename it.') })

    await rename(app, 'The Coles')
    await vi.waitFor(() => expect(section(app).querySelector('[data-household-problem]')).not.toBeNull())

    expect(text(section(app).querySelector('[data-household-problem]'))).toContain('Only an owner of the household may rename it.')
    app.stop()
  })

  it('cannot be renamed offline, and still shows the name', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(section(app).querySelector('[data-household-offline]')).not.toBeNull())

    expect(text(section(app).querySelector('[data-household-offline]'))).toBe('Changing the household needs a connection.')
    expect(text(section(app).querySelector('[data-household-name]'))).toBe('Coles')
    expect(section(app).querySelector<HTMLButtonElement>('[data-household-rename]')!.disabled).toBe(true)
    app.stop()
  })
})
