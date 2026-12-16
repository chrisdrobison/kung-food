import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterSummary } from '@/api'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { chooseFromMenu, menuButton, menuEntriesOf } from '@/test/menus'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sam = '7d6b0b1e-0000-4000-8000-000000000001'
const robin = '7d6b0b1e-0000-4000-8000-000000000002'
const newId = '7d6b0b1e-0000-4000-8000-000000000009'

const eater = (id: string, name: string, hasLogin = false): EaterSummary => ({ id, name, hasLogin, dietaryFlags: [], foods: [] })

type Answer = (request: Request) => Response | Promise<Response>

let eaters: EaterSummary[]
let sent: { method: string; path: string; body?: unknown }[]
let browser: ReturnType<typeof stubPasskeyBrowser>

const sorted = (list: EaterSummary[]) => [...list.filter((e) => e.hasLogin), ...list.filter((e) => !e.hasLogin).sort((a, b) => a.name.localeCompare(b.name))]

async function open(extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/eaters`]: () => Response.json(sorted(eaters)),
    [`POST ${base}/eaters`]: async (request) => {
      const body = await request.json()
      sent.push({ method: 'POST', path: '/eaters', body })
      const added = { ...eater(newId, String(body.name)), dietaryFlags: body.dietaryFlags }
      eaters = [...eaters, added]
      return Response.json(added, { status: 201 })
    },
    ...Object.fromEntries(
      [sam, robin, newId].flatMap((id) => [
        [
          `PUT ${base}/eaters/${id}`,
          async (request: Request) => {
            const body = await request.json()
            sent.push({ method: 'PUT', path: `/eaters/${id}`, body })
            const next = { ...eaters.find((e) => e.id === id)!, name: String(body.name) }
            eaters = eaters.map((e) => (e.id === id ? next : e))
            return Response.json(next)
          },
        ],
        [
          `DELETE ${base}/eaters/${id}`,
          () => {
            sent.push({ method: 'DELETE', path: `/eaters/${id}` })
            eaters = eaters.filter((e) => e.id !== id)
            return new Response(null, { status: 204 })
          },
        ],
      ]),
    ),
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-eaters] [data-eater]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-eaters]')!
const row = (app: Mounted, id: string) => section(app).querySelector<HTMLElement>(`[data-eater][data-eater-id="${id}"]`)!
const names = (app: Mounted) => [...section(app).querySelectorAll('[data-eater-name]')].map((n) => n.textContent)
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const input = (app: Mounted, hook: string) => app.root.querySelector<HTMLInputElement>(`input[${hook}]`)!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()
const menuOf = (app: Mounted, name: string) => menuButton(section(app), `More for ${name}`)!
const addOpen = (app: Mounted) => section(app).querySelector<HTMLButtonElement>('[data-eater-add-open]')!

async function startAdd(app: Mounted) {
  click(addOpen(app))
  await vi.waitFor(() => expect(section(app).querySelector('[data-eater-add-name]')).not.toBeNull())
}

async function addNamed(app: Mounted, name: string) {
  if (!section(app).querySelector('[data-eater-add-name]')) await startAdd(app)
  app.type(input(app, 'data-eater-add-name'), name)
  click(section(app).querySelector('[data-eater-add]'))
}

async function startRename(app: Mounted, id: string, name: string) {
  await chooseFromMenu(menuOf(app, name), 'Rename')
  await vi.waitFor(() => expect(row(app, id).querySelector('[data-eater-rename-name]')).not.toBeNull())
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
  eaters = [eater(sam, 'Cook', true), eater(robin, 'Robin')]
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe('people who eat here, on the account page', () => {
  it('lists everyone in one roster, marking only those who sign in, with no section of its own for foods', async () => {
    const app = await open()

    expect(names(app)).toEqual(['Cook', 'Robin'])
    expect(row(app, sam).getAttribute('data-has-login')).toBe('true')
    expect(row(app, robin).getAttribute('data-has-login')).toBe('false')
    expect(text(row(app, sam))).toContain('Signs in')
    expect(text(row(app, robin))).not.toContain('Signs in')
    expect([...app.root.querySelectorAll('main h2')].map((h) => h.textContent)).not.toContain('Foods someone does not eat')
    app.stop()
  })

  it('has one menu for each person that names them: the foods for someone who signs in, and Rename and Remove (last) for the rest', async () => {
    const app = await open()

    expect((await menuEntriesOf(menuOf(app, 'Cook'))).map((e) => e.textContent?.trim())).toEqual(['Foods Cook does not eat'])
    expect((await menuEntriesOf(menuOf(app, 'Robin'))).map((e) => e.textContent?.trim())).toEqual(['Foods Robin does not eat', 'Rename', 'Remove'])
    expect(row(app, robin).querySelector('[data-eater-rename], [data-eater-remove]')).toBeNull()
    app.stop()
  })

  it('adds someone from a field that opens under the list, clears it, focuses it, announces them and keeps the list in order', async () => {
    const app = await open()

    expect(section(app).querySelector('[data-eater-add-name]')).toBeNull()
    await addNamed(app, '  Juno  ')
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Juno', 'Robin']))

    expect(sent).toEqual([{ method: 'POST', path: '/eaters', body: { name: 'Juno', dietaryFlags: [] } }])
    expect(input(app, 'data-eater-add-name').value).toBe('')
    await vi.waitFor(() => expect(document.activeElement).toBe(input(app, 'data-eater-add-name')))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Juno was added.')
    app.stop()
  })

  it('closes the field with Cancel and puts focus back on Add someone, sending nothing', async () => {
    const app = await open()

    await startAdd(app)
    click(section(app).querySelector('[data-eater-add-cancel]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-eater-add-name]')).toBeNull())

    await vi.waitFor(() => expect(document.activeElement).toBe(addOpen(app)))
    expect(sent).toEqual([])
    app.stop()
  })

  it('does not send an empty name and says why next to the field', async () => {
    const app = await open()

    await addNamed(app, '   ')
    await vi.waitFor(() => expect(text(section(app))).toContain('An eater needs a name.'))

    expect(sent).toEqual([])
    expect(input(app, 'data-eater-add-name').getAttribute('aria-invalid')).toBe('true')
    app.stop()
  })

  it('does not send a name over 100 characters and says why', async () => {
    const app = await open()

    await addNamed(app, 'x'.repeat(101))
    await vi.waitFor(() => expect(text(section(app))).toContain("An eater's name is at most 100 characters."))

    expect(sent).toEqual([])
    app.stop()
  })

  it('sends a name of exactly 100 characters', async () => {
    const app = await open()

    await addNamed(app, 'x'.repeat(100))
    await vi.waitFor(() => expect(sent.length).toBe(1))
    app.stop()
  })

  it('shows what the server refused, in the section, and keeps what was typed', async () => {
    const app = await open({ [`POST ${base}/eaters`]: () => problem(400, 'eater-name-too-long', "An eater's name is at most 100 characters.") })

    await addNamed(app, 'Juno')
    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-problem]')).not.toBeNull())

    expect(text(section(app).querySelector('[data-eaters-problem]'))).toContain("An eater's name is at most 100 characters.")
    expect(input(app, 'data-eater-add-name').value).toBe('Juno')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    app.stop()
  })

  it('renames in the row from the menu, sending the new name, and puts focus back on the row’s menu button', async () => {
    const app = await open()

    await startRename(app, robin, 'Robin')
    expect(document.activeElement).toBe(input(app, 'data-eater-rename-name'))
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Rowan']))

    expect(sent).toEqual([{ method: 'PUT', path: `/eaters/${robin}`, body: { name: 'Rowan', dietaryFlags: [] } }])
    expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(menuOf(app, 'Rowan')))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Robin is now Rowan.')
    app.stop()
  })

  it('sends the dietary flags back unchanged when it renames', async () => {
    eaters = [eater(sam, 'Cook', true), { ...eater(robin, 'Robin'), dietaryFlags: ['Vegetarian'] }]
    const app = await open()

    await startRename(app, robin, 'Robin')
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(sent.length).toBe(1))

    expect(sent[0]!.body).toEqual({ name: 'Rowan', dietaryFlags: ['Vegetarian'] })
    app.stop()
  })

  it('cancels a rename with the Cancel button or Escape, sending nothing', async () => {
    const app = await open()

    await startRename(app, robin, 'Robin')
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-cancel]'))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())
    expect(names(app)).toEqual(['Cook', 'Robin'])

    await startRename(app, robin, 'Robin')
    input(app, 'data-eater-rename-name').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())

    expect(sent).toEqual([])
    app.stop()
  })

  it('does not send an unchanged or empty name', async () => {
    const app = await open()

    await startRename(app, robin, 'Robin')
    app.type(input(app, 'data-eater-rename-name'), ' Robin ')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())

    await startRename(app, robin, 'Robin')
    app.type(input(app, 'data-eater-rename-name'), '')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(text(row(app, robin))).toContain('An eater needs a name.'))

    expect(sent).toEqual([])
    app.stop()
  })

  it('keeps the rename open and says what the server refused', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: () => problem(400, 'eater-name-missing', 'An eater needs a name.') })

    await startRename(app, robin, 'Robin')
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-problem]')).not.toBeNull())

    expect(input(app, 'data-eater-rename-name').value).toBe('Rowan')
    app.stop()
  })

  it('opening one inline form closes the other', async () => {
    const app = await open()

    await startAdd(app)
    await startRename(app, robin, 'Robin')
    expect(section(app).querySelector('[data-eater-add-name]')).toBeNull()

    await startAdd(app)
    expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull()
    app.stop()
  })

  it('asks before removing and says what goes with the person', async () => {
    const app = await open()

    await chooseFromMenu(menuOf(app, 'Robin'), 'Remove')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    expect(dialog()!.querySelector('h2, [role="heading"]')?.textContent).toContain('Remove Robin?')
    expect(text(dialog()!.querySelector('[data-eater-remove-confirm]'))).toBe(
      'The foods Robin does not eat are deleted and past verdicts stop counting. This cannot be undone.',
    )
    expect(sent).toEqual([])
    app.stop()
  })

  it('removes after the confirmation and puts focus on Add someone', async () => {
    const app = await open()

    await chooseFromMenu(menuOf(app, 'Robin'), 'Remove')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook']))

    expect(sent).toEqual([{ method: 'DELETE', path: `/eaters/${robin}` }])
    await vi.waitFor(() => expect(dialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(addOpen(app)))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Robin was removed.')
    app.stop()
  })

  it('keeps the person when the removal is cancelled, and focus returns to the menu button', async () => {
    const app = await open()

    await chooseFromMenu(menuOf(app, 'Robin'), 'Remove')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-cancel]'))
    await vi.waitFor(() => expect(dialog()).toBeNull())

    expect(sent).toEqual([])
    expect(names(app)).toEqual(['Cook', 'Robin'])
    await vi.waitFor(() => expect(document.activeElement).toBe(menuOf(app, 'Robin')))
    app.stop()
  })

  it('says what the server refused when a removal fails, and keeps the person', async () => {
    const app = await open({ [`DELETE ${base}/eaters/${robin}`]: () => problem(409, 'eater-is-a-member', 'The eater is a member of the household.') })

    await chooseFromMenu(menuOf(app, 'Robin'), 'Remove')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-problem]')).not.toBeNull())

    expect(text(section(app).querySelector('[data-eaters-problem]'))).toContain('The eater is a member of the household.')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    app.stop()
  })

  it('needs a connection to add, rename or remove, says why once, and still lists everyone and opens the foods', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-offline]')).not.toBeNull())
    expect(text(section(app).querySelector('[data-eaters-offline]'))).toBe('Changing who eats here needs a connection.')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    expect(addOpen(app).disabled).toBe(true)
    const entries = await menuEntriesOf(menuOf(app, 'Robin'))
    expect(entries.map((e) => [e.textContent?.trim(), e.getAttribute('aria-disabled') === 'true' || e.hasAttribute('data-disabled')])).toEqual([
      ['Foods Robin does not eat', false],
      ['Rename', true],
      ['Remove', true],
    ])
    app.stop()
  })

  it('says it could not load when the eaters cannot be read', async () => {
    const app = await mountRoutedApp(
      '/account',
      {
        'GET /api/auth/me': () => Response.json(cook),
        'GET /api/auth/providers': () => Response.json({ google: false }),
        'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
        'GET /api/households': () => Response.json([household]),
      },
      true,
    )

    await vi.waitFor(() => expect(app.root.querySelector('[data-eaters-load-failed]')).not.toBeNull())
    app.stop()
  })

  it('shows a name of forty characters without a second region that tests would find by role', async () => {
    eaters = [eater(sam, 'Cook', true), eater(robin, 'R'.repeat(40))]
    const app = await open()

    expect(names(app)).toEqual(['Cook', 'R'.repeat(40)])
    expect(section(app).querySelectorAll('[role="status"]').length).toBe(1)
    app.stop()
  })
})
