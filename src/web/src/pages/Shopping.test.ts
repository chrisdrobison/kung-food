import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findEntryNamed, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { doughId, household, householdId, makeFraction, pizzaId, pizzaWithDough, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const listPath = `${base}/shopping-list`

const flour: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000001',
  text: 'Flour',
  checked: false,
  foodId: 'flour',
  amount: { parts: [{ quantity: makeFraction(325), unit: 'g' }], estimate: true, source: 'usda' },
  contributions: [
    { id: 'd1', lineText: '200 g flour', scale: makeFraction(1), recipeId: 'r1', recipeTitle: 'Bread', quantity: makeFraction(200), unit: 'g' },
    { id: 'd2', lineText: '1 cup flour', scale: makeFraction(1), recipeId: 'r2', recipeTitle: 'Cake', quantity: makeFraction(1), unit: 'cup' },
  ],
}
const lemons: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000002',
  text: 'Lemon',
  checked: false,
  foodId: 'lemon',
  amount: { parts: [{ quantity: makeFraction(2) }], estimate: false },
  contributions: [{ id: 'd3', lineText: '2 lemons', scale: makeFraction(1), quantity: makeFraction(2) }],
}
const glitter: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000003',
  text: 'unicorn glitter',
  checked: true,
  amount: { parts: [{ quantity: makeFraction(2), unit: 'tbsp' }, { quantity: makeFraction(100), unit: 'g' }], estimate: false },
  contributions: [{ id: 'd4', lineText: '2 tbsp unicorn glitter', scale: makeFraction(1), quantity: makeFraction(2), unit: 'tbsp' }],
}

