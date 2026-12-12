import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { EaterFoodDetail, EaterSummary, KnownFoodDetail } from '@/api'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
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
  await vi.waitFor(() => expect(app.root.querySelector('[data-eater-foods-editor]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const editor = (app: Mounted, id: string) => app.root.querySelector<HTMLElement>(`[data-eater-foods-editor][data-eater-id="${id}"]`)!
const rows = (app: Mounted, id: string) => [...editor(app, id).querySelectorAll<HTMLElement>('[data-eater-food]')].map((row) => [row.getAttribute('data-food'), row.getAttribute('data-kind')])
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()

async function search(app: Mounted, id: string, value: string) {
  const input = editor(app, id).querySelector<HTMLInputElement>('input[type="search"]')!
  app.type(input, value)
  await vi.waitFor(() => expect(editor(app, id).querySelector('[data-eater-food-result], [data-eater-food-nothing]')).not.toBeNull())
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
  sent = []
  eaters = [eater(sam, 'Cook'), eater(robin, 'Robin', [kept('peanut', 'Peanut', 'Allergy')])]
})
afterEach(() => browser.restore())

describe('the foods someone does not eat, on the account page', () => {
  it('lists each eater with their foods and the kind of each', async () => {
    const app = await open()

    expect(editor(app, sam).querySelector('[data-eater-foods-none]')!.textContent).toContain('No foods are kept for Cook.')
    expect(rows(app, robin)).toEqual([['peanut', 'Allergy']])
    expect(editor(app, robin).querySelector('select')!.value).toBe('Allergy')
    app.stop()
  })

  it('says once, in one sentence, that a missing warning is not a promise, and keeps that a food covers only itself behind the info button', async () => {
    const app = await open()

    const limits = app.root.querySelectorAll('[data-eater-foods] [data-conflicts-limit]')
    expect(limits.length).toBe(1)
    expect(text(limits[0])).toBe('No warning is not a promise of safety: only recognised ingredient lines are checked.')

    const about = app.root.querySelector<HTMLElement>('[data-eater-foods-about]')!
    expect(about.getAttribute('aria-label')).toBe('About foods someone does not eat')
    about.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    const more = text(document.body.querySelector('[data-info-content]'))
    expect(more).toContain('a recipe with no warning is not promised to be safe')
    expect(more).toContain('Each food covers only itself: peanut does not cover peanut butter.')
    expect(more).toContain('left out when Kung Food suggests meals')
    app.unmount()
    app.stop()
  })

  it('searches the catalogue by any name and adds the food with the kind chosen', async () => {
    const app = await open()

    await search(app, sam, 'scallion')
    expect(text(editor(app, sam).querySelector('[data-eater-food-result]'))).toContain('Green onion')
    editor(app, sam).querySelector<HTMLButtonElement>('[data-eater-food-add-avoids]')!.click()
    await vi.waitFor(() => expect(rows(app, sam)).toEqual([['green-onion', 'Avoids']]))

    expect(sent).toEqual([{ eaterId: sam, body: { foods: [{ food: 'green-onion', kind: 'Avoids' }] } }])
    expect(editor(app, sam).querySelector('[data-eater-food-result]')).toBeNull()
    app.stop()
  })

  it('keeps the foods already there when it adds one and leaves a food already kept out of the results', async () => {
    const app = await open()

    await search(app, robin, 'pea')
    expect([...editor(app, robin).querySelectorAll('[data-eater-food-result]')].map((row) => row.getAttribute('data-food'))).toEqual(['pea'])
    editor(app, robin).querySelector<HTMLButtonElement>('[data-eater-food-add-allergy]')!.click()
    await vi.waitFor(() => expect(rows(app, robin).length).toBe(2))

    expect(sent[0]!.body.foods).toEqual([
      { food: 'peanut', kind: 'Allergy' },
      { food: 'pea', kind: 'Allergy' },
    ])
    app.stop()
  })

  it('says when the catalogue has no food by that name', async () => {
    const app = await open()

    await search(app, sam, 'zzz')

    expect(text(editor(app, sam).querySelector('[data-eater-food-nothing]'))).toBe('The catalogue has no food by that name.')
    app.stop()
  })

  it('changes the kind of a food and sends the whole list', async () => {
    const app = await open()
    const select = editor(app, robin).querySelector<HTMLSelectElement>('select')!

    select.value = 'Avoids'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    await vi.waitFor(() => expect(rows(app, robin)).toEqual([['peanut', 'Avoids']]))

    expect(sent).toEqual([{ eaterId: robin, body: { foods: [{ food: 'peanut', kind: 'Avoids' }] } }])
    app.stop()
  })

  it('removes a food', async () => {
    const app = await open()

    editor(app, robin).querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.click()
    await vi.waitFor(() => expect(editor(app, robin).querySelector('[data-eater-foods-none]')).not.toBeNull())

    expect(sent).toEqual([{ eaterId: robin, body: { foods: [] } }])
    expect(editor(app, robin).querySelector('[data-eater-food-remove]')).toBeNull()
    app.stop()
  })

  it('names the eater and the food on every control', async () => {
    const app = await open()

    expect(editor(app, robin).querySelector('[data-eater-food-remove]')!.getAttribute('aria-label')).toBe('Remove Peanut for Robin')
    await search(app, robin, 'pea')
    expect(editor(app, robin).querySelector('[data-eater-food-add-allergy]')!.getAttribute('aria-label')).toBe('Add Pea for Robin as an allergy')
    app.stop()
  })

  it('stops offering the search at fifty foods and says why', async () => {
    eaters = [
      eater(sam, 'Cook', Array.from({ length: 50 }, (_, at) => kept(`food-${at}`, `Food ${at}`, 'Avoids'))),
      eater(robin, 'Robin'),
    ]
    const app = await open()

    expect(text(editor(app, sam).querySelector('[data-eater-foods-full]'))).toBe('Cook has 50 foods, the most allowed. Remove one to add another.')
    expect(editor(app, sam).querySelector('input[type="search"]')).toBeNull()
    expect(editor(app, robin).querySelector('input[type="search"]')).not.toBeNull()
    app.stop()
  })

  it('shows what the server refused and keeps the list as it was', async () => {
    const app = await open({
      [`PUT ${base}/eaters/${robin}/foods`]: () => problem(400, 'eater-foods-invalid', 'The catalogue has no food with that id.'),
    })

    editor(app, robin).querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.click()
    await vi.waitFor(() => expect(editor(app, robin).querySelector('[data-eater-foods-problem]')).not.toBeNull())

    expect(text(editor(app, robin).querySelector('[data-eater-foods-problem]'))).toContain('The catalogue has no food with that id.')
    expect(rows(app, robin)).toEqual([['peanut', 'Allergy']])
    app.stop()
  })

  it('needs a connection to change anything', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(app.root.querySelector('[data-eater-foods-offline]')).not.toBeNull())
    expect(text(app.root.querySelector('[data-eater-foods-offline]'))).toBe('Changing the foods someone does not eat needs a connection.')
    expect(editor(app, robin).querySelector<HTMLButtonElement>('[data-eater-food-remove]')!.disabled).toBe(true)
    expect(editor(app, sam).querySelector('input[type="search"]')).toBeNull()
    vi.unstubAllGlobals()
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

    await vi.waitFor(() => expect(app.root.querySelector('[data-eater-foods-load-failed]')).not.toBeNull())
    app.stop()
  })
})
