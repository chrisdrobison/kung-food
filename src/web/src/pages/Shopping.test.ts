import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ShoppingItemDetail, ShoppingListDetail } from '@/api'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const listPath = `${base}/shopping-list`
const frac = (numerator: number, denominator = 1) => ({ numerator, denominator })

const flour: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000001',
  text: 'Flour',
  checked: false,
  foodId: 'flour',
  amount: { parts: [{ quantity: frac(325), unit: 'g' }], estimate: true, source: 'usda' },
  contributions: [
    { id: 'd1', lineText: '200 g flour', scale: frac(1), recipeId: 'r1', recipeTitle: 'Bread', quantity: frac(200), unit: 'g' },
    { id: 'd2', lineText: '1 cup flour', scale: frac(1), recipeId: 'r2', recipeTitle: 'Cake', quantity: frac(1), unit: 'cup' },
  ],
}
const lemons: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000002',
  text: 'Lemon',
  checked: false,
  foodId: 'lemon',
  amount: { parts: [{ quantity: frac(2) }], estimate: false },
  contributions: [{ id: 'd3', lineText: '2 lemons', scale: frac(1), quantity: frac(2) }],
}
const glitter: ShoppingItemDetail = {
  id: 'cccccccc-0000-4000-8000-000000000003',
  text: 'unicorn glitter',
  checked: true,
  amount: { parts: [{ quantity: frac(2), unit: 'tbsp' }, { quantity: frac(100), unit: 'g' }], estimate: false },
  contributions: [{ id: 'd4', lineText: '2 tbsp unicorn glitter', scale: frac(1), quantity: frac(2), unit: 'tbsp' }],
}

