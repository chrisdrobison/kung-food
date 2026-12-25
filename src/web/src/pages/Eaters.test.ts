import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterDetail } from '@/api'
import { closePanel, findAsk, findOpener, findPanel, findPanelFrame, openPanel } from '@/test/accountPage'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { clickElement, findRequests, readText } from '@/test/queries'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sam = '7d6b0b1e-0000-4000-8000-000000000001'
const robin = '7d6b0b1e-0000-4000-8000-000000000002'
const juno = '7d6b0b1e-0000-4000-8000-000000000003'
const newId = '7d6b0b1e-0000-4000-8000-000000000009'

const makeEater = (id: string, name: string, hasLogin = false): EaterDetail => ({ id, name, hasLogin, dietaryFlags: [], foods: [] })

type Answer = (request: Request) => Response | Promise<Response>

let eaters: EaterDetail[]
let sent: { method: string; path: string; body?: unknown }[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

const sorted = (list: EaterDetail[]) => [...list.filter((e) => e.hasLogin), ...list.filter((e) => !e.hasLogin).sort((a, b) => a.name.localeCompare(b.name))]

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
      const added = { ...makeEater(newId, String(body.name)), dietaryFlags: body.dietaryFlags }
      eaters = [...eaters, added]
      return Response.json(added, { status: 201 })
    },
    ...Object.fromEntries(
      [sam, robin, juno, newId].flatMap((id) => [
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
  mounted = app
  await vi.waitFor(() => expect(app.root.querySelector('[data-eaters] [data-eater]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-eaters]')!
const names = (app: Mounted) => [...section(app).querySelectorAll('[data-eater-name]')].map(readText)
const findNameField = () => findPanel()!.querySelector<HTMLInputElement>('input[data-eater-name-input]')!
const readTitle = () => findPanelFrame()!.querySelector('h2')?.textContent
const pressKey = (target: Element, key: string) => target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))

function typeName(app: Mounted, name: string) {
  findNameField().focus()
  app.type(findNameField(), name)
}

async function addNamed(app: Mounted, name: string) {
  if (findPanel()?.getAttribute('data-panel') !== 'add') await openPanel(app, 'add')
  app.type(findPanel()!.querySelector<HTMLInputElement>('input[data-eater-add-name]')!, name)
  clickElement(findPanelFrame()!.querySelector('[data-eater-add]'))
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
  eaters = [makeEater(sam, 'Cook', true), makeEater(robin, 'Robin')]
})
afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the people you cook for, on the account page', () => {
  it('lists everyone, and gives someone who signs in no name field and no Remove, with “Signs in” under their name', async () => {
    const app = await open()
    expect(names(app)).toEqual(['Cook', 'Robin'])

    await openPanel(app, `person:${sam}`)
    expect(findPanel()!.querySelector('input[data-eater-name-input]')).toBeNull()
    expect(findPanelFrame()!.querySelector('[data-eater-remove]')).toBeNull()
    expect(readText(findPanelFrame())).toContain('Signs in')

    await openPanel(app, `person:${robin}`)
    expect(findNameField().value).toBe('Robin')
    expect(findPanelFrame()!.querySelector('[data-eater-remove]')).not.toBeNull()
    expect(readText(findPanelFrame())).not.toContain('Signs in')
  })

  it('adds someone, then shows their panel with the focus on Add a food, and lists them in order', async () => {
    const app = await open()

    await addNamed(app, '  Juno  ')
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Juno', 'Robin']))

    expect(sent).toEqual([{ method: 'POST', path: '/eaters', body: { name: 'Juno', dietaryFlags: [] } }])
    await vi.waitFor(() => expect(findPanel()?.getAttribute('data-panel')).toBe(`person:${newId}`))
    expect(readTitle()).toBe('Juno')
    await vi.waitFor(() => expect(document.activeElement).toBe(findPanel()!.querySelector('input[type="search"]')))
  })

  it('closes Add someone with Cancel and puts focus back on its button, sending nothing', async () => {
    const app = await open()
    await openPanel(app, 'add')
    expect(readText(findPanel())).toContain('For someone who does not sign in, such as a child.')

    clickElement(findPanelFrame()!.querySelector('[data-eater-add-cancel]'))

    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findOpener(app, 'add')))
    expect(sent).toEqual([])
  })

  it.each([
    ['   ', 'An eater needs a name.'],
    ['x'.repeat(101), "An eater's name is at most 100 characters."],
  ])('does not add %j and says why next to the field', async (name, words) => {
    const app = await open()

    await addNamed(app, name)

    await vi.waitFor(() => expect(readText(findPanel())).toContain(words))
    expect(findPanel()!.querySelector('input[data-eater-add-name]')!.getAttribute('aria-invalid')).toBe('true')
    expect(sent).toEqual([])
  })

  it('sends a name of exactly 100 characters', async () => {
    const app = await open()

    await addNamed(app, 'x'.repeat(100))

    await vi.waitFor(() => expect(sent).toHaveLength(1))
  })

  it('says at the field what the server refused of an added name, and keeps what was typed', async () => {
    const app = await open({ [`POST ${base}/eaters`]: () => makeProblemResponse(400, 'eater-name-too-long', "An eater's name is at most 100 characters.") })

    await addNamed(app, 'Juno')

    await vi.waitFor(() => expect(readText(findPanel())).toContain("An eater's name is at most 100 characters."))
    expect(findPanel()!.querySelector<HTMLInputElement>('input[data-eater-add-name]')!.value).toBe('Juno')
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('saves a changed name on Enter, once even when the field is then left, and the page and the title follow', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, ' Rowan ')
    pressKey(findNameField(), 'Enter')
    findNameField().blur()

    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Rowan']))
    await app.settle()
    expect(sent).toEqual([{ method: 'PUT', path: `/eaters/${robin}`, body: { name: 'Rowan', dietaryFlags: [] } }])
    expect(readTitle()).toBe('Rowan')
  })

  it('saves a changed name when the field is left, sending the dietary flags back unchanged', async () => {
    eaters = [makeEater(sam, 'Cook', true), { ...makeEater(robin, 'Robin'), dietaryFlags: ['Vegetarian'] }]
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    findNameField().blur()

    await vi.waitFor(() => expect(sent.map((s) => s.body)).toEqual([{ name: 'Rowan', dietaryFlags: ['Vegetarian'] }]))
  })

  it('saves a changed name when the panel is closed', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    await closePanel()

    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Rowan']))
    expect(sent).toHaveLength(1)
  })

  it('saves a changed name to the person it was typed for when another person is pressed', async () => {
    eaters = [...eaters, makeEater(juno, 'Juno')]
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    clickElement(findOpener(app, `person:${juno}`))

    await vi.waitFor(() => expect(sent).toEqual([{ method: 'PUT', path: `/eaters/${robin}`, body: { name: 'Rowan', dietaryFlags: [] } }]))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Juno', 'Rowan']))
    expect(findNameField().value).toBe('Juno')
  })

  it('does not send an empty name, says why at the field, and keeps the old name when the panel closes', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, '  ')
    pressKey(findNameField(), 'Enter')
    await vi.waitFor(() => expect(readText(findPanel())).toContain('An eater needs a name.'))
    await closePanel()

    expect(sent).toEqual([])
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('does not send an unchanged name', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, ' Robin ')
    pressKey(findNameField(), 'Enter')
    findNameField().blur()
    await app.settle()

    expect(sent).toEqual([])
  })

  it('puts the old name back on Escape and keeps the panel open', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    await app.settle()
    pressKey(findNameField(), 'Escape')

    await vi.waitFor(() => expect(findNameField().value).toBe('Robin'))
    expect(findPanel()).not.toBeNull()
    findNameField().blur()
    await app.settle()
    expect(sent).toEqual([])
  })

  it('says at the field why the server refused a name, keeps what was typed, and does not send it again', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: () => makeProblemResponse(400, 'eater-name-missing', 'An eater needs a name.') })
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    pressKey(findNameField(), 'Enter')
    await vi.waitFor(() => expect(readText(findPanel())).toContain('An eater needs a name.'))
    findNameField().blur()
    await app.settle()

    expect(findNameField().value).toBe('Rowan')
    expect(names(app)).toEqual(['Cook', 'Robin'])
    expect(findRequests(app, 'PUT', `${base}/eaters/${robin}`)).toHaveLength(1)
  })

  it('shows the name as the server has it and says why when the change is refused otherwise', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: () => makeProblemResponse(409, 'eater-is-a-member', 'The eater is a member of the household.') })
    await openPanel(app, `person:${robin}`)

    typeName(app, 'Rowan')
    pressKey(findNameField(), 'Enter')

    await expectToast('The eater is a member of the household.')
    await vi.waitFor(() => expect(findNameField().value).toBe('Robin'))
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('asks before removing and says what goes with the person', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    clickElement(findPanelFrame()!.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())

    expect(findAsk()!.querySelector('h2')?.textContent).toContain('Remove Robin?')
    expect(readText(findAsk()!.querySelector('[data-eater-remove-confirm]'))).toBe(
      'The foods Robin does not eat are deleted and past verdicts stop counting. This cannot be undone.',
    )
    expect(sent).toEqual([])
  })

  it('removes after the confirmation, closes the panel and puts focus on Add someone', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    clickElement(findPanelFrame()!.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(names(app)).toEqual(['Cook']))

    expect(sent).toEqual([{ method: 'DELETE', path: `/eaters/${robin}` }])
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findOpener(app, 'add')))
    expect(readText(section(app).querySelector('[data-eaters-announcement]'))).toBe('Robin was removed.')
  })

  it('keeps the person when the removal is cancelled, with the panel still open', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    clickElement(findPanelFrame()!.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-eater-remove-cancel]'))
    await vi.waitFor(() => expect(findAsk()).toBeNull())

    expect(sent).toEqual([])
    expect(findPanel()).not.toBeNull()
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('says what the server refused when a removal fails, and keeps the person', async () => {
    const app = await open({ [`DELETE ${base}/eaters/${robin}`]: () => makeProblemResponse(409, 'eater-is-a-member', 'The eater is a member of the household.') })
    await openPanel(app, `person:${robin}`)

    clickElement(findPanelFrame()!.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-eater-remove-yes]'))

    await expectToast('The eater is a member of the household.')
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('takes someone removed on another device off the list when a change finds them gone', async () => {
    let gone = false
    const app = await open({
      [`GET ${base}/eaters`]: () => Response.json(gone ? eaters.filter((eater) => eater.id !== robin) : eaters),
      [`DELETE ${base}/eaters/${robin}`]: () => makeProblemResponse(404, 'eater-not-found', 'There is no such person here.'),
    })
    await openPanel(app, `person:${robin}`)
    gone = true

    clickElement(findPanelFrame()!.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(findAsk()!.querySelector('[data-eater-remove-yes]'))

    await vi.waitFor(() => expect(names(app)).toEqual(['Cook']))
  })

  it('needs a connection to add, rename or remove, says why, and still lists everyone', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openPanel(app, `person:${robin}`)
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-eaters-offline]')).not.toBeNull())
    expect(readText(findPanel()!.querySelector('[data-eaters-offline]'))).toBe('Changing who eats here needs a connection.')
    expect(findNameField().disabled).toBe(true)
    expect(findPanelFrame()!.querySelector<HTMLButtonElement>('[data-eater-remove]')!.disabled).toBe(true)
    expect(names(app)).toEqual(['Cook', 'Robin'])
  })

  it('says the people could not be read, and tries again', async () => {
    let fail = true
    const app = await mountRoutedApp(
      '/account',
      {
        'GET /api/auth/me': () => Response.json(cook),
        'GET /api/auth/providers': () => Response.json({ google: false }),
        'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
        'GET /api/households': () => Response.json([household]),
        [`GET ${base}/eaters`]: () => (fail ? Response.error() : Response.json(eaters)),
      },
      true,
    )
    mounted = app
    await vi.waitFor(() => expect(app.root.querySelector('[data-eaters-load-failed]')).not.toBeNull())

    fail = false
    clickElement(app.root.querySelector('[data-eaters-retry]'))

    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Robin']))
  })
})