let list: ShoppingListDetail

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${listPath}`]: () => Response.json(list),
  ...extra,
})

const apps: { unmount: () => void }[] = []

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

beforeEach(async () => {
  list = {
    aisles: [
      { aisle: 'Produce', items: [lemons] },
      { aisle: 'BakingAndSweeteners', items: [flour] },
      { items: [glitter] },
    ],
    version: 1,
  }
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  apps.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the shopping page', () => {
  const groupsOf = (app: Awaited<ReturnType<typeof open>>) =>
    [...app.root.querySelectorAll('[data-shopping-group]')].map((group) => [readText(group.querySelector('h2')), readText(group.querySelector('[data-shopping-left]'))])
  const waitForRows = async (app: Awaited<ReturnType<typeof open>>, count = 2) =>
    vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(count))
  const toggleCart = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector<HTMLButtonElement>('[data-shopping-cart-toggle]')!.click()

  it('groups what is left by type with a count each, never says aisle, and marks an estimate in text and words', async () => {
    const app = await open('/shopping')
    await waitForRows(app)

    expect(groupsOf(app)).toEqual([
      ['Produce', '1 left'],
      ['Cupboard', '1 left'],
    ])
    expect(readText(app.root.querySelector('[data-shopping-page]'))!.toLowerCase()).not.toContain('aisle')
    expect(readText(app.root.querySelector('[data-shopping-count]'))).toBe('2 left')
    const amount = app.root.querySelector('[data-food-id="flour"] [data-shopping-amount]')!
    expect(readText(amount)).toBe('~330 g')
    expect(amount.getAttribute('role')).toBe('img')
    expect(amount.getAttribute('aria-label')).toBe('about 330 g, estimated')
    expect(readText(app.root.querySelector('[data-food-id="flour"] [data-shopping-recipes]'))).toBe('Bread, Cake')
  })

  it('reads a row as one checkbox named by the item, its recipes and its amount', async () => {
    const app = await open('/shopping')
    await waitForRows(app)

    const box = app.root.querySelector<HTMLElement>('[data-food-id="flour"] [role="checkbox"]')!
    const label = app.root.querySelector<HTMLLabelElement>(`label[for="${box.id}"]`)!
    expect(readText(label)).toBe('Flour, for Bread, Cake, ~330 g')
    expect(label.querySelector('[data-shopping-amount]')!.getAttribute('aria-label')).toBe('about 330 g, estimated')
    expect(readText(app.root.querySelector('[data-food-id="lemon"] label'))).toBe('Lemon, 2')
    expect(app.root.querySelector('[data-food-id="lemon"] [data-shopping-recipes]')).toBeNull()
  })

  it('says what the pantry says under a thing no recipe needs', async () => {
    const app = await open('/shopping', {
      [`GET ${base}/pantry`]: () =>
        Response.json({ version: 1, locations: [{ id: 'p', name: 'Fridge', stock: [{ id: 's', foodId: 'lemon', name: 'Lemon', state: 'Low' }] }] }),
    })

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-food-id="lemon"] [data-shopping-words]'))).toBe('Low in the pantry'))
  })

  it('has a ticked thing in the cart and not in its group, and back when it is unticked there', async () => {
    const answer = (checked: boolean) => {
      list = { aisles: [{ aisle: 'Produce', items: [{ ...lemons, checked }] }], version: Number(list.version) + 1 }
      return Response.json(list)
    }
    let sent: { checked: boolean }[] = []
    list = { aisles: [{ aisle: 'Produce', items: [lemons] }], version: 1 }
    const app = await open('/shopping', {
      [`PUT ${listPath}/items/${lemons.id}/checked`]: async (request) => {
        const body = (await request.json()) as { checked: boolean }
        sent = [...sent, body]
        return answer(body.checked)
      },
    })
    await waitForRows(app, 1)
    const box = () => app.root.querySelector<HTMLElement>('[data-food-id="lemon"] [data-shopping-check] [role="checkbox"]')!

    box().focus()
    box().click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-group]')).toBeNull())
    expect(readText(app.root.querySelector('[data-shopping-cart-toggle]'))).toBe('1 in the cart')
    expect(readText(app.root.querySelector('[data-shopping-done-all] h2'))).toBe('That’s everything')
    expect(readText(app.root.querySelector('[data-shopping-announcement]'))).toBe('Lemon is in the cart.')
    expect(document.activeElement).toBe(app.root.querySelector('input[name="shopping-item"]'))
    expect(app.root.querySelector('[data-food-id="lemon"]')).toBeNull()

    toggleCart(app)
    await vi.waitFor(() => expect(box()).not.toBeNull())
    expect(app.root.querySelector('[data-shopping-cart-toggle]')!.getAttribute('aria-expanded')).toBe('true')
    box().click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-group] [data-food-id="lemon"]')).not.toBeNull())
    expect(app.root.querySelector('[data-shopping-cart]')).toBeNull()
    expect(sent).toEqual([{ checked: true }, { checked: false }])
  })

  it('joins the parts of an amount that cannot be added with a plus', async () => {
    const app = await open('/shopping')
    await waitForRows(app)

    toggleCart(app)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-checked="true"] [data-shopping-amount]'))).toBe('2 tbsp + 3½ oz'))
  })

  it('has no count and no menu for an empty list, and says there is nothing to buy', async () => {
    list = { aisles: [], version: 1 }
    const app = await open('/shopping')

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-shopping-empty]'))).toBe('Nothing to buy.'))
    expect(readText(app.root.querySelector('[data-shopping-count]'))).toBe('')
    expect(findMenuButton(app.root, 'More for the shopping list')).toBeNull()
    expect(app.root.querySelector('[data-shopping-cart]')).toBeNull()
  })

  it('shows Add once something is typed, adds the item and clears the box', async () => {
    let sent: unknown = null
    const app = await open('/shopping', {
      [`POST ${listPath}/items`]: async (request) => {
        sent = await request.json()
        list = { aisles: [{ aisle: 'Beverages', items: [{ ...lemons, id: 'x', text: 'Oat milk', foodId: 'oat-milk' }] }], version: 2 }
        return Response.json(list)
      },
    })
    await waitForRows(app)

    const input = app.root.querySelector<HTMLInputElement>('input[name="shopping-item"]')!
    expect(app.root.querySelector('[data-shopping-add-submit]')).toBeNull()
    input.value = 'oat milk'
    input.dispatchEvent(new Event('input', { bubbles: true }))
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-add-submit]')).not.toBeNull())
    app.root.querySelector<HTMLButtonElement>('[data-shopping-add-submit]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-group="Drinks"]')).not.toBeNull())
    expect(sent).toEqual({ text: 'oat milk', id: expect.stringMatching(/^[0-9a-f-]{36}$/) })
    expect(input.value).toBe('')
  })

  describe('the menu of the list', () => {
    const entries = () => findMenuEntries().map((entry) => readText(entry))

    it('offers metric units first, remembers the choice, and then offers US units', async () => {
      const app = await open('/shopping')
      await waitForRows(app)
      toggleCart(app)
      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-checked="true"] [data-shopping-amount]'))).toBe('2 tbsp + 3½ oz'))

      await openMenu(findMenuButton(app.root, 'More for the shopping list')!)
      expect(entries()).toEqual(['Show metric units', 'Empty the cart'])
      findEntryNamed('Show metric units')!.click()

      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-checked="true"] [data-shopping-amount]'))).toBe('30 mL + 100 g'))
      expect(localStorage.getItem('kf-shopping-units')).toBe('metric')
      await openMenu(findMenuButton(app.root, 'More for the shopping list')!)
      expect(entries()[0]).toBe('Show US units')
    })

    it('empties the cart, which it offers only when something is in it', async () => {
      let emptied = false
      const app = await open('/shopping', {
        [`DELETE ${listPath}/checked`]: () => {
          emptied = true
          list = { aisles: [{ aisle: 'Produce', items: [lemons] }], version: 2 }
          return Response.json(list)
        },
      })
      await waitForRows(app)

      await chooseFromMenu(findMenuButton(app.root, 'More for the shopping list')!, 'Empty the cart')

      await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-cart]')).toBeNull())
      expect(emptied).toBe(true)
      await openMenu(findMenuButton(app.root, 'More for the shopping list')!)
      expect(entries()).toEqual(['Show metric units'])
    })

    it('holds the choice of by type or by dinner on a phone, and keeps it on the device', async () => {
      stubViewport(390)
      const app = await mountRoutedApp('/shopping', buildAnswerRoutes(), true)
      apps.push(app)
      await waitForRows(app)
      expect(app.root.querySelector('[data-shopping-sort-control]')).toBeNull()

      await chooseFromMenu(findMenuButton(app.root, 'More for the shopping list')!, 'Sort by dinner')

      await vi.waitFor(() => expect(app.root.querySelector('[data-group="Everything else"]')).not.toBeNull())
      expect(localStorage.getItem('kf-shopping-sort')).toBe('dinner')
      await openMenu(findMenuButton(app.root, 'More for the shopping list')!)
      expect(entries()[0]).toBe('Sort by type')
    })
  })

  it('shows nothing about the live connection when all is well', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))

    expect(app.root.querySelector('[data-shopping-live-down]')).toBeNull()
  })

  it('says changes from others may be late when the live connection is down, and Refresh reads the list again', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))
    const reads = () => app.requests.filter((request) => request.method === 'GET' && request.url.endsWith('/shopping-list')).length
    list = { ...list, aisles: [{ aisle: 'Produce', items: [lemons] }], version: 5 }

    useLiveStore().late = true

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-shopping-live-down]'))).toContain('Changes from others may be late.'))
    const before = reads()
    app.root.querySelector<HTMLButtonElement>('[data-shopping-refresh]')!.click()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(1))
    expect(reads()).toBe(before + 1)

    useLiveStore().late = false
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-live-down]')).toBeNull())
  })

  it('has a navigation entry named Shopping', async () => {
    const app = await open('/shopping')

    const links = [...app.root.querySelectorAll('nav a')].map((a) => a.textContent?.trim())
    expect(links).toContain('Shopping')
  })

  it('says it needs a connection when offline and never asks the server', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open('/shopping')

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())
    expect(app.requests.some((request) => request.url.includes('shopping-list'))).toBe(false)
  })
})

describe('adding a recipe to the shopping list', () => {
  const dialog = () => document.body.querySelector<HTMLElement>('[data-add-to-shopping-form]')

  it('lists every line ticked at the chosen scale, leaves out an unticked one and links to the list', async () => {
    let sent: { scale: unknown; leftOut: string[] } | null = null
    const app = await open(`/recipes/${soupId}`, {
      [`PUT ${listPath}/recipes/${soupId}`]: async (request) => {
        sent = (await request.json()) as typeof sent
        return Response.json({ aisles: [{ aisle: 'Produce', items: [lemons] }], version: 2 })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-add-to-shopping]')).not.toBeNull())

    app.root.querySelector<HTMLButtonElement>('[data-add-to-shopping]')!.click()
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    const lines = [...dialog()!.querySelectorAll('[data-add-to-shopping-line]')]
    expect(lines).toHaveLength(6)
    expect(readText(lines[0]!)).toContain('flour')
    const ticks = dialog()!.querySelectorAll<HTMLElement>('[data-add-to-shopping-tick] [role="checkbox"]')
    expect([...ticks].every((tick) => tick.getAttribute('aria-checked') === 'true')).toBe(true)
    ticks[1]!.click()
    await vi.waitFor(() => expect(ticks[1]!.getAttribute('aria-checked')).toBe('false'))
    document.body.querySelector<HTMLButtonElement>('[data-add-to-shopping-confirm]')!.click()

    await vi.waitFor(() => expect(document.body.querySelector('[data-add-to-shopping-done]')).not.toBeNull())
    expect(sent!.scale).toEqual({ numerator: 1, denominator: 1 })
    expect(sent!.leftOut).toEqual(['garlic'])
    expect(document.body.querySelector('[data-add-to-shopping-done]')!.getAttribute('href')).toBe('/shopping')
  })

  it('says under a linked line with a factor that it adds the linked recipe\'s ingredients, and nothing under one without', async () => {
    const [dough, cheese] = pizzaWithDough.ingredientGroups[0]!.lines
    const pizza = {
      ...pizzaWithDough,
      ingredientGroups: [
        {
          ...pizzaWithDough.ingredientGroups[0]!,
          lines: [
            { ...dough!, subRecipe: { id: doughId, title: 'Pizza dough', scale: makeFraction(1, 2) } },
            { ...dough!, id: 'plain', subRecipe: { id: doughId, title: 'Pizza dough' } },
            cheese!,
          ],
        },
      ],
    }
    const app = await open(`/recipes/${pizzaId}`, { [`GET ${base}/recipes/${pizzaId}`]: () => Response.json(pizza) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-add-to-shopping]')).not.toBeNull())

    app.root.querySelector<HTMLButtonElement>('[data-add-to-shopping]')!.click()
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    const lines = [...dialog()!.querySelectorAll('[data-add-to-shopping-line]')]
    expect(lines).toHaveLength(3)
    expect(readText(lines[0]!)).toContain("Adds Pizza dough's ingredients")
    expect(readText(lines[1]!)).not.toContain('Adds')
    expect(readText(lines[2]!)).not.toContain('Adds')
  })

  it('starts with only the lines to buy or to check ticked, not those with a substitute, when the pantry has said what it has, and says so', async () => {
    const makeFit = (lineId: string, fit: string, substitute: string | null = null) => ({ lineId, fit, substitute, similar: [] })
    const app = await open(`/recipes/${soupId}`, {
      [`GET ${base}/pantry/recipes/${soupId}`]: () =>
        Response.json({
          stocked: true,
          missing: ['Garlic'],
          substituted: ['Oil'],
          unrecognised: 2,
          useSoon: [],
          lines: [makeFit('flour', 'OnHand'), makeFit('garlic', 'ToBuy'), makeFit('chilli', 'Unrecognised'), makeFit('salt', 'Staple'), makeFit('loose', 'Unrecognised'), makeFit('oil', 'Substitute', 'Use the same amount of butter.')],
        }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-fit-words]'))).toBe('Buy garlic · 1 substitute · 2 to check')
    const marks = [...app.root.querySelectorAll('[data-ingredient]')].map((row) => readText(row.querySelector('[data-fit-mark]')) ?? '')
    expect(marks).toEqual(['', 'Buy', 'Check', '', 'Check', 'Substitute'])
    expect([...app.root.querySelectorAll('[data-fit-substitute]')].map((how) => readText(how))).toEqual(['Use the same amount of butter.'])
    app.root.querySelector<HTMLButtonElement>('[data-add-to-shopping]')!.click()
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    const ticks = [...dialog()!.querySelectorAll<HTMLElement>('[data-add-to-shopping-tick] [role="checkbox"]')]
    expect(ticks.map((tick) => tick.getAttribute('aria-checked'))).toEqual(['false', 'true', 'true', 'false', 'true', 'false'])
    expect(readText(dialog()!.querySelector('[data-add-to-shopping-fit]'))).toBe('What you have, what has a substitute, and staples are not ticked.')
  })

  it('marks a food on hand Low when it is running low, and leaves one it has enough of unmarked', async () => {
    const makeFit = (lineId: string, fit: string, low: boolean) => ({ lineId, fit, low, substitute: null, similar: [] })
    const app = await open(`/recipes/${soupId}`, {
      [`GET ${base}/pantry/recipes/${soupId}`]: () =>
        Response.json({ stocked: true, missing: ['Chilli'], substituted: [], unrecognised: 0, useSoon: [], lines: [makeFit('flour', 'OnHand', true), makeFit('garlic', 'OnHand', false), makeFit('chilli', 'ToBuy', false)] }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).not.toBeNull())

    const marks = [...app.root.querySelectorAll('[data-ingredient]')].slice(0, 3).map((row) => readText(row.querySelector('[data-fit-mark]')) ?? '')
    expect(marks).toEqual(['Low', '', 'Buy'])
  })

  it('names the similar foods on hand under a line still marked to buy', async () => {
    const app = await open(`/recipes/${soupId}`, {
      [`GET ${base}/pantry/recipes/${soupId}`]: () =>
        Response.json({
          stocked: true,
          missing: ['Garlic', 'Flour'],
          substituted: [],
          unrecognised: 0,
          useSoon: [],
          lines: [
            { lineId: 'flour', fit: 'ToBuy', substitute: null, similar: ['Trout', 'Mackerel'] },
            { lineId: 'garlic', fit: 'ToBuy', substitute: null, similar: ['Trout'] },
          ],
        }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-fit-words]')).not.toBeNull())

    const rows = [...app.root.querySelectorAll('[data-ingredient]')]
    expect(rows.slice(0, 2).map((row) => readText(row.querySelector('[data-fit-mark]')))).toEqual(['Buy', 'Buy'])
    expect(rows.slice(0, 2).map((row) => readText(row.querySelector('[data-fit-similar]')))).toEqual(['Similar: trout and mackerel', 'Similar: trout'])
    expect(rows[2]?.querySelector('[data-fit-similar]')).toBeNull()
  })

  it('says on a line of its own, above the ingredients, which food is due soon', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
    const app = await open(`/recipes/${soupId}`, {
      [`GET ${base}/pantry/recipes/${soupId}`]: (request: Request) => {
        expect(new URL(request.url).searchParams.get('today')).toBe('2026-12-16')
        return Response.json({
          stocked: true,
          missing: [],
          substituted: [],
          unrecognised: 0,
          useSoon: [
            { name: 'Yogurt', useBy: '2026-12-18' },
            { name: 'Milk', useBy: '2026-12-19' },
          ],
          lines: [],
        })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-use-soon]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-use-soon]'))).toBe('Use yogurt by Friday and 1 more soon')
    expect(app.root.querySelector('[data-use-soon]')).not.toBe(app.root.querySelector('[data-fit-words]'))
    expect(app.root.querySelector('[data-fit-words]')!.compareDocumentPosition(app.root.querySelector('[data-use-soon]')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows no marks and ticks every line when the pantry has nothing on hand', async () => {
    const app = await open(`/recipes/${soupId}`, {
      [`GET ${base}/pantry/recipes/${soupId}`]: () => Response.json({ stocked: false, missing: [], substituted: [], unrecognised: 0, useSoon: [], lines: [] }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-add-to-shopping]')).not.toBeNull())
    await app.settle()

    expect(app.root.querySelector('[data-fit-words]')).toBeNull()
    expect(app.root.querySelector('[data-fit-mark]')).toBeNull()
    app.root.querySelector<HTMLButtonElement>('[data-add-to-shopping]')!.click()
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(dialog()!.querySelector('[data-add-to-shopping-fit]')).toBeNull()
    expect([...dialog()!.querySelectorAll<HTMLElement>('[role="checkbox"]')].every((tick) => tick.getAttribute('aria-checked') === 'true')).toBe(true)
  })

  it('disables the button and says why when offline', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open(`/recipes/${soupId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-add-to-shopping]')).not.toBeNull())

    expect(app.root.querySelector<HTMLButtonElement>('[data-add-to-shopping]')!.disabled).toBe(true)
    expect(app.root.querySelector('[data-add-to-shopping]')!.getAttribute('aria-describedby')).toBe('recipe-offline-needs')
    expect(app.root.querySelector('#recipe-offline-needs')!.textContent).toContain('shopping')
  })
})

