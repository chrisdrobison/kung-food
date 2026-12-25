import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { findOpener, findPanel, openPanel } from '@/test/accountPage'
import { clickElement, readText } from '@/test/queries'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const ownId = '11111111-0000-4000-8000-00000000000a'
const joinedId = '11111111-0000-4000-8000-00000000000b'
const own = { ...household, id: ownId, name: 'Casey household', role: 'Owner' }
const joined = { ...household, id: joinedId, name: 'Alex household', role: 'Member' }

const makeEater = (id: string, name: string): EaterDetail => ({ id, name, hasLogin: false, dietaryFlags: [], foods: [] })
const eaters: Record<string, EaterDetail[]> = {
  [ownId]: [makeEater('e1', 'Casey Jr')],
  [joinedId]: [makeEater('e2', 'Alex Jr')],
}

let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void }[] = []

async function open(households: object[] = [own, joined], path = '/account', extra: Record<string, () => Response | Promise<Response>> = {}) {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json(households),
      [`GET /api/households/${ownId}/eaters`]: () => Response.json(eaters[ownId]),
      [`GET /api/households/${joinedId}/eaters`]: () => Response.json(eaters[joinedId]),
      [`GET /api/households/${ownId}/recipes`]: () => Response.json([]),
      [`GET /api/households/${joinedId}/recipes`]: () => Response.json([]),
      ...Object.fromEntries(
        [ownId, joinedId].flatMap((id) => [
          [`GET /api/households/${id}/access-tokens`, () => Response.json([])],
          [`GET /api/households/${id}/storage`, () => Response.json({ bytes: id === ownId ? 1_048_576 : 2_097_152, quotaBytes: null })],
          [
            `GET /api/households/${id}/model-usage`,
            () => Response.json({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: id === ownId ? 1 : 2, capUsd: 5, calls: 1, resetsAt: '2027-01-01T00:00:00Z' }),
          ],
          [`GET /api/households/${id}/invitations`, () => Response.json([])],
        ]),
      ),
      'GET /api/oauth/connections': () => Response.json([]),
      ...extra,
    },
    true,
  )
  mounted.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const readValue = (app: Mounted, row: string) => readText(app.root.querySelector(`[data-account-row="${row}"] [data-row-value]`))
const nameShown = (app: Mounted) => readValue(app, 'household')
const chooser = () => findPanel()?.querySelector<HTMLElement>('[data-household-choose]') ?? null
const findChoices = () => [...chooser()!.querySelectorAll<HTMLButtonElement>('[role="radio"]')]
const choose = (id: string) => clickElement(chooser()!.querySelector(`[data-value="${id}"]`))

async function openChooser(households?: object[], extra?: Record<string, () => Response | Promise<Response>>) {
  const app = await open(households, '/account', extra)
  await openPanel(app, 'household')
  await vi.waitFor(() => expect(chooser()).not.toBeNull())
  return app
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
  browser.restore()
})