describe('a name still on its way', () => {
  type Held = { name: string; accept: () => void; refuse: () => void }

  async function openHeld() {
    const held: Held[] = []
    const app = await open({
      [`PUT ${base}/eaters/${robin}`]: async (request) => {
        const body = await request.json()
        sent.push({ method: 'PUT', path: `/eaters/${robin}`, body })
        return new Promise<Response>((answer) =>
          held.push({
            name: String(body.name),
            accept: () => {
              eaters = eaters.map((e) => (e.id === robin ? { ...e, name: String(body.name) } : e))
              answer(Response.json(eaters.find((e) => e.id === robin)))
            },
            refuse: () => answer(makeProblemResponse(400, 'eater-name-invalid', `${body.name} cannot be used.`)),
          }),
        )
      },
    })
    await openPanel(app, `person:${robin}`)
    return { app, held }
  }

  function enter(app: Mounted, name: string) {
    typeName(app, name)
    pressKey(findNameField(), 'Enter')
  }

  const readSentNames = () => sent.map((s) => (s.body as { name: string }).name)

  it('keeps the corrected name in the field when the first is answered, and sends each once', async () => {
    const { app, held } = await openHeld()
    enter(app, 'Rowan')
    await app.settle()
    enter(app, 'Rowanna')
    await app.settle()

    held[0]!.accept()
    await vi.waitFor(() => expect(held).toHaveLength(2))
    expect(findNameField().value).toBe('Rowanna')
    findNameField().blur()
    held[1]!.accept()
    await app.settle()
    findNameField().focus()
    findNameField().blur()
    await app.settle()

    expect(readSentNames()).toEqual(['Rowan', 'Rowanna'])
    expect(findNameField().value).toBe('Rowanna')
  })

  it('does not put the refusal of an older name on a newer typed one', async () => {
    const { app, held } = await openHeld()
    enter(app, 'Rowan')
    await app.settle()
    typeName(app, 'Rowanna')

    held[0]!.refuse()
    await app.settle()

    expect(findNameField().value).toBe('Rowanna')
    expect(findPanel()!.textContent).not.toContain('Rowan cannot be used.')
    await expectToast('Rowan cannot be used.')
  })

  it('says a changed name was not saved when the connection dropped before the panel was closed', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)
    typeName(app, 'Rowan')
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await app.settle()

    await closePanel()

    await expectToast('The new name was not saved. There is no connection.')
    expect(sent).toEqual([])
  })
})

