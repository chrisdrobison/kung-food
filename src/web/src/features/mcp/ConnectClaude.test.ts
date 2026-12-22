import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccessTokenDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const tokensPath = `${base}/access-tokens`
const secret = 'kf_Zm9vYmFyYmF6cXV4Zm9vYmFyYmF6cXV4Zm9vYmFyYmE'
const first = '7d6b0b1e-0000-4000-8000-000000000001'
const made = '7d6b0b1e-0000-4000-8000-000000000009'

type Answer = (request: Request) => Response | Promise<Response>

let tokens: AccessTokenDetail[]
let sent: string[]
let lifetimes: (string | undefined)[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void } | null = null

async function open(extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`GET ${tokensPath}`]: () => Response.json(tokens),
    [`POST ${tokensPath}`]: async (request) => {
      const body = await request.json()
      sent.push(`POST ${body.name} [${(body.permissions ?? []).join(',')}]`)
      lifetimes.push(body.lifetime)
      const row = { id: made, name: String(body.name), createdAt: '2026-12-16T10:00:00Z', permissions: body.permissions ?? [] }
      tokens = [...tokens, row]
      return Response.json({ ...row, secret }, { status: 201 })
    },
    [`DELETE ${tokensPath}/${first}`]: () => {
      sent.push('DELETE first')
      tokens = tokens.filter((t) => t.id !== first)
      return new Response(null, { status: 204 })
    },
    [`DELETE ${tokensPath}/${made}`]: () => {
      sent.push('DELETE made')
      tokens = tokens.filter((t) => t.id !== made)
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  mounted = app
  await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-mcp]')!
const findHook = (app: Mounted, name: string) =>
  section(app).querySelector<HTMLElement>(`[data-mcp-${name}]`) ?? document.body.querySelector<HTMLElement>(`[data-mcp-${name}]`)
