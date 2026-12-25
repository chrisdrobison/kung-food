import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccessTokenDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { closePanel, findAsk, findPanel, findPanelFrame, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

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
    'GET /api/oauth/connections': () => Response.json([]),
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
  await openPanel(app, 'apps')
  await openTokens()
  return app
}

async function openTokens() {
  const toggle = findPanel()!.querySelector<HTMLElement>('[data-mcp-token-open]')
  if (toggle?.getAttribute('aria-expanded') === 'false') clickElement(toggle)
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp]')).not.toBeNull())
  await vi.waitFor(() => expect(section().getAttribute('data-state')).not.toBe('loading'))
}

const section = () => findPanel()!.querySelector<HTMLElement>('[data-mcp]')!
const findHook = (name: string) =>
  findPanel()!.querySelector<HTMLElement>(`[data-mcp-${name}]`) ?? document.body.querySelector<HTMLElement>(`[data-mcp-${name}]`)
const inDialog = (name: string) => findAsk()!.querySelector<HTMLButtonElement>(`[data-mcp-${name}]`)!
const findForm = () => findPanel()!.querySelector<HTMLFormElement>('[data-mcp-make]')
type Box = 'shopping' | 'plan' | 'recipes' | 'cook-log'
const findBox = (which: Box) => findHook(`permission-${which}`)!.closest('[data-slot="item"]')!.querySelector<HTMLElement>('[role="checkbox"]')!
const readPermissionDescription = (which: Box) => readText(findHook(`permission-${which}`)!.closest('[data-slot="item"]')!.querySelector('[data-slot="description"]'))
const about = () => document.body.querySelector<HTMLElement>('[data-info-content]')
const lifetime = () => findHook('lifetime')!.querySelector<HTMLSelectElement>('select')!
const readOnlyBox = () => findHook('permission')!.querySelector<HTMLElement>('[role="checkbox"]')!
const tick = (which: Box) => clickElement(findHook(`permission-${which}`))
const findRevoke = (name: string) => findPanel()!.querySelector<HTMLButtonElement>(`[aria-label="Revoke ${name}"]`)!

async function openMaker() {
  if (findForm()) return
  findHook('make-open')!.focus()
  clickElement(findHook('make-open'))
  await vi.waitFor(() => expect(findForm()).not.toBeNull())
}

async function revoke(name: string) {
  findRevoke(name).focus()
  clickElement(findRevoke(name))
  await vi.waitFor(() => expect(findAsk()).not.toBeNull())
}

