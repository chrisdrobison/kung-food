import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterFoodDetail, EaterDetail, KnownFoodDetail } from '@/api'
import { closePanel, findOpener, findPanel, openPanel } from '@/test/accountPage'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const sam = '7d6b0b1e-0000-4000-8000-000000000001'
const robin = '7d6b0b1e-0000-4000-8000-000000000002'

const makeFood = (id: string, name: string): KnownFoodDetail => ({ id, name, category: 'Vegetable', aisle: 'Produce', scaleMode: 'linear' })
const makeKept = (id: string, name: string, kind: 'Allergy' | 'Avoids'): EaterFoodDetail => ({ food: id, name, kind })
const makeEater = (id: string, name: string, foods: EaterFoodDetail[] = []): EaterDetail => ({ id, name, hasLogin: id === sam, dietaryFlags: [], foods })

const catalogue: Record<string, KnownFoodDetail[]> = {
  scallion: [makeFood('green-onion', 'Green onion')],
  pea: [makeFood('pea', 'Pea'), makeFood('peanut', 'Peanut')],
  sesame: [makeFood('sesame', 'Sesame')],
  cashew: [makeFood('cashew', 'Cashew')],
}
const foodNames: Record<string, string> = { peanut: 'Peanut', 'green-onion': 'Green onion', pea: 'Pea', sesame: 'Sesame', cashew: 'Cashew' }

type Answer = (request: Request) => Response | Promise<Response>
type Sent = { eaterId: string; path: 'foods' | 'name'; body: { foods?: { food: string; kind: string }[]; name?: string } }

