import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterFoodDetail, EaterSummary, KnownFoodDetail } from '@/api'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { chooseFromMenu, menuButton } from '@/test/menus'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sam = '7d6b0b1e-0000-4000-8000-000000000001'
const robin = '7d6b0b1e-0000-4000-8000-000000000002'

const food = (id: string, name: string): KnownFoodDetail => ({ id, name, category: 'Vegetable', aisle: 'Produce' })
const kept = (id: string, name: string, kind: 'Allergy' | 'Avoids'): EaterFoodDetail => ({ food: id, name, kind })
const eater = (id: string, name: string, foods: EaterFoodDetail[] = []): EaterSummary => ({ id, name, hasLogin: id === sam, dietaryFlags: [], foods })

let eaters: EaterSummary[]
let sent: { eaterId: string; body: { foods: { food: string; kind: string }[] } }[]
let browser: ReturnType<typeof stubPasskeyBrowser>

async function open(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  const answers = {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/eaters`]: () => Response.json(eaters),
    [`GET ${base}/foods`]: (request: Request) => {
      const q = new URL(request.url).searchParams.get('q')
      return Response.json(
        q === 'scallion' ? [food('green-onion', 'Green onion')] : q === 'pea' ? [food('pea', 'Pea'), food('peanut', 'Peanut')] : [],
      )
    },
    ...Object.fromEntries(
      eaters.map((entry) => [
        `PUT ${base}/eaters/${entry.id}/foods`,
        async (request: Request) => {
          const body = await request.json()
          sent.push({ eaterId: entry.id, body })
          const next = {
            ...entry,
            foods: (body.foods as { food: string; kind: 'Allergy' | 'Avoids' }[]).map((f) => kept(f.food, f.food === 'peanut' ? 'Peanut' : f.food === 'green-onion' ? 'Green onion' : 'Pea', f.kind)),
          }
          eaters = eaters.map((other) => (other.id === entry.id ? next : other))
          return Response.json(next)
        },
      ]),
    ),
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-eater]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const menuOf = (app: Mounted, name: string) => menuButton(app.root, `More for ${name}`)!
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const editor = () => dialog()!.querySelector<HTMLElement>('[data-eater-foods-editor]')!
const rows = () => [...editor().querySelectorAll<HTMLElement>('[data-eater-food]')].map((row) => [row.getAttribute('data-food'), row.getAttribute('data-kind')])
const summary = (app: Mounted, id: string) => text(app.root.querySelector(`[data-eater][data-eater-id="${id}"] [data-eater-foods-summary]`))
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()

async function openFoods(app: Mounted, name: string) {
  await chooseFromMenu(menuOf(app, name), `Foods ${name} does not eat`)
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
}

async function search(value: string) {
  const input = editor().querySelector<HTMLInputElement>('input[type="search"]')!
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(editor().querySelector('[data-eater-food-result], [data-eater-food-nothing]')).not.toBeNull())
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
  eaters = [eater(sam, 'Cook'), eater(robin, 'Robin', [kept('peanut', 'Peanut', 'Allergy')])]
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the foods someone does not eat, on the account page', () => {
  it('shows each person’s foods in their row as one line, and nothing for someone with none', async () => {
    eaters = [eater(sam, 'Cook'), eater(robin, 'Robin', [kept('peanut', 'Peanut', 'Allergy'), kept('cashew', 'Cashew', 'Allergy'), kept('mushroom', 'Mushroom', 'Avoids')])]
    const app = await open()

    expect(summary(app, robin)).toBe('Allergy: peanut, cashew · Does not eat: mushroom')
    expect(summary(app, sam)).toBe('')
    app.stop()
  })

  it('opens a dialog titled for the person, with each food, the kind of each and a button that removes it', async () => {
    const app = await open()

    await openFoods(app, 'Robin')

    expect(dialog()!.querySelector('h2, [role="heading"]')?.textContent).toBe('Foods Robin does not eat')
    expect(rows()).toEqual([['peanut', 'Allergy']])
    expect(editor().querySelector('select')!.value).toBe('Allergy')
    expect(editor().querySelector('[data-eater-food-remove]')!.getAttribute('aria-label')).toBe('Remove Peanut for Robin')
    app.unmount()
    app.stop()
  })

  it('says once under the rows, and again in the dialog, that a missing warning is not a promise, and keeps the other two sentences behind the info button', async () => {
    const app = await open()

    const limits = app.root.querySelectorAll('[data-eaters] [data-conflicts-limit]')
    expect(limits.length).toBe(1)
    expect(text(limits[0])).toBe('No warning is not a promise of safety: only recognised ingredient lines are checked.')

    const about = app.root.querySelector<HTMLElement>('[data-eater-foods-about]')!
    expect(about.getAttribute('aria-label')).toBe('About foods someone does not eat')
    about.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const more = text(document.body.querySelector('[data-info-content]'))
    expect(more).toContain('Each food covers only itself: peanut does not cover peanut butter.')
    expect(more).toContain('left out when Kung Food suggests meals')
    expect(more).not.toContain('is not promised to be safe')
    app.unmount()
    app.stop()
  })

  it('has the safety sentence in the dialog too', async () => {
    const app = await open()

    await openFoods(app, 'Robin')

    expect(text(editor().querySelector('[data-conflicts-limit]'))).toBe('No warning is not a promise of safety: only recognised ingredient lines are checked.')
    app.unmount()
    app.stop()
  })

  it('searches the catalogue by any name and adds the food with the kind chosen, and the row’s line follows at once', async () => {
    const app = await open()

    await openFoods(app, 'Cook')
    await search('scallion')
    expect(text(editor().querySelector('[data-eater-food-result]'))).toContain('Green onion')
    editor().querySelector<HTMLButtonElement>('[data-eater-food-add-avoids]')!.click()
    await vi.waitFor(() => expect(rows()).toEqual([['green-onion', 'Avoids']]))

    expect(sent).toEqual([{ eaterId: sam, body: { foods: [{ food: 'green-onion', kind: 'Avoids' }] } }])
    expect(editor().querySelector('[data-eater-food-result]')).toBeNull()
    expect(summary(app, sam)).toBe('Does not eat: green onion')
    app.unmount()
    app.stop()
  })

  it('keeps the foods already there when it adds one and leaves a food already kept out of the results', async () => {
    const app = await open()

    await openFoods(app, 'Robin')
    await search('pea')
    expect([...editor().querySelectorAll('[data-eater-food-result]')].map((row) => row.getAttribute('data-food'))).toEqual(['pea'])
    editor().querySelector<HTMLButtonElement>('[data-eater-food-add-allergy]')!.click()
    await vi.waitFor(() => expect(rows().length).toBe(2))

    expect(sent[0]!.body.foods).toEqual([
      { food: 'peanut', kind: 'Allergy' },
      { food: 'pea', kind: 'Allergy' },
    ])
    app.unmount()
    app.stop()
  })

  it('says when the catalogue has no food by that name', async () => {
    const app = await open()

    await openFoods(app, 'Cook')
    await search('zzz')

    expect(text(editor().querySelector('[data-eater-food-nothing]'))).toBe('The catalogue has no food by that name.')
    app.unmount()
    app.stop()
  })

  it('changes the kind of a food, sends the whole list and shows the change in the row', async () => {
    const app = await open()

    await openFoods(app, 'Robin')
    const select = editor().querySelector<HTMLSelectElement>('select')!
    select.value = 'Avoids'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    await vi.waitFor(() => expect(rows()).toEqual([['peanut', 'Avoids']]))

    expect(sent).toEqual([{ eaterId: robin, body: { foods: [{ food: 'peanut', kind: 'Avoids' }] } }])
    expect(summary(app, robin)).toBe('Does not eat: peanut')
    app.unmount()
    app.stop()
  })

  it('removes a food and says nothing for an empty list', async () => {
    const app = await open()

    await openFoods(app, 'Robin')
    editor().querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.click()
    await vi.waitFor(() => expect(editor().querySelector('[data-eater-food]')).toBeNull())

    expect(sent).toEqual([{ eaterId: robin, body: { foods: [] } }])
    expect(editor().textContent).not.toContain('No foods are kept')
    expect(summary(app, robin)).toBe('')
    app.unmount()
    app.stop()
  })

  it('names the eater and the food on every control', async () => {
    const app = await open()

    await openFoods(app, 'Robin')
    await search('pea')
    expect(editor().querySelector('[data-eater-food-add-allergy]')!.getAttribute('aria-label')).toBe('Add Pea for Robin as an allergy')
    app.unmount()
    app.stop()
  })

  it('stops offering the search at fifty foods and says why', async () => {
    eaters = [
      eater(sam, 'Cook', Array.from({ length: 50 }, (_, at) => kept(`food-${at}`, `Food ${at}`, 'Avoids'))),
      eater(robin, 'Robin'),
    ]
    const app = await open()

    await openFoods(app, 'Cook')

    expect(text(editor().querySelector('[data-eater-foods-full]'))).toBe('Cook has 50 foods, the most allowed. Remove one to add another.')
    expect(editor().querySelector('input[type="search"]')).toBeNull()
    app.unmount()
    app.stop()
  })

  it('shows what the server refused and keeps the list as it was', async () => {
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: () => problem(400, 'eater-foods-invalid', 'The catalogue has no food with that id.'),
    })

    await openFoods(app, 'Robin')
    editor().querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.click()
    await vi.waitFor(() => expect(editor().querySelector('[data-eater-foods-problem]')).not.toBeNull())

    expect(text(editor().querySelector('[data-eater-foods-problem]'))).toContain('The catalogue has no food with that id.')
    expect(rows()).toEqual([['peanut', 'Allergy']])
    app.unmount()
    app.stop()
  })

  it('says on the page what the server refused when the dialog was closed before the answer', async () => {
    let refuse = () => {}
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: () =>
        new Promise<Response>((answer) => (refuse = () => answer(problem(400, 'eater-foods-invalid', 'The catalogue has no food with that id.')))),
    })

    await openFoods(app, 'Robin')
    editor().querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.click()
    dialog()!.querySelector<HTMLButtonElement>('[data-eater-foods-close]')!.click()
    await vi.waitFor(() => expect(dialog()).toBeNull())
    refuse()

    await vi.waitFor(() => expect(app.root.querySelector('[data-eater-foods-failed]')).not.toBeNull())
    const said = text(app.root.querySelector('[data-eater-foods-failed]'))
    expect(said).toContain('Could not change the foods Robin does not eat')
    expect(said).toContain('The catalogue has no food with that id.')
    app.unmount()
    app.stop()
  })

  it('can be opened and read offline, and says why it cannot be changed', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openFoods(app, 'Robin')

    expect(rows()).toEqual([['peanut', 'Allergy']])
    expect(text(editor().querySelector('[data-eater-foods-offline]'))).toBe('Changing the foods someone does not eat needs a connection.')
    expect(editor().querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.disabled).toBe(true)
    expect(editor().querySelector<HTMLSelectElement>('select')!.disabled).toBe(true)
    expect(editor().querySelector('input[type="search"]')).toBeNull()
    app.unmount()
    app.stop()
  })

  it('closes with Close and puts focus back on the row’s menu button', async () => {
    const app = await open()

    await openFoods(app, 'Robin')
    dialog()!.querySelector<HTMLButtonElement>('[data-eater-foods-close]')!.click()

    await vi.waitFor(() => expect(dialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(menuOf(app, 'Robin')))
    app.stop()
  })
})