describe('choosing the household, on the account page', () => {
  it('shows a member of one household no chooser', async () => {
    const app = await open([own])
    await openPanel(app, 'household')

    await vi.waitFor(() => expect(nameShown(app)).toBe('Casey household'))
    expect(chooser()).toBeNull()
  })

  it('offers a member of two one row for each and lets them switch, announcing it', async () => {
    const app = await openChooser()
    const start = nameShown(app)
    const other = start === own.name ? joined : own

    expect(findChoices().map(readText).sort()).toEqual([joined.name, own.name])
    expect(chooser()!.getAttribute('aria-label')).toBe('Switch household')
    choose(other.id)

    await vi.waitFor(() => expect(nameShown(app)).toBe(other.name))
    expect(chooser()!.querySelector('[aria-checked="true"]')!.getAttribute('data-value')).toBe(other.id)
    expect(readText(findPanel()!.querySelector('[data-household-announcement]'))).toBe(`You are now in ${other.name}.`)
  })

  it('reads the people, the tokens, the storage and the usage again for the chosen household', async () => {
    const app = await openChooser([own, joined], {})
    choose(ownId)
    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('1 MB'))
    app.requests.length = 0

    choose(joinedId)

    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('2 MB'))
    expect(readValue(app, 'usage')).toBe('$2.00 of $5.00')
    await vi.waitFor(() => expect(app.root.textContent).toContain('Alex Jr'))
    expect(app.root.textContent).not.toContain('Casey Jr')
    const paths = app.requests.map((r) => new URL(r.url).pathname)
    expect(paths).toEqual(expect.arrayContaining(['eaters', 'access-tokens', 'storage', 'model-usage'].map((part) => `/api/households/${joinedId}/${part}`)))
    expect(paths).not.toContain('/api/oauth/connections')
  })

  it('never shows an answer for the household before the switch', async () => {
    let late = () => {}
    const app = await openChooser([own, joined], {
      [`GET /api/households/${ownId}/storage`]: () =>
        new Promise<Response>((answer) => (late = () => answer(Response.json({ bytes: 1_048_576, quotaBytes: null })))),
    })
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(own.name))
    choose(joinedId)
    await vi.waitFor(() => expect(readValue(app, 'storage')).toBe('2 MB'))

    late()
    await app.settle()

    expect(readValue(app, 'storage')).toBe('2 MB')
  })

  it('drops a token just made', async () => {
    const made = { id: 't9', name: 'Laptop', createdAt: '2026-12-16T10:00:00Z', permissions: [] }
    const app = await openChooser([own, joined], {
      [`POST /api/households/${ownId}/access-tokens`]: () => Response.json({ ...made, secret: 'kf_secret' }, { status: 201 }),
    })
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(own.name))
    await openPanel(app, 'apps')
    clickElement(findPanel()!.querySelector('[data-mcp-token-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-make-open]')).not.toBeNull())
    clickElement(findPanel()!.querySelector('[data-mcp-make-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-name]')).not.toBeNull())
    app.type(findPanel()!.querySelector<HTMLInputElement>('[data-mcp-name]')!, 'Laptop')
    clickElement(document.body.querySelector('[data-mcp-make-button]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-token]')).not.toBeNull())

    await openPanel(app, 'household')
    choose(joinedId)
    await vi.waitFor(() => expect(nameShown(app)).toBe(joined.name))
    await openPanel(app, 'apps')

    expect(findPanel()!.querySelector('[data-mcp-token]')).toBeNull()
  })

  it('closes a person’s panel when the household changes under it', async () => {
    const app = await open([own, joined])
    await vi.waitFor(() => expect(findOpener(app, 'person:e1') ?? findOpener(app, 'person:e2')).not.toBeNull())
    const id = findOpener(app, 'person:e1') ? 'e1' : 'e2'
    await openPanel(app, `person:${id}`)

    await useHouseholdStore().choose(id === 'e1' ? joinedId : ownId)

    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  it('is still the chosen household when the app is opened again', async () => {
    const first = await openChooser()
    choose(ownId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(own.name))
    first.stop()
    first.unmount()
    mounted = []

    const again = await open()
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))
  })

  it('falls back to a household the account is in when the chosen one is gone', async () => {
    const first = await openChooser()
    choose(joinedId)
    await vi.waitFor(() => expect(nameShown(first)).toBe(joined.name))
    first.stop()
    first.unmount()
    mounted = []

    const again = await open([own])
    await vi.waitFor(() => expect(nameShown(again)).toBe(own.name))
    await openPanel(again, 'household')

    expect(chooser()).toBeNull()
  })

  it('has a suspended household off in the chooser with the admin’s sentence', async () => {
    const sentence = "This household is suspended by the server's admin."
    const app = await openChooser([own, { ...joined, suspended: true }])

    const option = findChoices().find((choice) => choice.getAttribute('data-value') === joinedId)!
    expect(option.disabled).toBe(true)
    expect(readText(option)).toBe(`${joined.name}: ${sentence}`)
    expect(nameShown(app)).toBe(own.name)
  })

  it('lets the other household be chosen when the one in use has been suspended', async () => {
    const app = await openChooser([{ ...own, suspended: true }, joined, { ...own, id: 'third', name: 'Cabin' }])

    expect(nameShown(app)).not.toBe(own.name)
    const other = nameShown(app) === joined.name ? 'third' : joinedId
    expect(chooser()!.querySelector<HTMLButtonElement>(`[data-value="${other}"]`)!.disabled).toBe(false)
  })
})