describe('adding someone, the panel’s focus and a late refusal', () => {
  it.each([1280, 390])('focuses the name as Add someone opens, at %i px', async (width) => {
    stubViewport(width)
    const app = await open()

    await openPanel(app, 'add')

    await app.settle()
    await new Promise((done) => setTimeout(done, 20))
    expect(document.activeElement).toBe(findPanel()!.querySelector('input[data-eater-add-name]'))
  })

  it('says as a toast that the name was refused when Add someone was closed before the answer', async () => {
    let refuse = () => {}
    const app = await open({
      [`POST ${base}/eaters`]: () => new Promise<Response>((answer) => (refuse = () => answer(makeProblemResponse(400, 'eater-name-invalid', 'Someone is already called Juno.')))),
    })
    await addNamed(app, 'Juno')
    await app.settle()

    clickElement(findPanelFrame()!.querySelector('[data-eater-add-cancel]'))
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    refuse()

    await expectToast('Someone is already called Juno.')
  })
})

describe('adding someone while the list is not there yet', () => {
  const listed = () => Response.json(sorted(eaters))

  async function openAdding(first: () => Response | Promise<Response>) {
    let reads = 0
    const app = await mountRoutedApp(
      '/account',
      {
        'GET /api/auth/me': () => Response.json(cook),
        'GET /api/households': () => Response.json([household]),
        [`GET ${base}/eaters`]: () => (++reads === 1 ? first() : listed()),
        [`POST ${base}/eaters`]: async (request) => {
          const added = makeEater(newId, String((await request.json()).name))
          eaters = [...eaters, added]
          return Response.json(added, { status: 201 })
        },
      },
      true,
    )
    mounted = app
    await vi.waitFor(() => expect(app.root.querySelector('[data-account-opens="add"]')).not.toBeNull())
    return app
  }

  it('shows everyone the server has when the list could not be read before', async () => {
    const app = await openAdding(() => Response.error())
    await vi.waitFor(() => expect(app.root.querySelector('[data-eaters-load-failed]')).not.toBeNull())

    await addNamed(app, 'Juno')

    await vi.waitFor(() => expect(names(app)).toEqual(['Cook', 'Juno', 'Robin']))
    await vi.waitFor(() => expect(findPanel()?.getAttribute('data-panel')).toBe(`person:${newId}`))
  })

  it('keeps the person added, and their panel open, when an older read is answered afterwards', async () => {
    const older = Response.json(sorted(eaters))
    let release = () => {}
    const app = await openAdding(() => new Promise<Response>((resolve) => (release = () => resolve(older))))

    await addNamed(app, 'Juno')
    await vi.waitFor(() => expect(findPanel()?.getAttribute('data-panel')).toBe(`person:${newId}`))
    release()
    await app.settle()

    expect(names(app)).toEqual(['Cook', 'Juno', 'Robin'])
    expect(findPanel()?.getAttribute('data-panel')).toBe(`person:${newId}`)
  })
})