let eaters: EaterDetail[]
let sent: Sent[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

async function saveFoods(id: string, request: Request) {
  const body = await request.json()
  sent.push({ eaterId: id, path: 'foods', body })
  const next = { ...eaters.find((e) => e.id === id)!, foods: (body.foods as { food: string; kind: 'Allergy' | 'Avoids' }[]).map((f) => makeKept(f.food, foodNames[f.food] ?? f.food, f.kind)) }
  eaters = eaters.map((other) => (other.id === id ? next : other))
  return Response.json(next)
}

async function saveName(id: string, request: Request) {
  const body = await request.json()
  sent.push({ eaterId: id, path: 'name', body })
  const next = { ...eaters.find((e) => e.id === id)!, name: String(body.name) }
  eaters = eaters.map((other) => (other.id === id ? next : other))
  return Response.json(next)
}

async function open(extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/eaters`]: () => Response.json(eaters),
    [`GET ${base}/foods`]: (request) => Response.json(catalogue[new URL(request.url).searchParams.get('q')!] ?? []),
    ...Object.fromEntries(
      [sam, robin].flatMap((id) => [
        [`PUT ${base}/eaters/${id}/foods`, (request: Request) => saveFoods(id, request)],
        [`PUT ${base}/eaters/${id}`, (request: Request) => saveName(id, request)],
      ]),
    ),
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  mounted = app
  await vi.waitFor(() => expect(app.root.querySelector('[data-eater]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const readChips = () => [...findPanel()!.querySelectorAll<HTMLElement>('[data-eater-food]')].map((chip) => [chip.getAttribute('data-food'), chip.getAttribute('data-kind')])
const summary = (app: Mounted, id: string) => [...findOpener(app, `person:${id}`)!.querySelectorAll('[data-eater-foods-summary] > span')].map(readText)
const findSearch = () => findPanel()!.querySelector<HTMLInputElement>('input[type="search"]')
const findRemove = (food: string) => findPanel()!.querySelector<HTMLButtonElement>(`[data-eater-food][data-food="${food}"] [data-eater-food-remove]`)!

async function search(app: Mounted, value: string) {
  app.type(findSearch()!, value)
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-eater-food-result], [data-eater-food-nothing]')).not.toBeNull())
}

const findResult = (food: string, kind: 'allergy' | 'avoids') =>
  findPanel()!.querySelector<HTMLButtonElement>(`[data-eater-food-result][data-food="${food}"] [data-eater-food-add-${kind}]`)!

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
  eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', [makeKept('sesame', 'Sesame', 'Allergy')])]
})
afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the foods someone does not eat, in their panel', () => {
  it('shows each list, “None” when empty, and the sentence about warnings', async () => {
    const app = await open()

    await openPanel(app, `person:${robin}`)

    expect(readChips()).toEqual([['sesame', 'Allergy']])
    expect(findRemove('sesame').getAttribute('aria-label')).toBe('Remove Sesame for Robin')
    expect(readText(findPanel()!.querySelector('[data-eater-allergies]'))).toContain('Allergies')
    expect([...findPanel()!.querySelector('[data-eater-avoids]')!.children].map(readText)).toEqual(['Does not eat', 'None'])
    expect(findSearch()!.getAttribute('placeholder')).toBe('Try walnuts')
    expect(readText(findPanel())).toContain('Recipes with these foods show a warning.')
  })

  it('searches the catalogue by any name and adds the food, then empties the field and keeps the focus there', async () => {
    const app = await open()
    await openPanel(app, `person:${sam}`)

    await search(app, 'scallion')
    expect(readText(findPanel()!.querySelector('[data-eater-food-result]'))).toContain('Green onion')
    expect(findResult('green-onion', 'allergy').getAttribute('aria-label')).toBe('Add Green onion for Cook as an allergy')
    findResult('green-onion', 'avoids').click()
    await vi.waitFor(() => expect(readChips()).toEqual([['green-onion', 'Avoids']]))

    expect(sent).toEqual([{ eaterId: sam, path: 'foods', body: { foods: [{ food: 'green-onion', kind: 'Avoids' }] } }])
    await vi.waitFor(() => expect(findSearch()!.value).toBe(''))
    expect(document.activeElement).toBe(findSearch())
    expect(summary(app, sam)).toEqual(['Does not eat green onion'])
  })

  it('finds a food already kept, with the button for its list off, and moves it with the other', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    await search(app, 'sesame')
    expect(findResult('sesame', 'allergy').disabled).toBe(true)
    expect(findResult('sesame', 'avoids').disabled).toBe(false)
    findResult('sesame', 'avoids').click()

    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Avoids']]))
    expect(sent.map((s) => s.body)).toEqual([{ foods: [{ food: 'sesame', kind: 'Avoids' }] }])
    expect(summary(app, robin)).toEqual(['Does not eat sesame'])
  })

  it('says when the catalogue has no food by that name', async () => {
    const app = await open()
    await openPanel(app, `person:${sam}`)

    await search(app, 'zzz')

    expect(readText(findPanel()!.querySelector('[data-eater-food-nothing]'))).toBe('The catalogue has no food by that name.')
  })

  it('takes a food off at once, and Undo brings it back as it was, keeping what was added since', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()
    await vi.waitFor(() => expect(readChips()).toEqual([]))
    expect(summary(app, robin)).toEqual(['Eats everything'])
    await search(app, 'cashew')
    findResult('cashew', 'avoids').click()
    await vi.waitFor(() => expect(readChips()).toEqual([['cashew', 'Avoids']]))
    await pressUndo()

    await vi.waitFor(() => expect(sent.at(-1)!.body.foods).toEqual([{ food: 'cashew', kind: 'Avoids' }, { food: 'sesame', kind: 'Allergy' }]))
    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Allergy'], ['cashew', 'Avoids']]))
  })

  it('says why when an Undo does not work', async () => {
    let calls = 0
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: (request) =>
        ++calls === 1 ? saveFoods(robin, request) : makeProblemResponse(400, 'eater-foods-invalid', 'The catalogue has no food with that id.'),
    })
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()
    await vi.waitFor(() => expect(readChips()).toEqual([]))
    await pressUndo()

    await vi.waitFor(() => expect(readToasts().join(' ')).toContain('The catalogue has no food with that id.'))
    expect(readChips()).toEqual([])
  })

  it('sends a changed name and then the food taken off, one after the other, and keeps both', async () => {
    let answer = () => {}
    const app = await open({
      [`PUT ${base}/eaters/${robin}`]: (request) => new Promise<Response>((resolve) => (answer = () => void saveName(robin, request).then(resolve))),
    })
    await openPanel(app, `person:${robin}`)
    const name = findPanel()!.querySelector<HTMLInputElement>('input[data-eater-name-input]')!

    name.focus()
    app.type(name, 'Rowan')
    name.blur()
    findRemove('sesame').click()
    await app.settle()
    expect(sent).toEqual([])
    answer()

    await vi.waitFor(() => expect(sent.map((s) => s.path)).toEqual(['name', 'foods']))
    expect(sent[1]!.body).toEqual({ foods: [] })
    await vi.waitFor(() => expect(readChips()).toEqual([]))
    expect(name.value).toBe('Rowan')
  })

  it('computes each change from the newest answer, so a second food pressed before the first is answered is not lost', async () => {
    eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', [makeKept('sesame', 'Sesame', 'Allergy'), makeKept('pea', 'Pea', 'Avoids')])]
    const app = await open()
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()
    findRemove('pea').click()

    await vi.waitFor(() => expect(sent.map((s) => s.body.foods)).toEqual([[{ food: 'pea', kind: 'Avoids' }], []]))
    await vi.waitFor(() => expect(readChips()).toEqual([]))
  })

  it('stops offering the search at fifty foods and says why', async () => {
    eaters = [makeEater(sam, 'Cook', Array.from({ length: 50 }, (_, at) => makeKept(`food-${at}`, `Food ${at}`, 'Avoids'))), makeEater(robin, 'Robin')]
    const app = await open()

    await openPanel(app, `person:${sam}`)

    expect(readText(findPanel()!.querySelector('[data-eater-foods-full]'))).toBe('Cook has 50 foods, the most allowed. Remove one to add another.')
    expect(findSearch()).toBeNull()
  })

  it('shows the page and the panel as the server has them and says why when a change is refused', async () => {
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: () => makeProblemResponse(400, 'eater-foods-invalid', 'The catalogue has no food with that id.'),
    })
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()

    await expectToast('Could not change the foods Robin does not eat')
    expect(readToasts()[0]).toContain('The catalogue has no food with that id.')
    expect(readChips()).toEqual([['sesame', 'Allergy']])
    expect(summary(app, robin)).toEqual(['Allergic to sesame'])
  })

  it('says on the page what the server refused when the panel was closed before the answer', async () => {
    let refuse = () => {}
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: () =>
        new Promise<Response>((answer) => (refuse = () => answer(makeProblemResponse(400, 'eater-foods-invalid', 'The catalogue has no food with that id.')))),
    })
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()
    await app.settle()
    await closePanel()
    refuse()

    await expectToast('Could not change the foods Robin does not eat')
  })

  it('can be read offline, and says why it cannot be changed', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openPanel(app, `person:${sam}`)

    expect(readText(findPanel()!.querySelector('[data-eaters-offline]'))).toBe('Changing the foods someone does not eat needs a connection.')
    expect(findSearch()).toBeNull()
    await openPanel(app, `person:${robin}`)
    expect(findRemove('sesame').disabled).toBe(true)
  })

  it('says why to list the people you cook for behind the info button', async () => {
    const app = await open()

    const about = app.root.querySelector<HTMLElement>('[data-eaters-about]')!
    expect(about.getAttribute('aria-label')).toBe('About who you cook for')
    clickElement(about)

    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const words = readText(document.body.querySelector('[data-info-content]'))
    expect(words).toContain('Tell Kung Food who you cook for, so it can warn you about their allergies and suggest meals they like.')
    expect(words).not.toContain('menu')
  })
})

describe('taking a food back, and where focus goes', () => {
  it('brings the food back on its old list when it was added again with the other kind', async () => {
    const app = await open()
    await openPanel(app, `person:${robin}`)
    findRemove('sesame').click()
    await vi.waitFor(() => expect(readChips()).toEqual([]))
    await search(app, 'sesame')
    findResult('sesame', 'avoids').click()
    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Avoids']]))

    await pressUndo()

    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Allergy']]))
  })

  it('says the person is no longer listed, not “Undone.”, when they were removed since', async () => {
    const app = await open({
      [`DELETE ${base}/eaters/${robin}`]: () => {
        eaters = eaters.filter((e) => e.id !== robin)
        return new Response(null, { status: 204 })
      },
    })
    await openPanel(app, `person:${robin}`)
    findRemove('sesame').click()
    await vi.waitFor(() => expect(readChips()).toEqual([]))
    clickElement(document.body.querySelector('[data-eater-remove]'))
    await vi.waitFor(() => expect(document.body.querySelector('[data-eater-remove-yes]')).not.toBeNull())
    clickElement(document.body.querySelector('[data-eater-remove-yes]'))
    await vi.waitFor(() => expect(findOpener(app, `person:${robin}`)).toBeNull())

    await pressUndo()

    await vi.waitFor(() => expect(readToasts().join(' ')).toContain('Robin is no longer listed here.'))
    expect(readToasts().join(' ')).not.toContain('Undone.')
  })

  it('puts focus on the next chip’s × after one is taken off', async () => {
    eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', [makeKept('sesame', 'Sesame', 'Allergy'), makeKept('pea', 'Pea', 'Avoids')])]
    const app = await open()
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').focus()
    findRemove('sesame').click()

    await vi.waitFor(() => expect(readChips()).toEqual([['pea', 'Avoids']]))
    await vi.waitFor(() => expect(document.activeElement).toBe(findRemove('pea')))
  })

  it('puts focus on the next chip as drawn when allergies and other foods are mixed', async () => {
    eaters = [makeEater(robin, 'Robin', [makeKept('cashew', 'Cashew', 'Avoids'), makeKept('pea', 'Pea', 'Allergy'), makeKept('peanut', 'Peanut', 'Avoids'), makeKept('sesame', 'Sesame', 'Allergy')])]
    const app = await open()
    await openPanel(app, `person:${robin}`)

    findRemove('pea').focus()
    findRemove('pea').click()

    await vi.waitFor(() => expect(readChips()).toHaveLength(3))
    await vi.waitFor(() => expect(document.activeElement).toBe(findRemove('sesame')))
  })

  it('puts focus on the last chip’s × when the fiftieth food takes the search away', async () => {
    eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', Array.from({ length: 49 }, (_, at) => makeKept(`food-${at}`, `Food ${at}`, 'Avoids')))]
    const app = await open()
    await openPanel(app, `person:${robin}`)
    await search(app, 'cashew')

    findResult('cashew', 'avoids').focus()
    findResult('cashew', 'avoids').click()

    await vi.waitFor(() => expect(findSearch()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findRemove('cashew')))
  })
})

describe('focus and Undo after a chip’s ×', () => {
  it.each([1280, 390])('puts focus on the next × when Reka has moved it to the panel, at %i px', async (width) => {
    stubViewport(width)
    eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', [makeKept('sesame', 'Sesame', 'Allergy'), makeKept('pea', 'Pea', 'Avoids')])]
    let answer = () => {}
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: (request) => new Promise<Response>((resolve) => (answer = () => void saveFoods(robin, request).then(resolve))),
    })
    await openPanel(app, `person:${robin}`)
    findRemove('sesame').focus()
    findRemove('sesame').click()
    await app.settle()
    findPanel()!.closest<HTMLElement>('[role="dialog"]')!.focus()

    answer()

    await vi.waitFor(() => expect(document.activeElement).toBe(findRemove('pea')))
  })

  it('brings back the kind that was really removed, not the one still drawn', async () => {
    const held: (() => void)[] = []
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: (request) => new Promise<Response>((resolve) => held.push(() => void saveFoods(robin, request).then(resolve))),
    })
    await openPanel(app, `person:${robin}`)
    await search(app, 'sesame')
    findResult('sesame', 'avoids').click()
    await app.settle()
    findRemove('sesame').click()
    await app.settle()
    held[0]!()
    await vi.waitFor(() => expect(held).toHaveLength(2))
    held[1]!()

    await pressUndo()
    await vi.waitFor(() => expect(held).toHaveLength(3))
    held[2]!()

    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Avoids']]))
  })

  it('still sends the next change after one is refused', async () => {
    eaters = [makeEater(sam, 'Cook'), makeEater(robin, 'Robin', [makeKept('sesame', 'Sesame', 'Allergy'), makeKept('pea', 'Pea', 'Avoids')])]
    let calls = 0
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: (request) =>
        ++calls === 1 ? makeProblemResponse(400, 'eater-foods-invalid', 'No.') : saveFoods(robin, request),
    })
    await openPanel(app, `person:${robin}`)

    findRemove('sesame').click()
    findRemove('pea').click()

    await vi.waitFor(() => expect(readChips()).toEqual([['sesame', 'Allergy']]))
    expect(calls).toBe(2)
  })
})