describe('the shopping page without a connection', () => {
  const goOffline = (offline: boolean) => {
    vi.stubGlobal('navigator', { ...navigator, onLine: !offline })
    window.dispatchEvent(new Event(offline ? 'offline' : 'online'))
  }
  const tick = (app: Awaited<ReturnType<typeof open>>, foodId: string) =>
    app.root.querySelector<HTMLElement>(`[data-food-id="${foodId}"] [data-shopping-check] [role="checkbox"]`)!.click()
  const addByHand = async (app: Awaited<ReturnType<typeof open>>, typed: string) => {
    const input = app.root.querySelector<HTMLInputElement>('input[name="shopping-item"]')!
    input.value = typed
    input.dispatchEvent(new Event('input', { bubbles: true }))
    await app.settle()
    app.root.querySelector<HTMLButtonElement>('[data-shopping-add-submit]')!.click()
  }
  const waiting = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector('[data-shopping-waiting]')?.getAttribute('data-count')

  const openCart = async (app: Awaited<ReturnType<typeof open>>) => {
    app.root.querySelector<HTMLButtonElement>('[data-shopping-cart-toggle]')!.click()
    await app.settle()
  }

  it('keeps the list usable, says there is no signal and leaves what needs a connection disabled', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))

    goOffline(true)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-shopping-offline]'))).toBe('No signal. Your ticks are kept.'))
    expect(app.root.querySelector('[data-shopping-live-down]')).toBeNull()
    expect(app.root.querySelector<HTMLButtonElement>('[data-shopping-put-away]')!.disabled).toBe(true)
    findMenuButton(app.root, 'About working with no signal')!.click()
    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-info-content]'))).toMatch(/^Last in step .+\. Putting away,.+need a connection\.$/))
    findMenuButton(app.root, 'More for Flour')!.click()
    const panel = () => document.body.querySelector<HTMLElement>('[data-shopping-item-panel]')
    await vi.waitFor(() => expect(panel()).not.toBeNull())
    const disabled = (selector: string) => panel()!.querySelector<HTMLButtonElement>(selector)!.disabled
    expect([disabled('[data-shopping-remove-recipe]'), disabled('[data-shopping-have]'), disabled('[data-shopping-delete]')]).toEqual([true, true, false])
  })

  it('shows a tick and an added item at once, counts them as waiting, and sends them when the connection returns', async () => {
    const sent: string[] = []
    const app = await open('/shopping', {
      [`PUT ${listPath}/items/${lemons.id}/checked`]: () => {
        sent.push('tick')
        return Response.json(list)
      },
      [`POST ${listPath}/items`]: async (request) => {
        const body = (await request.json()) as { text: string; id: string }
        sent.push(`add ${body.text}`)
        list = { aisles: [{ items: [{ ...glitter, id: body.id, text: 'limes', checked: false }] }], version: 3 }
        return Response.json(list)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))
    goOffline(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())

    tick(app, 'lemon')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))
    await addByHand(app, 'limes')
    await vi.waitFor(() => expect(waiting(app)).toBe('2'))

    await openCart(app)
    expect(app.root.querySelector('[data-food-id="lemon"]')?.getAttribute('data-checked')).toBe('true')
    expect(readText(app.root.querySelector('[data-group="Other"]'))).toContain('limes')
    expect(sent).toEqual([])

    goOffline(false)

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-waiting]')).toBeNull())
    expect(sent).toEqual(['tick', 'add limes'])
    expect(app.root.querySelector('[data-shopping-sent]')).toBeNull()
    expect(app.root.querySelector('[data-shopping-offline]')).toBeNull()
  })

  it('opens from the copy kept on the device when the app starts offline', async () => {
    await writeOffline('household', householdId)
    await writeOffline(`shopping:${householdId}`, { list, syncedAt: '2026-12-10T09:30:00.000Z' })
    vi.stubGlobal('navigator', { ...navigator, onLine: false })

    const app = await open('/shopping')

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))
    expect(app.root.querySelectorAll('[data-shopping-offline]')).toHaveLength(1)
    expect(app.requests.some((request) => request.url.includes('shopping-list'))).toBe(false)
  })

  it('names a change the server refuses and still sends the rest', async () => {
    const sent: string[] = []
    const app = await open('/shopping', {
      [`PUT ${listPath}/items/${lemons.id}/checked`]: () => {
        sent.push('tick')
        return Response.json(list)
      },
      [`POST ${listPath}/items`]: () => makeProblemResponse(400, 'shopping-text-invalid', 'An item is at most 1000 characters.'),
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))
    goOffline(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())
    await addByHand(app, 'limes')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))
    tick(app, 'lemon')
    await vi.waitFor(() => expect(waiting(app)).toBe('2'))

    goOffline(false)

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-dropped]')).not.toBeNull())
    expect(readText(app.root.querySelector('[data-shopping-dropped]'))).toContain('Adding "limes": An item is at most 1000 characters.')
    expect(sent).toEqual(['tick'])
    expect(app.root.querySelector('[data-shopping-waiting]')).toBeNull()
  })

  it('leaves nothing on the device after signing out', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(2))
    goOffline(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())
    tick(app, 'lemon')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))

    await clearOffline()

    const { readCopy, readQueue } = await import('@/features/shopping/shoppingDevice')
    expect(await readCopy(householdId)).toBeUndefined()
    expect(await readQueue(householdId)).toBeUndefined()
  })
})