describe('a household suspended by the server’s admin', () => {
  it('shows its sentence in place of the app, with the account link still there, when it is the only household', async () => {
    const app = await open([{ ...own, suspended: true }], '/recipes')

    await vi.waitFor(() => expect(app.root.querySelector('[data-household-suspended]')).not.toBeNull())

    expect(app.root.querySelector('[data-household-suspended]')?.textContent?.trim()).toBe("This household is suspended by the server's admin.")
    expect(app.root.querySelector('a[href="/account"]')).not.toBeNull()
  })

  it('opens the household that is not suspended and shows the app', async () => {
    const app = await open([{ ...own, suspended: true }, joined], '/recipes')

    await vi.waitFor(() => expect(app.requests.some((r) => new URL(r.url).pathname === `/api/households/${joinedId}/recipes`)).toBe(true))

    expect(app.root.querySelector('[data-household-suspended]')).toBeNull()
  })
})

describe('what was on its way when the household was switched', () => {
  const sesame = { food: 'sesame', name: 'Sesame', kind: 'Allergy' }
  const pea = { food: 'pea', name: 'Pea', kind: 'Avoids' }
  const bothOwned = [own, { ...joined, role: 'Owner' }]

  function hold() {
    const held: ((response: Response) => void)[] = []
    const answer = () => new Promise<Response>((resolve) => held.push(resolve)) as Promise<Response>
    return { held, answer }
  }

  async function openOwn(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
    const app = await open(bothOwned, '/account', extra as Record<string, () => Response | Promise<Response>>)
    await vi.waitFor(() => expect(app.root.querySelector('[data-eater]')).not.toBeNull())
    await useHouseholdStore().choose(ownId)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Casey Jr'))
    return app
  }

  async function switchHousehold(app: Mounted) {
    await useHouseholdStore().choose(joinedId)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Alex Jr'))
  }

  it('does not list the changed person in the new household, and builds a waiting change on the answer before it', async () => {
    const sent: unknown[] = []
    const { held, answer } = hold()
    const person = { ...eaters[ownId]![0]!, foods: [sesame, pea] }
    const app = await openOwn({
      [`GET /api/households/${ownId}/eaters`]: () => Response.json([person]),
      [`PUT /api/households/${ownId}/eaters/e1/foods`]: async (request) => {
        sent.push((await request.json()).foods.map((f: { food: string }) => f.food))
        return answer()
      },
    })
    await openPanel(app, 'person:e1')
    const press = (food: string) => clickElement(findPanel()!.querySelector(`[data-food="${food}"] [data-eater-food-remove]`))
    press('sesame')
    press('pea')
    await app.settle()

    await switchHousehold(app)
    held[0]!(Response.json({ ...person, foods: [pea] }))
    await vi.waitFor(() => expect(held).toHaveLength(2))
    held[1]!(Response.json({ ...person, foods: [] }))
    await app.settle()

    expect(sent).toEqual([['pea'], []])
    expect([...app.root.querySelectorAll('[data-eater-name]')].map(readText)).toEqual(['Alex Jr'])
  })

  it('does not list a person added to the household before', async () => {
    const { held, answer } = hold()
    const app = await openOwn({ [`POST /api/households/${ownId}/eaters`]: answer })
    await openPanel(app, 'add')
    app.type(findPanel()!.querySelector<HTMLInputElement>('[data-eater-add-name]')!, 'Juno')
    clickElement(document.body.querySelector('[data-eater-add]'))
    await vi.waitFor(() => expect(held).toHaveLength(1))

    await switchHousehold(app)
    held[0]!(Response.json(makeEater('e9', 'Juno'), { status: 201 }))
    await app.settle()

    expect(app.root.textContent).not.toContain('Juno')
  })

  it('never shows a token that was still being made', async () => {
    const { held, answer } = hold()
    const app = await openOwn({ [`POST /api/households/${ownId}/access-tokens`]: answer })
    await openPanel(app, 'apps')
    clickElement(findPanel()!.querySelector('[data-mcp-token-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-make-open]')).not.toBeNull())
    clickElement(findPanel()!.querySelector('[data-mcp-make-open]'))
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-mcp-name]')).not.toBeNull())
    app.type(findPanel()!.querySelector<HTMLInputElement>('[data-mcp-name]')!, 'Laptop')
    clickElement(document.body.querySelector('[data-mcp-make-button]'))
    await vi.waitFor(() => expect(held).toHaveLength(1))

    await switchHousehold(app)
    held[0]!(Response.json({ id: 't9', name: 'Laptop', createdAt: '2026-12-16T10:00:00Z', permissions: [], secret: 'kf_secret' }, { status: 201 }))
    await app.settle()
    await openPanel(app, 'data')
    await openPanel(app, 'apps')

    expect(findPanel()!.querySelector('[data-mcp-token]')).toBeNull()
  })

  async function makeLink(app: Mounted) {
    await openPanel(app, 'household')
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-invitation-make]')).not.toBeNull())
    clickElement(findPanel()!.querySelector('[data-invitation-make]'))
  }

  const made = () => Response.json({ id: 'i4', token: 'dG9rZW4', expiresAt: '2026-12-26T10:00:00Z' }, { status: 201 })

  it('does not show a link that was still being made', async () => {
    const { held, answer } = hold()
    const app = await openOwn({ [`POST /api/households/${ownId}/invitations`]: answer })
    await makeLink(app)
    await vi.waitFor(() => expect(held).toHaveLength(1))

    await switchHousehold(app)
    held[0]!(made())
    await app.settle()

    expect(findPanel()!.querySelector('[data-invitation-link]')).toBeNull()
  })

  it('does not show a link already made', async () => {
    const app = await openOwn({ [`POST /api/households/${ownId}/invitations`]: made })
    await makeLink(app)
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-invitation-link]')).not.toBeNull())

    await switchHousehold(app)
    await app.settle()

    expect(findPanel()!.querySelector('[data-invitation-link]')).toBeNull()
  })

  it('forgets the archive restore of the household before', async () => {
    const running = { id: 'r1', state: 'Running', startedAt: '2026-12-10T10:00:00Z', recipesTotal: 3, recipesDone: 1, fileName: 'kung-food.zip', summary: null }
    const app = await openOwn({
      [`GET /api/households/${ownId}/archive-restores`]: () => Response.json([running]),
      [`GET /api/households/${ownId}/archive-restores/r1`]: () => Response.json(running),
      [`GET /api/households/${joinedId}/archive-restores`]: () => Response.json([]),
    })
    await openPanel(app, 'data')
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-progress]')).not.toBeNull())

    await switchHousehold(app)
    await app.settle()

    expect(findPanel()!.querySelector('[data-archive-progress]')).toBeNull()
  })
})