describe('the name field', () => {
  const refuseBad: Answer = async (request) => {
    const body = await request.json()
    sent.push({ method: 'PUT', path: `/eaters/${robin}`, body })
    if (body.name === 'Bad') return makeProblemResponse(400, 'eater-name-invalid', 'That name cannot be used.')
    eaters = eaters.map((e) => (e.id === robin ? { ...e, name: String(body.name) } : e))
    return Response.json(eaters.find((e) => e.id === robin))
  }
  const enter = async (app: Mounted, name: string) => {
    typeName(app, name)
    pressKey(findNameField(), 'Enter')
    await app.settle()
  }

  it('asks the server again about a refused name once another has been saved', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: refuseBad })
    await openPanel(app, `person:${robin}`)

    await enter(app, 'Bad')
    await enter(app, 'Good')
    await enter(app, 'Bad')

    await vi.waitFor(() => expect(sent).toHaveLength(3))
    await vi.waitFor(() => expect(readText(findPanel())).toContain('That name cannot be used.'))
  })

  it('does not save on the Enter that confirms what an input method composed', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)
    typeName(app, 'Rowan')

    findNameField().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true, cancelable: true }))
    await app.settle()

    expect(sent).toEqual([])
  })

  it('goes back to the name being sent on Escape, not the older one', async () => {
    const app = await open({ [`PUT ${base}/eaters/${robin}`]: () => new Promise<Response>(() => undefined) })
    await openPanel(app, `person:${robin}`)
    await enter(app, 'Rowan')
    typeName(app, 'Rowanna')
    await app.settle()

    pressKey(findNameField(), 'Escape')
    await app.settle()

    expect(findNameField().value).toBe('Rowan')
  })
})
