import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterSummary } from '@/api'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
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
const foodNames = (app: Mounted) => [...app.root.querySelectorAll('[data-eater-foods-editor] [data-eater-name]')].map((n) => n.textContent)
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const input = (app: Mounted, hook: string) => app.root.querySelector<HTMLInputElement>(`input[${hook}]`)!
const click = (element: Element | null | undefined) => (element as HTMLElement).click()

async function addNamed(app: Mounted, name: string) {
  app.type(input(app, 'data-eater-add-name'), name)
  click(section(app).querySelector('[data-eater-add]'))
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
  it('sits directly above the foods section and lists everyone, marking only those who sign in', async () => {
    const app = await open()

    const sections = [...app.root.querySelectorAll('main section')]
    expect(sections.indexOf(section(app)) + 1).toBe(sections.indexOf(app.root.querySelector('[data-eater-foods]')!))
    expect(names(app)).toEqual(['Cook', 'Robin'])
    expect(row(app, sam).getAttribute('data-has-login')).toBe('true')
    expect(row(app, robin).getAttribute('data-has-login')).toBe('false')
    expect(text(row(app, sam))).toContain('Signs in')
    expect(text(row(app, robin))).not.toContain('Signs in')
    app.stop()
  })

  it('offers Rename and Remove only for someone with no sign-in, each naming the person', async () => {
    const app = await open()

    expect(row(app, sam).querySelector('[data-eater-rename], [data-eater-remove]')).toBeNull()
    expect(row(app, robin).querySelector('[data-eater-rename]')!.getAttribute('aria-label')).toBe('Rename Robin')
    expect(row(app, robin).querySelector('[data-eater-remove]')!.getAttribute('aria-label')).toBe('Remove Robin')
    app.stop()
  })

  it('adds someone, clears the field, focuses it, announces them and shows them in the foods section at once', async () => {
    const app = await open()

    await addNamed(app, '  Juno  ')
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Juno', 'Robin']))

    expect(sent).toEqual([{ method: 'POST', path: '/eaters', body: { name: 'Juno', dietaryFlags: [] } }])
    expect(foodNames(app)).toEqual(['Cook', 'Juno', 'Robin'])
    expect(input(app, 'data-eater-add-name').value).toBe('')
    await vi.waitFor(() => expect(document.activeElement).toBe(input(app, 'data-eater-add-name')))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Juno was added.')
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

  it('renames in place, sending the new name, and the foods section follows', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).not.toBeNull())
    expect(document.activeElement).toBe(input(app, 'data-eater-rename-name'))
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Rowan']))

    expect(sent).toEqual([{ method: 'PUT', path: `/eaters/${robin}`, body: { name: 'Rowan', dietaryFlags: [] } }])
    expect(foodNames(app)).toEqual(['Cook', 'Rowan'])
    expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(row(app, robin).querySelector('[data-eater-rename]')))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Robin is now Rowan.')
    app.stop()
  })

  it('sends the dietary flags back unchanged when it renames', async () => {
    eaters = [eater(sam, 'Cook', true), { ...eater(robin, 'Robin'), dietaryFlags: ['Vegetarian'] }]
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(sent.length).toBe(1))

    expect(sent[0]!.body).toEqual({ name: 'Rowan', dietaryFlags: ['Vegetarian'] })
    app.stop()
  })

  it('cancels a rename with the Cancel button or Escape, sending nothing', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-cancel]'))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())
    expect(names(app)).toEqual(['Cook', 'Robin'])

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    input(app, 'data-eater-rename-name').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())

    expect(sent).toEqual([])
    app.stop()
  })

  it('does not send an unchanged or empty name', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    app.type(input(app, 'data-eater-rename-name'), ' Robin ')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(row(app, robin).querySelector('[data-eater-rename-name]')).toBeNull())

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    app.type(input(app, 'data-eater-rename-name'), '')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(text(row(app, robin))).toContain('An eater needs a name.'))

    expect(sent).toEqual([])
    app.stop()
  })

  it('keeps the rename open and says what the server refused', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: () => problem(400, 'eater-name-missing', 'An eater needs a name.') })

    click(row(app, robin).querySelector('[data-eater-rename]'))
    await vi.waitFor(() => expect(input(app, 'data-eater-rename-name')).not.toBeNull())
    app.type(input(app, 'data-eater-rename-name'), 'Rowan')
    click(row(app, robin).querySelector('[data-eater-rename-save]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-problem]')).not.toBeNull())

    expect(input(app, 'data-eater-rename-name').value).toBe('Rowan')
    expect(foodNames(app)).toEqual(['Cook', 'Robin'])
    app.stop()
  })

  it('asks before removing and says what goes with the person', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    expect(dialog()!.querySelector('h2, [role="heading"]')?.textContent).toContain('Remove Robin?')
    expect(text(dialog()!.querySelector('[data-eater-remove-confirm]'))).toBe(
      "Robin will no longer be listed here, on the cook form or on planned meals, and the foods Robin does not eat are deleted. What Robin said about recipes stays in the cook log under Robin's name, but no longer counts when meals are suggested. This cannot be undone: adding Robin again starts a new person, without any of this.",
    )
    expect(sent).toEqual([])
    app.stop()
  })

  it('removes after the confirmation, and the foods section loses them too', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook']))

    expect(sent).toEqual([{ method: 'DELETE', path: `/eaters/${robin}` }])
    expect(foodNames(app)).toEqual(['Cook'])
    await vi.waitFor(() => expect(dialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(input(app, 'data-eater-add-name')))
    expect(text(section(app).querySelector('[data-eaters-announcement]'))).toBe('Robin was removed.')
    app.stop()
  })

  it('keeps the person when the removal is cancelled', async () => {
    const app = await open()

    click(row(app, robin).querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-cancel]'))
    await vi.waitFor(() => expect(dialog()).toBeNull())

    expect(sent).toEqual([])
    expect(names(app)).toEqual(['Cook', 'Robin'])
    app.stop()
  })

  it('says what the server refused when a removal fails, and keeps the person', async () => {
    const app = await open({ [`DELETE ${base}/eaters/${robin}`]: () => problem(409, 'eater-is-a-member', 'The eater is a member of the household.') })

    click(row(app, robin).querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(dialog()!.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-problem]')).not.toBeNull())

    expect(text(section(app).querySelector('[data-eaters-problem]'))).toContain('The eater is a member of the household.')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    app.stop()
  })

  it('needs a connection to change anything, and still lists everyone', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(section(app).querySelector('[data-eaters-offline]')).not.toBeNull())
    expect(text(section(app).querySelector('[data-eaters-offline]'))).toBe('Changing who eats here needs a connection.')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    expect(row(app, robin).querySelector<HTMLButtonElement>('[data-eater-rename]')!.disabled).toBe(true)
    expect(row(app, robin).querySelector<HTMLButtonElement>('[data-eater-remove]')!.disabled).toBe(true)
    expect(section(app).querySelector<HTMLButtonElement>('[data-eater-add]')!.disabled).toBe(true)
    app.stop()
  })

  it('says it could not load when the eaters cannot be read, in both sections', async () => {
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
    expect(app.root.querySelector('[data-eater-foods-load-failed]')).not.toBeNull()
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