let list: ShoppingListDetail

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${listPath}`]: () => Response.json(list),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  return mountRoutedApp(path, answers(extra), true)
}

const text = (element: Element | null) => element?.textContent?.replace(/\s+/g, ' ').trim()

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
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the shopping page', () => {
  it('groups items under their aisles with the unknown ones last, and marks an estimate in text and words', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    const aisles = [...app.root.querySelectorAll('[data-shopping-aisle]')]
    expect(aisles.map((a) => a.getAttribute('data-aisle'))).toEqual(['Produce', 'BakingAndSweeteners', 'Other'])
    expect(aisles.map((a) => text(a.querySelector('h2')))).toEqual(['Produce', 'Baking and Sweeteners', 'Other'])
    const amount = app.root.querySelector('[data-food-id="flour"] [data-shopping-amount]')!
    expect(text(amount)).toBe('~330 g')
    expect(amount.getAttribute('role')).toBe('img')
    expect(amount.getAttribute('aria-label')).toBe('about 330 g, estimated')
    expect(text(app.root.querySelector('[data-food-id="flour"] [data-shopping-recipes]'))).toContain('Bread')
    expect(text(app.root.querySelector('[data-food-id="flour"] [data-shopping-recipes]'))).toContain('Cake')
    expect(app.root.querySelector('[data-weight-note]')).not.toBeNull()
  })

  it('joins the parts of an amount that cannot be added with a plus', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    expect(text(app.root.querySelector('[data-checked="true"] [data-shopping-amount]'))).toBe('2 tbsp + 3½ oz')
  })

  it('says plainly that the list is empty', async () => {
    list = { aisles: [], version: 1 }
    const app = await open('/shopping')

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-empty]')).not.toBeNull())
    expect(app.root.querySelector('[data-shopping-clear]')).toBeNull()
  })

  it('checks an item and shows the list the server answers with', async () => {
    let sent: unknown = null
    const app = await open('/shopping', {
      [`PUT ${listPath}/items/${lemons.id}/checked`]: async (request) => {
        sent = await request.json()
        list = { aisles: [{ aisle: 'Produce', items: [{ ...lemons, checked: true }] }], version: 2 }
        return Response.json(list)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    app.root.querySelector<HTMLElement>('[data-food-id="lemon"] [data-shopping-check] [role="checkbox"]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-food-id="lemon"]')?.getAttribute('data-checked')).toBe('true'))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(1))
    expect(sent).toEqual({ checked: true })
    expect(app.root.querySelector('[data-shopping-clear]')).not.toBeNull()
  })

  it('adds an item by hand and clears the box', async () => {
    let sent: unknown = null
    const app = await open('/shopping', {
      [`POST ${listPath}/items`]: async (request) => {
        sent = await request.json()
        list = { aisles: [{ aisle: 'Beverages', items: [{ ...lemons, id: 'x', text: 'Oat milk', foodId: 'oat-milk' }] }], version: 2 }
        return Response.json(list)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    const input = app.root.querySelector<HTMLInputElement>('input[name="shopping-item"]')!
    input.value = 'oat milk'
    input.dispatchEvent(new Event('input', { bubbles: true }))
    app.root.querySelector<HTMLButtonElement>('[data-shopping-add-submit]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-aisle="Beverages"]')).not.toBeNull())
    expect(sent).toEqual({ text: 'oat milk', id: expect.stringMatching(/^[0-9a-f-]{36}$/) })
    expect(input.value).toBe('')
  })

  it('removes a recipe share, deletes an item and clears the checked ones', async () => {
    const calls: string[] = []
    const app = await open('/shopping', {
      [`DELETE ${listPath}/recipes/r1`]: () => {
        calls.push('recipe')
        return Response.json(list)
      },
      [`DELETE ${listPath}/items/${lemons.id}`]: () => {
        calls.push('item')
        return Response.json(list)
      },
      [`DELETE ${listPath}/checked`]: () => {
        calls.push('checked')
        return Response.json(list)
      },
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    app.root.querySelector<HTMLButtonElement>('[data-food-id="flour"] [data-shopping-remove-recipe]')!.click()
    await vi.waitFor(() => expect(calls).toEqual(['recipe']))
    app.root.querySelector<HTMLButtonElement>('[data-food-id="lemon"] [data-shopping-delete]')!.click()
    await vi.waitFor(() => expect(calls).toEqual(['recipe', 'item']))
    app.root.querySelector<HTMLButtonElement>('[data-shopping-clear]')!.click()
    await vi.waitFor(() => expect(calls).toEqual(['recipe', 'item', 'checked']))
  })

  it('shows nothing about the live connection when all is well', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    expect(app.root.querySelector('[data-shopping-live-down]')).toBeNull()
  })

  it('says changes from others may be late when the live connection is down, and Refresh reads the list again', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))
    const reads = () => app.requests.filter((request) => request.method === 'GET' && request.url.endsWith('/shopping-list')).length
    list = { ...list, aisles: [{ aisle: 'Produce', items: [lemons] }], version: 5 }

    useLiveStore().late = true

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-shopping-live-down]'))).toContain('Changes from others may be late.'))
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
    expect(text(lines[0]!)).toContain('flour')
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
  const addByHand = (app: Awaited<ReturnType<typeof open>>, typed: string) => {
    const input = app.root.querySelector<HTMLInputElement>('input[name="shopping-item"]')!
    input.value = typed
    input.dispatchEvent(new Event('input', { bubbles: true }))
    app.root.querySelector<HTMLButtonElement>('[data-shopping-add-submit]')!.click()
  }
  const waiting = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector('[data-shopping-waiting]')?.getAttribute('data-count')

  it('keeps the list usable and says in one line that it is the copy from the device', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))

    goOffline(true)

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-device-copy]')).not.toBeNull())
    expect(app.root.querySelectorAll('[data-shopping-offline]')).toHaveLength(1)
    expect(app.root.querySelector('[data-shopping-device-copy]')?.hasAttribute('data-shopping-offline')).toBe(true)
    expect(text(app.root.querySelector('[data-shopping-device-copy]'))).toMatch(/^Offline, last in step .+; recipe changes and Clear checked need a connection\.$/)
    expect(app.root.querySelector('[data-shopping-live-down]')).toBeNull()
    expect(app.root.querySelector<HTMLButtonElement>('[data-shopping-add-submit]')!.disabled).toBe(false)
    expect(app.root.querySelector<HTMLButtonElement>('[data-food-id="lemon"] [data-shopping-delete]')!.disabled).toBe(false)
    expect(app.root.querySelector<HTMLButtonElement>('[data-shopping-remove-recipe]')!.disabled).toBe(true)
    expect(app.root.querySelector<HTMLButtonElement>('[data-shopping-clear]')!.disabled).toBe(true)
    expect(app.root.querySelector('[data-shopping-clear]')?.getAttribute('aria-describedby')).toBe(
      app.root.querySelector('[data-shopping-offline]')?.id,
    )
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
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))
    goOffline(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())

    tick(app, 'lemon')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))
    addByHand(app, 'limes')
    await vi.waitFor(() => expect(waiting(app)).toBe('2'))

    expect(app.root.querySelector('[data-food-id="lemon"]')?.getAttribute('data-checked')).toBe('true')
    expect(text(app.root.querySelector('[data-aisle="Other"]'))).toContain('limes')
    expect(sent).toEqual([])

    goOffline(false)

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-waiting]')).toBeNull())
    expect(sent).toEqual(['tick', 'add limes'])
    expect(app.root.querySelector('[data-shopping-sent]')).not.toBeNull()
    expect(app.root.querySelector('[data-shopping-offline]')).toBeNull()
  })

  it('opens from the copy kept on the device when the app starts offline', async () => {
    await writeOffline('household', householdId)
    await writeOffline(`shopping:${householdId}`, { list, syncedAt: '2026-12-10T09:30:00.000Z' })
    vi.stubGlobal('navigator', { ...navigator, onLine: false })

    const app = await open('/shopping')

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))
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
      [`POST ${listPath}/items`]: () => problem(400, 'shopping-text-invalid', 'An item is at most 1000 characters.'),
    })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))
    goOffline(true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-offline]')).not.toBeNull())
    addByHand(app, 'limes')
    await vi.waitFor(() => expect(waiting(app)).toBe('1'))
    tick(app, 'lemon')
    await vi.waitFor(() => expect(waiting(app)).toBe('2'))

    goOffline(false)

    await vi.waitFor(() => expect(app.root.querySelector('[data-shopping-dropped]')).not.toBeNull())
    expect(text(app.root.querySelector('[data-shopping-dropped]'))).toContain('Adding "limes": An item is at most 1000 characters.')
    expect(sent).toEqual(['tick'])
    expect(app.root.querySelector('[data-shopping-waiting]')).toBeNull()
  })

  it('leaves nothing on the device after signing out', async () => {
    const app = await open('/shopping')
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shopping-item]')).toHaveLength(3))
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