describe('switching away and back while a change is on its way', () => {
  const walnut = { id: 'walnut', name: 'Walnut', category: 'Nut', aisle: 'Baking', scaleMode: 'linear' }
  const sesame = { ...walnut, id: 'sesame', name: 'Sesame' }

  async function openOwn(extra: Record<string, (request: Request) => Response | Promise<Response>>) {
    const app = await open([own, { ...joined, role: 'Owner' }], '/account', extra as Record<string, () => Response | Promise<Response>>)
    await vi.waitFor(() => expect(app.root.querySelector('[data-eater]')).not.toBeNull())
    await useHouseholdStore().choose(ownId)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Casey Jr'))
    return app
  }

  async function goTo(app: Mounted, id: string) {
    await useHouseholdStore().choose(id)
    await vi.waitFor(() => expect(app.root.textContent).toContain(id === ownId ? 'Casey Jr' : 'Alex Jr'))
  }

  it('sends both foods when the first is answered after coming back', async () => {
    let person = eaters[ownId]![0]!
    let answerFirst: (() => void) | undefined
    const sent: string[][] = []
    const app = await openOwn({
      [`GET /api/households/${ownId}/eaters`]: () => Response.json([person]),
      [`GET /api/households/${ownId}/foods`]: (request) => Response.json([new URL(request.url).searchParams.get('q') === 'walnut' ? walnut : sesame]),
      [`PUT /api/households/${ownId}/eaters/e1/foods`]: async (request) => {
        const foods = (await request.json()).foods as { food: string; kind: 'Allergy' }[]
        sent.push(foods.map((f) => f.food))
        const apply = () => {
          person = { ...person, foods: foods.map((f) => ({ ...f, name: f.food })) }
          return Response.json(person)
        }
        return sent.length === 1 ? new Promise<Response>((resolve) => (answerFirst = () => resolve(apply()))) : apply()
      },
    })
    const add = async (food: string) => {
      await openPanel(app, 'person:e1')
      app.type(findPanel()!.querySelector<HTMLInputElement>('input[type="search"]')!, food)
      await vi.waitFor(() => expect(findPanel()!.querySelector(`[data-food="${food}"] [data-eater-food-add-allergy]`)).not.toBeNull())
      clickElement(findPanel()!.querySelector(`[data-food="${food}"] [data-eater-food-add-allergy]`))
    }
    await add('walnut')
    await app.settle()
    await goTo(app, joinedId)
    await goTo(app, ownId)

    answerFirst!()
    await app.settle()
    await add('sesame')

    await vi.waitFor(() => expect(sent).toEqual([['walnut'], ['walnut', 'sesame']]))
  })

  async function startUpload(app: Mounted) {
    await openPanel(app, 'data')
    const input = findPanel()!.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    Object.defineProperty(input, 'files', { value: [new File([new Uint8Array(20)], 'mine.zip')], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()
    clickElement(findPanel()!.querySelector('[data-bring-in-archive-start]'))
    await app.settle()
  }

  const running = { id: 'r1', state: 'Running', startedAt: '2026-12-10T10:00:00Z', recipesTotal: 3, recipesDone: 1, fileName: 'mine.zip', summary: null }

  async function openUploading() {
    let answer: (response: Response) => void = () => {}
    const app = await openOwn({
      [`GET /api/households/${ownId}/archive-restores`]: () => Response.json([]),
      [`GET /api/households/${joinedId}/archive-restores`]: () => Response.json([]),
      [`GET /api/households/${ownId}/archive-restores/r1`]: () => Response.json(running),
      [`POST /api/households/${ownId}/archive-restores`]: () => new Promise<Response>((resolve) => (answer = resolve)),
    })
    await startUpload(app)
    return { app, answer: (response: Response) => answer(response) }
  }

  const readSection = () => readText(findPanel()!.querySelector('[data-bring-in-archive-section]'))

  it('shows the upload only for its own household, and its progress once taken after coming back', async () => {
    const { app, answer } = await openUploading()
    await goTo(app, joinedId)
    await openPanel(app, 'data')
    await app.settle()
    expect(readSection()).not.toContain('Sending…')

    await goTo(app, ownId)
    await app.settle()
    expect(readSection()).toContain('mine.zip')
    expect(readSection()).toContain('Sending…')

    answer(Response.json(running, { status: 202 }))

    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-progress]')).not.toBeNull())
    expect(readSection()).not.toContain('Sending…')
  })

  it('does not show an upload taken for one household in the other', async () => {
    const { app, answer } = await openUploading()
    await goTo(app, joinedId)
    await openPanel(app, 'data')

    answer(Response.json(running, { status: 202 }))
    await app.settle()

    expect(findPanel()!.querySelector('[data-archive-summary], [data-archive-progress]')).toBeNull()
  })

  it('says which file was refused when another household is open, and changes nothing there', async () => {
    const { app, answer } = await openUploading()
    await goTo(app, joinedId)
    await openPanel(app, 'data')

    answer(makeProblemResponse(400, 'archive-invalid', 'That zip is not one of ours.'))

    await expectToast('mine.zip')
    expect(readToasts()[0]).toContain('That zip is not one of ours.')
    expect(findPanel()!.querySelector('[data-archive-summary], [data-archive-progress]')).toBeNull()
  })

  it('shows a rename answered while the households were being read again', async () => {
    let name = own.name
    let answerRename = () => {}
    const held: (() => void)[] = []
    let holding = false
    const list = () => [{ ...own, name }, { ...joined, role: 'Owner' }]
    const app = await openOwn({
      'GET /api/households': () => {
        const answer = Response.json(list())
        return holding ? new Promise<Response>((resolve) => held.push(() => resolve(answer))) : answer
      },
      [`PUT /api/households/${ownId}`]: () =>
        new Promise<Response>((resolve) => (answerRename = () => ((name = 'Oak Street'), resolve(Response.json(list()[0]))))),
    })
    await openPanel(app, 'household')
    const field = () => findPanel()!.querySelector<HTMLInputElement>('[data-household-name-input]')!
    await vi.waitFor(() => expect(field()?.value).toBe(own.name))
    field().focus()
    app.type(field(), 'Oak Street')
    field().blur()
    await app.settle()
    holding = true
    choose(joinedId)
    await vi.waitFor(() => expect(held.length).toBeGreaterThan(0))

    answerRename()
    await app.settle()
    holding = false
    held.forEach((release) => release())
    await new Promise((resolve) => setTimeout(resolve, 100))
    await app.settle()

    expect(findChoices().map(readText)).toContain('Oak Street')
  })
})