async function makeOne(name = 'Claude Code on my laptop') {
  await openMaker()
  const field = findHook('name') as HTMLInputElement
  field.value = name
  field.dispatchEvent(new Event('input', { bubbles: true }))
  clickElement(findHook('make-button'))
  await vi.waitFor(() => expect(findForm()).toBeNull())
  await vi.waitFor(() => expect(section().querySelector('[data-mcp-token]')).not.toBeNull())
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

describe('access tokens, in the Connected apps panel', () => {
  it('lists each token by name with when it was last used, or that it was never used, and never a secret', async () => {
    tokens = [...tokens, { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', lastUsedAt: null, permissions: ['ChangeShoppingList'] }]
    await open()

    const rows = [...section().querySelectorAll('[data-mcp-token-row]')]
    expect(readText(section())).toContain('Tokens')
    expect(rows.map((r) => readText(r.querySelector('[data-mcp-token-name]')))).toEqual(['Old laptop', 'Phone'])
    expect(rows[0]!.querySelector('[data-mcp-token-made]')).toBeNull()
    expect(readText(rows[0]!.querySelector('[data-mcp-token-used]'))).toBe('Last used 10 December 2026')
    expect(readText(rows[1]!.querySelector('[data-mcp-token-used]'))).toBe('Never used')
    expect(findHook('token')).toBeNull()
  })

  it('says in one sentence that whoever holds a token can do what it allows and to revoke one that leaks', async () => {
    await open()

    expect(readText(findHook('warning'))).toBe('Whoever holds a token can do what it allows, so revoke one that leaks.')
  })

  it('keeps the longer account behind an info button: who needs a token, that Claude asks first but the token can act, and that it cannot be changed', async () => {
    const app = await open()
    expect(readText(section())).not.toContain('the token itself')

    clickElement(findHook('about'))
    await vi.waitFor(() => expect(about()).not.toBeNull())

    expect(findHook('about')!.getAttribute('aria-label')).toBe('About access tokens')
    expect(readText(about())).toContain('To use Claude on the web or your phone, connect it above instead.')
    expect(readText(about())).toContain('the token would let it go ahead without asking')
    expect(readText(about())).toContain('A token cannot be edited.')
    app.unmount()
  })

  it('offers a named group of what a token may do: read only always on, then four choices all off', async () => {
    await open()
    await openMaker()

    const group = findHook('permission')!
    expect(group.getAttribute('aria-label')).toBe('What the token may do')
    expect(readText(findHook('permission-shopping'))).toBe('Change the shopping list')
    expect(readText(findHook('permission-plan'))).toBe('Change the meal plan')
    expect(readText(findHook('permission-recipes'))).toBe('Add and change recipes')
    expect(readText(findHook('permission-cook-log'))).toBe('Log what you cook')
    expect(findBox('recipes').getAttribute('aria-checked')).toBe('false')
    expect(findBox('cook-log').getAttribute('aria-checked')).toBe('false')
    expect(readOnlyBox().getAttribute('aria-checked')).toBe('true')
    expect(readOnlyBox().hasAttribute('disabled')).toBe(true)
    expect(findBox('shopping').getAttribute('aria-checked')).toBe('false')
    expect(findBox('plan').getAttribute('aria-checked')).toBe('false')
    expect(readPermissionDescription('shopping')).toBe('Add, check off and remove items')
    expect(readPermissionDescription('plan')).toBe('Add meals, not move or remove them')
    expect(readText(readOnlyBox().closest('[data-slot="item"]'))).toContain('Recipes, cookbooks, plan, shopping, pantry and who eats here, with allergies')
  })

  it('sends the choice to change the shopping list, and no text grows when it is ticked', async () => {
    await open()
    await openMaker()
    const before = readText(findPanel())

    tick('shopping')
    await vi.waitFor(() => expect(findBox('shopping').getAttribute('aria-checked')).toBe('true'))
    expect(readText(findPanel())).toBe(before)
    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeShoppingList]'])
  })

  it('sends the choice to change the meal plan', async () => {
    await open()
    await openMaker()

    tick('plan')
    await vi.waitFor(() => expect(findBox('plan').getAttribute('aria-checked')).toBe('true'))
    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeWeekPlan]'])
  })

  it('sends both permissions when both are ticked, and each can be unticked again', async () => {
    await open()
    await openMaker()

    tick('plan')
    await vi.waitFor(() => expect(findBox('plan').getAttribute('aria-checked')).toBe('true'))
    tick('shopping')
    await vi.waitFor(() => expect(findBox('shopping').getAttribute('aria-checked')).toBe('true'))
    tick('plan')
    await vi.waitFor(() => expect(findBox('plan').getAttribute('aria-checked')).toBe('false'))
    tick('plan')
    await vi.waitFor(() => expect(findBox('plan').getAttribute('aria-checked')).toBe('true'))
    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeShoppingList,ChangeWeekPlan]'])
  })

  it('says beside the box, in a few words, what a recipes token can do, and sends the choice', async () => {
    await open()
    await openMaker()

    tick('recipes')
    await vi.waitFor(() => expect(findBox('recipes').getAttribute('aria-checked')).toBe('true'))
    expect(readPermissionDescription('recipes')).toBe('Save recipes, not delete them')
    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeRecipes]'])
  })

  it('says beside the box what a cook log token can do, and sends the choice', async () => {
    await open()
    await openMaker()

    tick('cook-log')
    await vi.waitFor(() => expect(findBox('cook-log').getAttribute('aria-checked')).toBe('true'))
    expect(readPermissionDescription('cook-log')).toBe('Add cook log entries, not change them')
    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop [ChangeCookLog]'])
  })

  it('sends all four when all are ticked', async () => {
    await open()
    await openMaker()

    for (const which of ['shopping', 'plan', 'recipes', 'cook-log'] as const) {
      tick(which)
      await vi.waitFor(() => expect(findBox(which).getAttribute('aria-checked')).toBe('true'))
    }
    await makeOne()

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
    await open()

    const rows = [...section().querySelectorAll('[data-mcp-token-row]')]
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
    await open()
    await openMaker()

    expect(readText(findHook('lifetime')!.querySelector('label'))).toBe('Stops working')
    expect([...lifetime().options].map((o) => o.textContent)).toEqual(['After 30 days', 'After 90 days', 'After a year', 'Never'])
    expect(lifetime().value).toBe('Days90')
  })

  it('sends 90 days when the choice is left alone, and the one chosen otherwise', async () => {
    await open()
    await openMaker()

    await makeOne()
    await openMaker()
    lifetime().value = 'Never'
    lifetime().dispatchEvent(new Event('change', { bubbles: true }))
    await makeOne('Forever')

    await vi.waitFor(() => expect(lifetimes).toEqual(['Days90', 'Never']))
  })

  it('says in each row when the token expires, that it never does, or that it has expired, and an expired one can still be revoked', async () => {
    tokens = [
      { id: first, name: 'Old laptop', createdAt: '2026-09-01T09:00:00Z', permissions: [], expiresAt: '2026-12-10T09:00:00Z' },
      { id: made, name: 'Phone', createdAt: '2026-12-15T09:00:00Z', permissions: [], expiresAt: '2027-03-16T09:00:00Z' },
      { id: '7d6b0b1e-0000-4000-8000-000000000003', name: 'Forever', createdAt: '2026-12-15T09:00:00Z', permissions: [] },
    ]
    await open()

    const rows = [...section().querySelectorAll('[data-mcp-token-row]')]
    const expiry = rows.map((r) => r.querySelector<HTMLElement>('[data-mcp-token-expiry]')!)
    expect(expiry.map(readText)).toEqual(['Expired on 10 December 2026', 'Expires on 16 March 2027', 'Never expires'])
    expect(expiry.map((e) => e.hasAttribute('data-expired'))).toEqual([true, false, false])
    await revoke('Old laptop')
    clickElement(inDialog('revoke-yes'))
    await vi.waitFor(() => expect(sent).toEqual(['DELETE first']))
  })

  it('makes a token and shows it once with the server address and the Claude Code command to copy', async () => {
    await open()

    await makeOne()

    expect(sent).toEqual(['POST Claude Code on my laptop []'])
    expect(findForm()).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook('token')))
    expect((findHook('token') as HTMLInputElement).value).toBe(secret)
    expect((findHook('token') as HTMLInputElement).readOnly).toBe(true)
    expect((findHook('address') as HTMLInputElement).value).toBe(`${window.location.origin}/mcp`)
    expect(readText(findHook('command'))).toBe(
      `claude mcp add --transport http kung-food ${window.location.origin}/mcp --header "Authorization: Bearer ${secret}"`,
    )
    expect(readText(findHook('shown-once'))).toBe('Your token is readyIt is kept until you leave this page, so copy it.')
    expect(findHook('copy-token')!.getAttribute('aria-label')).toBe('Copy the token')
    expect(findHook('copy-address')!.getAttribute('aria-label')).toBe('Copy the server address')
    expect(findHook('copy-command')!.getAttribute('aria-label')).toBe('Copy the Claude Code command')
    await vi.waitFor(() => expect(section().querySelectorAll('[data-mcp-token-row]')).toHaveLength(2))
    expect(section().querySelector('[data-mcp-list]')!.textContent).not.toContain(secret)
  })

  it('copies the command and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    await open()
    await makeOne()

    clickElement(findHook('copy-command'))

    await vi.waitFor(() => expect(readText(findHook('announcement'))).toBe('The command was copied.'))
    expect(writeText).toHaveBeenCalledWith(expect.stringContaining(`Bearer ${secret}`))
  })

  it('says it could not copy when the browser refuses, and leaves the text to copy by hand', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText: vi.fn().mockRejectedValue(new Error('no')) } })
    await open()
    await makeOne()

    clickElement(findHook('copy-token'))

    await vi.waitFor(() => expect(readText(findHook('announcement'))).toContain('could not be copied'))
    expect(findHook('token')).not.toBeNull()
  })

  it('asks for a name before it makes a token, and the form stays', async () => {
    await open()
    await openMaker()

    clickElement(findHook('make-button'))

    await vi.waitFor(() => expect(readText(findForm())).toContain('Enter a name for the token.'))
    expect(sent).toEqual([])
  })

  it('asks before revoking, then drops the token from the list', async () => {
    await open()

    await revoke('Old laptop')
    expect(readText(findAsk())).toContain('Old laptop')
    expect(readText(findAsk())).toContain('stops working at once')
    expect(sent).toEqual([])
    clickElement(inDialog('revoke-cancel'))
    await vi.waitFor(() => expect(findAsk()).toBeNull())
    expect(sent).toEqual([])
    await vi.waitFor(() => expect(document.activeElement).toBe(findRevoke('Old laptop')))

    await revoke('Old laptop')
    clickElement(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(section().querySelectorAll('[data-mcp-token-row]')).toHaveLength(0))
    expect(sent).toEqual(['DELETE first'])
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook('make-open')))
  })

  it('hides a shown token when that token is revoked', async () => {
    await open()
    await makeOne()
    await vi.waitFor(() => expect(section().querySelectorAll('[data-mcp-token-row]')).toHaveLength(2))

    await revoke('Claude Code on my laptop')
    clickElement(inDialog('revoke-yes'))

    await vi.waitFor(() => expect(findHook('token')).toBeNull())
    expect(sent).toContain('DELETE made')
  })

  it('shows what the server refused with and reads the list again', async () => {
    await open({
      [`POST ${tokensPath}`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:access-token-limit-reached', title: 'Too many tokens', status: 409, detail: 'You already have 10 tokens. Revoke one first.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    await openMaker()
    const field = findHook('name') as HTMLInputElement
    field.value = 'One more'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    tick('plan')
    await vi.waitFor(() => expect(findBox('plan').getAttribute('aria-checked')).toBe('true'))

    clickElement(findHook('make-button'))

    await expectToast('Revoke one first')
    expect(findForm()).not.toBeNull()
    expect((findHook('name') as HTMLInputElement).value).toBe('One more')
    expect(findBox('plan').getAttribute('aria-checked')).toBe('true')
    expect(findHook('token')).toBeNull()
  })

  it('keeps a made token while the panel is closed, or another is opened, and not after the page is left', async () => {
    const app = await open()
    await makeOne()

    await closePanel()
    await openPanel(app, 'apps')
    expect((findHook('token') as HTMLInputElement).value).toBe(secret)
    await openPanel(app, 'data')
    await openPanel(app, 'apps')
    expect((findHook('token') as HTMLInputElement).value).toBe(secret)

    await closePanel()
    await app.router.push('/recipes')
    await app.router.push('/account')
    await openPanel(app, 'apps')
    await openTokens()
    expect(findHook('token')).toBeNull()
  })

  it('says on the page that the token was refused when the panel was closed before the answer', async () => {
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
    await openMaker()
    const field = findHook('name') as HTMLInputElement
    field.value = 'One more'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    clickElement(findHook('make-button'))
    await app.settle()
    clickElement(findPanelFrame()!.querySelector('button[aria-label="Close"]'))
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    refuse()

    await expectToast('Revoke one first')
  })

  it('has the form’s Cancel and Make at the foot, and Cancel puts focus back on Make a token', async () => {
    await open()
    await openMaker()
    expect(findPanelFrame()!.querySelector('[data-panel-done]')).toBeNull()

    clickElement(findHook('make-cancel'))

    await vi.waitFor(() => expect(findForm()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findHook('make-open')))
    expect(sent).toEqual([])
    expect(findPanelFrame()!.querySelector('[data-panel-done]')).not.toBeNull()
  })

  it('keeps the tokens behind Use a token instead until there are any', async () => {
    tokens = []
    await openPanelWithoutTokens()

    expect(findPanel()!.querySelector('[data-mcp]')).toBeNull()
    expect(findHook('token-open')!.textContent).toContain('Use a token instead')
  })

  it('stops at ten tokens and says why', async () => {
    tokens = Array.from({ length: 10 }, (_, i) => ({
      id: `7d6b0b1e-0000-4000-8000-0000000001${String(i).padStart(2, '0')}`,
      name: `Token ${i}`,
      createdAt: '2026-12-01T09:00:00Z',
      permissions: [] as string[],
    }))
    await open()

    expect(readText(findHook('full'))).toBe('You have 10 tokens, the most allowed. Revoke one to make another.')
    expect((findHook('make-open') as HTMLButtonElement).disabled).toBe(true)
  })

  it('says the tokens could not be read, and tries again', async () => {
    let fail = true
    await open({ [`GET ${tokensPath}`]: () => (fail ? Response.error() : Response.json(tokens)) })
    expect(section().getAttribute('data-state')).toBe('failed')

    fail = false
    clickElement(findHook('retry'))

    await vi.waitFor(() => expect(section().getAttribute('data-state')).toBe('ready'))
  })

  it('says it needs a connection while offline and asks for nothing', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    expect(section().getAttribute('data-state')).toBe('offline')
    expect(readText(findHook('offline'))).toBe('Access tokens need a connection.')
    expect(findHook('make-open')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname === tokensPath)).toBe(false)
  })
})

async function openPanelWithoutTokens() {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([household]),
      'GET /api/oauth/connections': () => Response.json([]),
      [`GET ${tokensPath}`]: () => Response.json([]),
    },
    true,
  )
  mounted = app
  await openPanel(app, 'apps')
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-token-open]')).not.toBeNull())
}