const inDialog = (name: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-mcp-${name}]`)!
const findBox = (app: Mounted, which: 'shopping' | 'plan' | 'recipes' | 'cook-log') =>
  findHook(app, `permission-${which}`)!.closest('[data-slot="item"]')!.querySelector<HTMLElement>('[role="checkbox"]')!
const readPermissionDescription = (app: Mounted, which: 'shopping' | 'plan' | 'recipes' | 'cook-log') =>
  readText(findHook(app, `permission-${which}`)!.closest('[data-slot="item"]')!.querySelector('[data-slot="description"]'))
const about = () => document.body.querySelector<HTMLElement>('[data-info-content]')
const lifetime = (app: Mounted) => findHook(app, 'lifetime')!.querySelector<HTMLSelectElement>('select')!
const readOnlyBox = (app: Mounted) => findHook(app, 'permission')!.querySelector<HTMLElement>('[role="checkbox"]')!
const tick = (app: Mounted, which: 'shopping' | 'plan' | 'recipes' | 'cook-log') => clickElement(findHook(app, `permission-${which}`))

async function openMaker(app: Mounted) {
  if (findDialog()) return
  findHook(app, 'make-open')!.focus()
  clickElement(findHook(app, 'make-open'))
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

const revoke = (app: Mounted, name: string) => chooseFromMenu(findMenuButton(section(app), `More for ${name}`)!, 'Revoke')

async function makeOne(app: Mounted, name = 'Claude Code on my laptop') {
  await openMaker(app)
  const field = findHook(app, 'name') as HTMLInputElement
  field.value = name
  field.dispatchEvent(new Event('input', { bubbles: true }))
  clickElement(findHook(app, 'make-button'))
  await vi.waitFor(() => expect(section(app).querySelector('[data-mcp-token]')).not.toBeNull())
  await vi.waitFor(() => expect(findDialog()).toBeNull())
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  tokens = [{ id: first, name: 'Old laptop', createdAt: '2026-12-01T09:00:00Z', lastUsedAt: '2026-12-10T09:00:00Z', permissions: [] }]
  sent = []
  lifetimes = []
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  browser.restore()
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the Connect Claude section on the account page', () => {
  it('lists each token by name with when it was last used, or that it was never used, and never a secret', async () => {
    tokens = [...tokens, { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', lastUsedAt: null, permissions: ['ChangeShoppingList'] }]
    const app = await open()

    const rows = [...section(app).querySelectorAll('[data-mcp-token-row]')]
    expect(section(app).querySelector('h2')!.textContent).toBe('Connect Claude')
    expect(rows.map((r) => readText(r.querySelector('[data-mcp-token-name]')))).toEqual(['Old laptop', 'Phone'])
    expect(rows[0]!.querySelector('[data-mcp-token-made]')).toBeNull()
    expect(readText(rows[0]!.querySelector('[data-mcp-token-used]'))).toBe('Last used 10 December 2026')
    expect(readText(rows[1]!.querySelector('[data-mcp-token-used]'))).toBe('Never used')
    expect(findHook(app, 'token')).toBeNull()
  })

  it('says in one sentence that whoever holds a token can do what it allows and to revoke one that leaks', async () => {
    const app = await open()

    expect(readText(findHook(app, 'warning'))).toBe('Whoever holds a token can do what it allows, so revoke one that leaks.')
  })

  it('keeps the longer account behind an info button: what each permission allows, that Claude asks first but the token can act, and that it cannot be changed', async () => {
    const app = await open()
    expect(readText(section(app))).not.toContain('the token itself')

    clickElement(findHook(app, 'about'))
    await vi.waitFor(() => expect(about()).not.toBeNull())

    expect(findHook(app, 'about')!.getAttribute('aria-label')).toBe('About access tokens')
    expect([...about()!.querySelectorAll('[data-mcp-about-permissions] li')].map((li) => readText(li)!.split(':')[0])).toEqual([
      'Read only',
      'Change the shopping list',
      'Change the meal plan',
      'Add and change recipes',
      'Log what you cook',
    ])
    expect(readText(about())).toContain('it cannot change or delete an entry')
    expect(readText(about())).toContain('it cannot delete a recipe')
    expect(readText(about())).toContain('every token can read this household’s recipes, meal plan and shopping list')
    expect(readText(about())).toContain('add items, check them off and remove them')
    expect(readText(about())).toContain('before it removes anything, but the token itself can remove')
    expect(readText(about())).toContain('it cannot move or remove them')
    expect(readText(about())).toContain('cannot be changed afterwards')
    app.unmount()
  })

  it('offers a named group of what a token may do: read only always on, then four choices all off', async () => {
    const app = await open()
    await openMaker(app)

    const group = findHook(app, 'permission')!
    expect(group.getAttribute('aria-label')).toBe('What the token may do')
    expect(readText(findHook(app, 'permission-shopping'))).toBe('Change the shopping list')
    expect(readText(findHook(app, 'permission-plan'))).toBe('Change the meal plan')
    expect(readText(findHook(app, 'permission-recipes'))).toBe('Add and change recipes')
    expect(readText(findHook(app, 'permission-cook-log'))).toBe('Log what you cook')
    expect(findBox(app, 'recipes').getAttribute('aria-checked')).toBe('false')
    expect(findBox(app, 'cook-log').getAttribute('aria-checked')).toBe('false')
    expect(readOnlyBox(app).getAttribute('aria-checked')).toBe('true')
    expect(readOnlyBox(app).hasAttribute('disabled')).toBe(true)
    expect(findBox(app, 'shopping').getAttribute('aria-checked')).toBe('false')
    expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('false')
    expect(readPermissionDescription(app, 'shopping')).toBe('Add, check off and remove items')
    expect(readPermissionDescription(app, 'plan')).toBe('Add meals, not move or remove them')
    expect(readText(readOnlyBox(app).closest('[data-slot="item"]'))).toContain('Recipes, meal plan and shopping list')
  })

  it('sends the choice to change the shopping list, and no text grows when it is ticked', async () => {
    const app = await open()
    await openMaker(app)
    const before = readText(findDialog())

    tick(app, 'shopping')
    await vi.waitFor(() => expect(findBox(app, 'shopping').getAttribute('aria-checked')).toBe('true'))
    expect(readText(findDialog())).toBe(before)
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeShoppingList]'])
  })

  it('sends the choice to change the meal plan', async () => {
    const app = await open()
    await openMaker(app)

    tick(app, 'plan')
    await vi.waitFor(() => expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('true'))
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeWeekPlan]'])
  })

  it('sends both permissions when both are ticked, and each can be unticked again', async () => {
    const app = await open()
    await openMaker(app)

    tick(app, 'plan')
    await vi.waitFor(() => expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('true'))
    tick(app, 'shopping')
    await vi.waitFor(() => expect(findBox(app, 'shopping').getAttribute('aria-checked')).toBe('true'))
    tick(app, 'plan')
    await vi.waitFor(() => expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('false'))
    tick(app, 'plan')
    await vi.waitFor(() => expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('true'))
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeShoppingList,ChangeWeekPlan]'])
  })

  it('says beside the box, in a few words, what a recipes token can do, and sends the choice', async () => {
    const app = await open()
    await openMaker(app)

    tick(app, 'recipes')
    await vi.waitFor(() => expect(findBox(app, 'recipes').getAttribute('aria-checked')).toBe('true'))
    expect(readPermissionDescription(app, 'recipes')).toBe('Save recipes, not delete them')
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeRecipes]'])
  })

  it('says beside the box what a cook log token can do, and sends the choice', async () => {
    const app = await open()
    await openMaker(app)

    tick(app, 'cook-log')
    await vi.waitFor(() => expect(findBox(app, 'cook-log').getAttribute('aria-checked')).toBe('true'))
    expect(readPermissionDescription(app, 'cook-log')).toBe('Add cook log entries, not change them')
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeCookLog]'])
  })

  it('sends all four when all are ticked', async () => {
    const app = await open()
    await openMaker(app)

    for (const which of ['shopping', 'plan', 'recipes', 'cook-log'] as const) {
      tick(app, which)
      await vi.waitFor(() => expect(findBox(app, which).getAttribute('aria-checked')).toBe('true'))
    }
    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeShoppingList,ChangeWeekPlan,ChangeRecipes,ChangeCookLog]'])
  })

  it('shows each token\'s permissions in words in the list', async () => {
    tokens = [
      ...tokens,
      { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', lastUsedAt: null, permissions: ['ChangeShoppingList'] },
      { id: '7d6b0b1e-0000-4000-8000-000000000003', name: 'Planner', createdAt: '2026-12-15T09:00:00Z', permissions: ['ChangeWeekPlan'] },
      { id: '7d6b0b1e-0000-4000-8000-000000000004', name: 'Both', createdAt: '2026-12-15T09:00:00Z', permissions: ['ChangeShoppingList', 'ChangeWeekPlan'] },
      { id: '7d6b0b1e-0000-4000-8000-000000000005', name: 'Writer', createdAt: '2026-12-15T09:00:00Z', permissions: ['ChangeRecipes'] },
      { id: '7d6b0b1e-0000-4000-8000-000000000006', name: 'Everything', createdAt: '2026-12-15T09:00:00Z', permissions: ['ChangeShoppingList', 'ChangeWeekPlan', 'ChangeRecipes'] },
      { id: '7d6b0b1e-0000-4000-8000-000000000007', name: 'Cook', createdAt: '2026-12-15T09:00:00Z', permissions: ['ChangeCookLog'] },
    ]
    const app = await open()

    const rows = [...section(app).querySelectorAll('[data-mcp-token-row]')]
    expect(rows.map((r) => readText(r.querySelector('[data-mcp-token-permission]')))).toEqual([
      'Read only',
      'Can change the shopping list',
      'Can add to the meal plan',
      'Can change the shopping list and add to the meal plan',
      'Can add and change recipes',
      'Can change the shopping list, add to the meal plan and add and change recipes',
      'Can log cooks',
    ])
  })

  it('offers when the token stops working, as 30 days, 90 days, a year or never, with 90 days chosen', async () => {
    const app = await open()
    await openMaker(app)

    expect(readText(findHook(app, 'lifetime')!.querySelector('label'))).toBe('Stops working')
    expect([...lifetime(app).options].map((o) => o.textContent)).toEqual(['After 30 days', 'After 90 days', 'After a year', 'Never'])
    expect(lifetime(app).value).toBe('Days90')
  })

  it('sends 90 days when the choice is left alone, and the one chosen otherwise', async () => {
    const app = await open()
    await openMaker(app)

    await makeOne(app)
    await openMaker(app)
    lifetime(app).value = 'Never'
    lifetime(app).dispatchEvent(new Event('change', { bubbles: true }))
    await makeOne(app, 'Forever')

    await vi.waitFor(() => expect(lifetimes).toEqual(['Days90', 'Never']))
  })

  it('says in each row when the token expires, that it never does, or that it has expired, and an expired one can still be revoked', async () => {
    tokens = [
      { id: first, name: 'Old laptop', createdAt: '2026-09-01T09:00:00Z', permissions: [], expiresAt: '2026-12-10T09:00:00Z' },
      { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', permissions: [], expiresAt: '2027-03-16T09:00:00Z' },
      { id: '7d6b0b1e-0000-4000-8000-000000000003', name: 'Forever', createdAt: '2026-12-15T09:00:00Z', permissions: [] },
    ]
    const app = await open()

    const rows = [...section(app).querySelectorAll('[data-mcp-token-row]')]
    const expiry = rows.map((r) => r.querySelector<HTMLElement>('[data-mcp-token-expiry]')!)
    expect(expiry.map(readText)).toEqual(['Expired on 10 December 2026', 'Expires on 16 March 2027', 'Never expires'])
    expect(expiry.map((e) => e.hasAttribute('data-expired'))).toEqual([true, false, false])
    await revoke(app, 'Old laptop')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    clickElement(inDialog('revoke-yes'))
    await vi.waitFor(() => expect(sent).toEqual(['DELETE first']))
  })

  it('makes a token and shows it once with the server address and the Claude Code command to copy', async () => {
    const app = await open()

    await makeOne(app)

    expect(sent).toEqual(['POST Claude Code on my laptop []'])
    expect(findDialog()).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook(app, 'token')))
    expect((findHook(app, 'token') as HTMLInputElement).value).toBe(secret)
    expect((findHook(app, 'token') as HTMLInputElement).readOnly).toBe(true)
    expect((findHook(app, 'address') as HTMLInputElement).value).toBe(`${window.location.origin}/mcp`)
    expect(readText(findHook(app, 'command'))).toBe(
      `claude mcp add --transport http kung-food ${window.location.origin}/mcp --header "Authorization: Bearer ${secret}"`,
    )
    expect(readText(findHook(app, 'shown-once'))).toBe('Your token is readyIt is shown only now, so copy it.')
    expect(findHook(app, 'copy-token')!.getAttribute('aria-label')).toBe('Copy the token')
    expect(findHook(app, 'copy-address')!.getAttribute('aria-label')).toBe('Copy the server address')
    expect(findHook(app, 'copy-command')!.getAttribute('aria-label')).toBe('Copy the Claude Code command')
    await vi.waitFor(() => expect(section(app).querySelectorAll('[data-mcp-token-row]')).toHaveLength(2))
    expect(section(app).querySelector('[data-mcp-list]')!.textContent).not.toContain(secret)
  })

  it('copies the command and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    const app = await open()
    await makeOne(app)

    clickElement(findHook(app, 'copy-command'))

    await vi.waitFor(() => expect(readText(findHook(app, 'announcement'))).toBe('The command was copied.'))
    expect(writeText).toHaveBeenCalledWith(expect.stringContaining(`Bearer ${secret}`))
  })

  it('says it could not copy when the browser refuses, and leaves the text to copy by hand', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    const app = await open()
    await makeOne(app)

    clickElement(findHook(app, 'copy-token'))

    await vi.waitFor(() => expect(readText(findHook(app, 'announcement'))).toContain('could not be copied'))
    expect(findHook(app, 'token')).not.toBeNull()
  })

  it('asks for a name before it makes a token, and the dialog stays open', async () => {
    const app = await open()
    await openMaker(app)

    clickElement(findHook(app, 'make-button'))

    await vi.waitFor(() => expect(readText(findDialog())).toContain('Enter a name for the token.'))
    expect(sent).toEqual([])
    expect(findDialog()).not.toBeNull()
  })

  it('asks before revoking, then drops the token from the list', async () => {
    const app = await open()

    await revoke(app, 'Old laptop')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(readText(findDialog())).toContain('Old laptop')
    expect(readText(findDialog())).toContain('stops working at once')
    expect(sent).toEqual([])
    clickElement(inDialog('revoke-cancel'))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(sent).toEqual([])
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(section(app), 'More for Old laptop')))

    await revoke(app, 'Old laptop')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    clickElement(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(section(app).querySelectorAll('[data-mcp-token-row]')).toHaveLength(0))
    expect(sent).toEqual(['DELETE first'])
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook(app, 'make-open')))
  })

  it('gives each token a menu named for it, with Revoke the only item', async () => {
    const app = await open()

    expect(findMenuButton(section(app), 'More for Old laptop')).not.toBeNull()
    expect(section(app).querySelector('[data-mcp-revoke]')).toBeNull()
  })

  it('hides a shown token when that token is revoked', async () => {
    const app = await open()
    await makeOne(app)
    await vi.waitFor(() => expect(section(app).querySelectorAll('[data-mcp-token-row]')).toHaveLength(2))

    await revoke(app, 'Claude Code on my laptop')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    clickElement(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(findHook(app, 'token')).toBeNull())
    expect(sent).toContain('DELETE made')
  })

  it('shows what the server refused with and reads the list again', async () => {
    const app = await open({
      [`POST ${tokensPath}`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:access-token-limit-reached', title: 'Too many tokens', status: 409, detail: 'You already have 10 tokens. Revoke one first.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await openMaker(app)
    const field = findHook(app, 'name') as HTMLInputElement
    field.value = 'One more'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    tick(app, 'plan')
    await vi.waitFor(() => expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('true'))

    clickElement(findHook(app, 'make-button'))

    await expectToast('Revoke one first')
    expect(findDialog()).not.toBeNull()
    expect((findHook(app, 'name') as HTMLInputElement).value).toBe('One more')
    expect(findBox(app, 'plan').getAttribute('aria-checked')).toBe('true')
    expect(findHook(app, 'token')).toBeNull()
  })

  it('keeps a made token on the page, never in the dialog, so Escape and a click outside cannot lose it', async () => {
    const app = await open()
    await makeOne(app)

    expect(document.body.querySelector('[role="dialog"] [data-mcp-token]')).toBeNull()
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    document.body.click()
    await app.settle()

    expect((findHook(app, 'token') as HTMLInputElement).value).toBe(secret)
    expect(readText(findHook(app, 'shown-once'))).toContain('It is shown only now, so copy it.')
  })

  it('says on the page that the token was refused when the dialog was closed before the answer', async () => {
    let refuse = () => {}
    const app = await open({
      [`POST ${tokensPath}`]: () =>
        new Promise<Response>(
          (answer) =>
            (refuse = () =>
              answer(
                new Response(JSON.stringify({ type: 'urn:kungfood:problem:too-many-access-tokens', title: 'x', status: 409, detail: 'Revoke one first.' }), {
                  status: 409,
                  headers: { 'Content-Type': 'application/problem+json' },
                }),
              )),
        ),
    })
    await openMaker(app)
    const field = findHook(app, 'name') as HTMLInputElement
    field.value = 'One more'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    clickElement(findHook(app, 'make-button'))
    await app.settle()
    document.activeElement!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    refuse()

    await expectToast('Revoke one first')
  })

  it('puts focus back on Make a token when the dialog is cancelled', async () => {
    const app = await open()
    await openMaker(app)

    clickElement(findHook(app, 'make-cancel'))

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook(app, 'make-open')))
    expect(sent).toEqual([])
  })

  it('stops at ten tokens and says why', async () => {
    tokens = Array.from({ length: 10 }, (_, i) => ({
      id: `7d6b0b1e-0000-4000-8000-0000000001${String(i).padStart(2, '0')}`,
      name: `Token ${i}`,
      createdAt: '2026-12-01T09:00:00Z',
      permissions: [] as string[],
    }))
    const app = await open()

    expect(readText(findHook(app, 'full'))).toBe('You have 10 tokens, the most allowed. Revoke one to make another.')
    expect((findHook(app, 'make-open') as HTMLButtonElement).disabled).toBe(true)
  })

  it('says the tokens could not be read, and tries again', async () => {
    let fail = true
    const app = await open({ [`GET ${tokensPath}`]: () => (fail ? Response.error() : Response.json(tokens)) })
    expect(section(app).getAttribute('data-state')).toBe('failed')

    fail = false
    clickElement(findHook(app, 'retry'))

    await vi.waitFor(() => expect(section(app).getAttribute('data-state')).toBe('ready'))
  })

  it('says it needs a connection while offline and asks for nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    expect(section(app).getAttribute('data-state')).toBe('offline')
    expect(readText(findHook(app, 'offline'))).toBe('Access tokens need a connection.')
    expect(findHook(app, 'make-open')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === tokensPath)).toBe(false)
  })
})
