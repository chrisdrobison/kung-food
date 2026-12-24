import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { closePanel, findPanel, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`

type Answer = (request: Request) => Response | Promise<Response>

let current: typeof household
let sent: unknown[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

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
  mounted = app
  await openPanel(app, 'household')
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = () => findPanel()!.querySelector<HTMLElement>('[data-household]')!
const input = () => section().querySelector<HTMLInputElement>('input[data-household-name-input]')!
const rowName = (app: Mounted) => readText(app.root.querySelector('[data-account-row="household"] [data-row-value]'))

function typeName(app: Mounted, name: string) {
  input().focus()
  app.type(input(), name)
}

const pressKey = (key: string) => input().dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
})
afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the household name, on the account page', () => {
  it('lets an owner rename it, sending the trimmed name once and showing the new one in the row', async () => {
    const app = await open()
    expect(input().value).toBe('Coles')

    typeName(app, '  The Coles  ')
    pressKey('Enter')
    input().blur()

    await vi.waitFor(() => expect(rowName(app)).toBe('The Coles'))
    await app.settle()
    expect(sent).toEqual([{ name: 'The Coles' }])
  })

  it('saves the name when the panel is closed', async () => {
    const app = await open()

    typeName(app, 'The Coles')
    await closePanel()

    await vi.waitFor(() => expect(rowName(app)).toBe('The Coles'))
    expect(sent).toHaveLength(1)
  })

  it('shows a member who is not an owner the name as text', async () => {
    await open('Member')

    expect(readText(section().querySelector('[data-household-name]'))).toBe('Coles')
    expect(section().querySelector('input[data-household-name-input]')).toBeNull()
    expect(section().querySelector('[data-household-offline]')).toBeNull()
  })

  it('does not send an empty or too long name and says why beside the field', async () => {
    const app = await open()

    typeName(app, '   ')
    pressKey('Enter')
    await vi.waitFor(() => expect(readText(section())).toContain('A household needs a name.'))
    typeName(app, 'x'.repeat(101))
    pressKey('Enter')
    await vi.waitFor(() => expect(readText(section())).toContain("A household's name is at most 100 characters."))

    expect(sent).toEqual([])
  })

  it('shows what the server refused beside the field and keeps what was typed', async () => {
    const app = await open('Owner', { [`PUT ${base}`]: () => makeProblemResponse(400, 'household-name-missing', 'A household needs a name.') })

    typeName(app, 'The Coles')
    pressKey('Enter')

    await vi.waitFor(() => expect(readText(section())).toContain('A household needs a name.'))
    expect(input().value).toBe('The Coles')
  })

  it('says what the server refused when the owner is no longer one, and keeps the name', async () => {
    const app = await open('Owner', { [`PUT ${base}`]: () => makeProblemResponse(403, 'owner-only', 'Only an owner of the household may rename it.') })

    typeName(app, 'The Coles')
    pressKey('Enter')

    await expectToast('Only an owner of the household may rename it.')
    expect(rowName(app)).toBe('Coles')
    await vi.waitFor(() => expect(input().value).toBe('Coles'))
  })

  it('cannot be renamed offline, and still shows the name', async () => {
    await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(section().querySelector('[data-household-offline]')).not.toBeNull())

    expect(readText(section().querySelector('[data-household-offline]'))).toBe('Changing the household needs a connection.')
    expect(input().value).toBe('Coles')
    expect(input().disabled).toBe(true)
  })
})

describe('two renames of the household', () => {
  it('sends the second only once the first is answered, also with the panel closed and opened between', async () => {
    const held: (() => void)[] = []
    const app = await open('Owner', {
      [`PUT ${base}`]: async (request) => {
        const body = await request.json()
        sent.push(body)
        return new Promise<Response>((answer) =>
          held.push(() => {
            current = { ...current, name: String(body.name) }
            answer(Response.json(current))
          }),
        )
      },
    })
    typeName(app, 'First')
    await closePanel()
    await openPanel(app, 'household')
    typeName(app, 'Second')
    pressKey('Enter')
    await app.settle()
    expect(sent).toEqual([{ name: 'First' }])

    held[0]!()
    await vi.waitFor(() => expect(held).toHaveLength(2))
    held[1]!()

    await vi.waitFor(() => expect(rowName(app)).toBe('Second'))
    expect(input().value).toBe('Second')
  })
})
