import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PantryStockRecipeItem } from '@/api'
import { announceHouseholdChanged } from '@/features/household/householdChange'
import { useLiveStore } from '@/features/live/useLiveStore'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import {
  choice,
  clickInToast,
  countSent,
  fake,
  foodField,
  inPanel,
  leavePantry,
  lid,
  listPath,
  location,
  makeCupboard,
  makeFreezer,
  makePeas,
  nameButton,
  open,
  openItem,
  pantryPath,
  panel,
  putOnList,
  resetPantry,
  row,
  rowOfStock,
  sid,
  stateButton,
  stockOf,
  type,
  type Answers,
  type App,
} from '@/test/pantryPage'
import { findDialog, readText } from '@/test/queries'
import { householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const amount = { quantity: { numerator: '1', denominator: '2' }, unit: 'kg' }
const closePanel = async () => {
  findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
  await vi.waitFor(() => expect(panel()).toBeNull())
}
const press = (selector: string) => inPanel<HTMLButtonElement>(selector)!.click()

beforeEach(resetPantry)
afterEach(leavePantry)

describe('one item', () => {
  it('opens in a panel from its name, marks the row, and gives focus back to the row on closing', async () => {
    const app = await open()

    await openItem(app, 'peas')

    expect(readText(findDialog()!.querySelector('h2'))).toBe('Peas')
    expect(row(app, 'peas')!.hasAttribute('data-selected')).toBe(true)
    await closePanel()
    await vi.waitFor(() => expect(document.activeElement).toBe(nameButton(app, 'peas')))
    expect(row(app, 'peas')!.hasAttribute('data-selected')).toBe(false)
  })

  it('has Have, Low and Out with the one it is marked', async () => {
    const app = await open()

    await openItem(app, 'peas')

    expect(['Have', 'Low', 'Out'].map((label) => choice('state', label).getAttribute('aria-checked'))).toEqual(['true', 'false', 'false'])
  })

  it('closes when the item is removed on another device', async () => {
    const app = await open()
    await openItem(app, 'peas')
    useLiveStore().connect(() => Promise.resolve(householdId))
    await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
    await new Promise((done) => setTimeout(done, 50))
    fake.pantry = { locations: [makeFreezer(), makeCupboard()], version: 9 }

    hubs[0]!.emit({ entity: 'pantry', version: 9 })

    await vi.waitFor(() => expect(panel()).toBeNull())
  })

  it('opens with its controls off and no recipes when there is no connection', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await openItem(app, 'peas')

    const controls = [...findDialog()!.querySelectorAll<HTMLButtonElement>('[role="radio"], [data-pantry-amount-edit], [data-pantry-add-shopping], [data-pantry-remove]')]
    expect(controls.length).toBeGreaterThan(6)
    expect(controls.every((control) => control.disabled)).toBe(true)
    expect(inPanel<HTMLInputElement>('input[name="pantry-use-by"]')!.disabled).toBe(true)
    expect(inPanel('[data-pantry-use-in]')).toBeNull()
  })

  it('adds the item to the shopping list, and then says it is on it', async () => {
    const app = await open()
    await openItem(app, 'peas')
    const button = () => inPanel<HTMLButtonElement>('[data-pantry-add-shopping]')!
    expect(readText(button())).toBe('Add to shopping')

    button().click()

    await vi.waitFor(() => expect(readText(button())).toBe('On your shopping list'))
    expect(button().disabled).toBe(true)
    expect(fake.sent.added).toEqual(['Peas'])
    await expectToast('Added peas to the shopping list.')
  })

  it('says it is on the list when the list already has it', async () => {
    putOnList({ text: 'Peas', foodId: 'peas', checked: true })
    const app = await open()
    await openItem(app, 'peas')

    await vi.waitFor(() => expect(readText(inPanel('[data-pantry-add-shopping]'))).toBe('On your shopping list'))
    expect(countSent(app, 'POST', listPath)).toBe(0)
  })

  describe('the exact amount', () => {
    const field = () => inPanel<HTMLInputElement>('input[name="pantry-amount"]')

    it('is set, shown and cleared', async () => {
      const app = await open()
      await openItem(app, 'peas')
      expect(readText(inPanel('[data-pantry-amount-edit]'))).toBe('Add an exact amount')

      press('[data-pantry-amount-edit]')
      await vi.waitFor(() => expect(document.activeElement).toBe(field()))
      type(field()!, '1.5')
      const unit = inPanel<HTMLSelectElement>('select')!
      unit.value = 'kg'
      unit.dispatchEvent(new Event('change', { bubbles: true }))
      press('[data-pantry-amount-save]')

      await vi.waitFor(() => expect(readText(inPanel('[data-pantry-amount-edit]'))).toBe('Exact amount: 1.5 kg'))
      expect(fake.sent.amount).toEqual({ amount: { quantity: { numerator: 3, denominator: 2 }, unit: 'kg' } })
      await vi.waitFor(() => expect(document.activeElement).toBe(inPanel('[data-pantry-amount-edit]')))

      press('[data-pantry-amount-edit]')
      await vi.waitFor(() => expect(inPanel('[data-pantry-amount-clear]')).not.toBeNull())
      press('[data-pantry-amount-clear]')

      await vi.waitFor(() => expect(fake.sent.amount).toEqual({ amount: null }))
      await vi.waitFor(() => expect(readText(inPanel('[data-pantry-amount-edit]'))).toBe('Add an exact amount'))
    })

    it('says why an amount that is not a number was not sent', async () => {
      const app = await open()
      await openItem(app, 'peas')

      press('[data-pantry-amount-edit]')
      await vi.waitFor(() => expect(field()).not.toBeNull())
      type(field()!, 'lots')
      press('[data-pantry-amount-save]')

      await vi.waitFor(() => expect(inPanel('[data-pantry-amount-problem]')).not.toBeNull())
      expect(fake.sent.amount).toBeUndefined()
    })
  })

  describe('the use-by date', () => {
    const input = () => inPanel<HTMLInputElement>('input[name="pantry-use-by"]')!
    const countSaves = (app: App) => countSent(app, 'PUT', '/use-by')
    const tileWords = (app: App) => readText(app.root.querySelector('[data-pantry-tile-words]'))

    /** The date is set before the page is mounted: Vue drops an event that looks older than its listener. */
    async function openAt(extra: Answers = {}) {
      vi.useFakeTimers({ toFake: ['Date'] })
      vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
      const app = await open(extra)
      await openItem(app, 'peas')
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] })
      vi.setSystemTime(new Date(2026, 11, 16, 10, 1))
      return app
    }
    const wait = (ms: number) => vi.advanceTimersByTimeAsync(ms)
    const leave = async () => {
      input().dispatchEvent(new FocusEvent('focusout', { bubbles: true }))
      await wait(0)
    }

    it('is saved once when typed, which shows the tile, and clearing it takes the tile away', async () => {
      const app = await openAt()
      expect(inPanel('[data-pantry-use-by-clear]')).toBeNull()

      input().focus()
      type(input(), '2026-12-18')
      await wait(599)
      expect(countSaves(app)).toBe(0)
      await wait(1)
      await leave()

      await vi.waitFor(() => expect(tileWords(app)).toBe('Use by Friday'))
      expect(countSaves(app)).toBe(1)
      expect(fake.sent.useBy).toEqual({ useBy: '2026-12-18' })

      press('[data-pantry-use-by-clear]')
      await wait(0)

      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-tile]')).toBeNull())
      expect(fake.sent.useBy).toEqual({ useBy: null })
      expect(input().value).toBe('')
    })

    it.each([
      ['on Enter', () => input().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))],
      ['on leaving the field', () => input().dispatchEvent(new FocusEvent('focusout', { bubbles: true }))],
      ['on closing the panel', () => findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))],
    ])('is saved at once %s', async (_, act) => {
      const app = await openAt()
      input().focus()
      type(input(), '2026-12-18')

      act()

      await vi.waitFor(() => expect(countSaves(app)).toBe(1), { interval: 1, timeout: 500 })
    })

    it('is saved for the item it was typed for when another item is shown', async () => {
      fake.pantry.locations[0]!.stock = [makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }]
      const app = await openAt()
      type(input(), '2026-12-18')

      nameButton(app, 'flour').click()
      await wait(0)

      await vi.waitFor(() => expect(stockOf(sid(1)).useBy).toBe('2026-12-18'))
      expect(stockOf(sid(2)).useBy).toBeUndefined()
    })

    it('ignores a date outside 2000 to 2100 while it is typed, and a half typed one', async () => {
      const app = await openAt()

      type(input(), '0202-12-18')
      await wait(1000)
      type(input(), '2101-01-01')
      await wait(1000)
      await leave()

      expect(countSaves(app)).toBe(0)
    })

    it('is cleared by leaving the field empty, not by one half typed', async () => {
      fake.pantry.locations[0]!.stock = [{ ...makePeas(), useBy: '2026-12-20' }]
      const app = await openAt()
      let halfTyped = true
      Object.defineProperty(input(), 'validity', { get: () => ({ badInput: halfTyped }), configurable: true })

      type(input(), '')
      await wait(1000)
      await leave()
      expect(countSaves(app)).toBe(0)

      halfTyped = false
      await leave()

      await vi.waitFor(() => expect(fake.sent.useBy).toEqual({ useBy: null }))
    })

    it('keeps what is being typed when an answer comes from the server', async () => {
      const app = await openAt()
      type(input(), '2026-12-18')
      await wait(200)

      choice('state', 'Low').click()
      await wait(0)
      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))

      expect(input().value).toBe('2026-12-18')
    })

    it('is not offered for an item that is out', async () => {
      fake.pantry.locations[0]!.stock = [makePeas('Out')]
      const app = await open()

      await openItem(app, 'peas')

      expect(inPanel('input[name="pantry-use-by"]')).toBeNull()
    })
  })

  describe('the recipes that use it', () => {
    const recipesPath = `${pantryPath}/stock/${sid(1)}/recipes`
    const recipe = (n: number, title: string, extra: Partial<PantryStockRecipeItem> = {}): PantryStockRecipeItem => ({
      id: `rrrr-${n}`,
      title,
      photo: null,
      totalMinutes: 45,
      missing: [],
      substituted: [],
      unrecognised: 0,
      ...extra,
    })
    const titles = () => [...findDialog()!.querySelectorAll('[data-pantry-recipe-title]')].map((title) => readText(title))

    it('are three at first, each with its time, what it needs and a link, and "Show more" shows the rest', async () => {
      fake.recipes = [recipe(1, 'Soup', { missing: ['Leek'] }), recipe(2, 'Cake', { totalMinutes: 60 }), recipe(3, 'Rice', { totalMinutes: null }), recipe(4, 'Pie')]
      const app = await open()

      await openItem(app, 'peas')

      await vi.waitFor(() => expect(titles()).toEqual(['Soup', 'Cake', 'Rice']))
      expect([...findDialog()!.querySelectorAll('[data-pantry-recipe-needs]')].map((line) => readText(line))).toEqual([
        '45 min · Buy leek',
        '1 hr · Nothing to buy',
        'Nothing to buy',
      ])
      expect(inPanel('[data-pantry-recipe]')!.getAttribute('href')).toBe('/recipes/rrrr-1')
      press('[data-pantry-more-recipes]')
      await vi.waitFor(() => expect(titles()).toEqual(['Soup', 'Cake', 'Rice', 'Pie']))
    })

    it('say "No recipe uses it." when none does, and nothing while they are read', async () => {
      let answer!: (response: Response) => void
      const app = await open({ [`GET ${recipesPath}`]: () => new Promise<Response>((resolve) => (answer = resolve)) })

      await openItem(app, 'peas')

      expect(readText(inPanel('[data-pantry-use-in]'))).toBe('Use it in')
      await vi.waitFor(() => expect(answer).toBeDefined())
      answer(Response.json({ recipes: [] }))
      await vi.waitFor(() => expect(readText(inPanel('[data-pantry-recipes-none]'))).toBe('No recipe uses it.'))
    })

    it('say they could not be read, and try again', async () => {
      let failing = true
      const app = await open({
        [`GET ${recipesPath}`]: () => (failing ? makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') : Response.json({ recipes: [recipe(1, 'Soup')] })),
      })
      await openItem(app, 'peas')
      await vi.waitFor(() => expect(readText(inPanel('[data-pantry-recipes-failed] p'))).toBe('Could not read the recipes.'))
      failing = false

      ;[...findDialog()!.querySelectorAll('button')].find((button) => readText(button) === 'Try again')!.click()

      await vi.waitFor(() => expect(titles()).toEqual(['Soup']))
    })

    it('are those of the item shown, when an older answer comes late', async () => {
      fake.pantry.locations[0]!.stock = [makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }]
      let late!: (response: Response) => void
      const app = await open({
        [`GET ${recipesPath}`]: () => new Promise<Response>((resolve) => (late = resolve)),
        [`GET ${pantryPath}/stock/${sid(2)}/recipes`]: () => Response.json({ recipes: [recipe(2, 'Bread')] }),
      })
      await openItem(app, 'peas')
      await vi.waitFor(() => expect(late).toBeDefined())

      nameButton(app, 'flour').click()
      await vi.waitFor(() => expect(titles()).toEqual(['Bread']))
      late(Response.json({ recipes: [recipe(1, 'Soup')] }))
      await new Promise((done) => setTimeout(done, 30))

      expect(titles()).toEqual(['Bread'])
    })
  })

  describe('where it is kept', () => {
    it('moves with one press, staying open, and Undo puts it back', async () => {
      const app = await open()
      await openItem(app, 'peas')
      expect(choice('places', 'Freezer').getAttribute('aria-checked')).toBe('true')

      choice('places', 'Cupboard').click()

      await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']))
      await vi.waitFor(() => expect(choice('places', 'Cupboard').getAttribute('aria-checked')).toBe('true'))
      expect(panel()).not.toBeNull()
      await expectToast('Moved Peas to Cupboard.')
      clickInToast('Undo')
      await vi.waitFor(() => expect(location(lid(1)).stock.map((s) => s.foodId)).toEqual(['peas']))
    })

    it('has a location that already holds the item off, the same words counting as the same item', async () => {
      fake.pantry = {
        locations: [
          makeFreezer([{ id: sid(1), name: 'Frozen peas mix', state: 'Have' }]),
          { ...makeCupboard(), stock: [{ id: sid(2), name: 'frozen  peas mix', state: 'Have' }] },
          { id: lid(3), name: 'Shelf', stock: [] },
        ],
        version: 3,
      }
      const app = await open()
      await vi.waitFor(() => expect(rowOfStock(app, sid(1))).not.toBeNull())

      rowOfStock(app, sid(1)).querySelector<HTMLButtonElement>('[data-pantry-open]')!.click()
      await vi.waitFor(() => expect(panel()).not.toBeNull())

      expect(['Freezer', 'Cupboard', 'Shelf'].map((label) => choice('places', label).disabled)).toEqual([false, true, false])
    })

    it('is not shown with one location', async () => {
      fake.pantry = { locations: [makeFreezer([makePeas()])], version: 3 }
      const app = await open()

      await openItem(app, 'peas')

      expect(inPanel('[data-pantry-panel-places]')).toBeNull()
    })
  })

  describe('removing it', () => {
    const findHeld = () => location(lid(1)).stock
    const remove = async (app: App, food: string) => {
      await openItem(app, food)
      press('[data-pantry-remove]')
    }

    async function removeAndUndo(app: App, stockId: string, name: string) {
      await vi.waitFor(() => expect(rowOfStock(app, stockId)).not.toBeNull())
      rowOfStock(app, stockId).querySelector<HTMLButtonElement>('[data-pantry-open]')!.click()
      await vi.waitFor(() => expect(panel()).not.toBeNull())
      press('[data-pantry-remove]')
      await vi.waitFor(() => expect(readToasts()).toEqual([`Removed ${name} from Freezer.`]))
      await vi.waitFor(() => expect(panel()).toBeNull())
      clickInToast('Undo')
    }

    it('is undone with its state, amount and use-by date', async () => {
      fake.pantry = { locations: [makeFreezer([{ ...makePeas('Low'), amount, useBy: '2026-12-30' }]), makeCupboard()], version: 3 }
      const app = await open()

      await removeAndUndo(app, sid(1), 'Peas')

      await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
      expect(findHeld()).toEqual([{ id: sid(2), foodId: 'peas', name: 'Peas', state: 'Low', amount, useBy: '2026-12-30' }])
      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))
    })

    it('is undone by stocking it again, when it had no amount or date', async () => {
      const app = await open()

      await removeAndUndo(app, sid(1), 'Peas')

      await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
      expect(fake.sent.stock).toEqual({ foodId: 'peas', state: 'Have' })
      expect(countSent(app, 'PUT', '/pantry/stock')).toBe(0)
    })

    it('is undone by its name when it is an own item', async () => {
      fake.pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Grandma’s jam', state: 'Out' }]), makeCupboard()], version: 3 }
      const app = await open()

      await removeAndUndo(app, sid(1), 'Grandma’s jam')

      await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
      expect(fake.sent.stock).toEqual({ name: 'Grandma’s jam', state: 'Out' })
    })

    it.each([
      ['stocking it', 'POST', `${pantryPath}/locations/${lid(1)}/stock`],
      ['setting its date', 'PUT', `${pantryPath}/stock`],
    ])('says why when %s is refused on Undo', async (_, method, path) => {
      fake.pantry = { locations: [makeFreezer([{ ...makePeas(), useBy: '2026-12-30' }]), makeCupboard()], version: 3 }
      const app = await open({ [`${method} ${path}`]: () => makeProblemResponse(409, 'pantry-full', 'The pantry is full.') })

      await removeAndUndo(app, sid(1), 'Peas')

      await vi.waitFor(() => expect(readToasts()).toEqual([expect.stringContaining('The pantry is full.')]))
    })

    it('offers no Undo when it is refused, and keeps the panel', async () => {
      const app = await open({ [`DELETE ${pantryPath}/stock/${sid(1)}`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })

      await remove(app, 'peas')

      await expectToast('Something went wrong.')
      expect(document.querySelector('[role="region"] li')!.textContent).not.toContain('Undo')
      expect(row(app, 'peas')).not.toBeNull()
      expect(panel()).not.toBeNull()
    })

    it.each([
      ['the household changes', () => announceHouseholdChanged()],
      ['the device’s data is cleared', () => void clearOffline()],
    ])('takes the Undo away when %s', async (_, leave) => {
      const app = await open()
      await remove(app, 'peas')
      await vi.waitFor(() => expect(readToasts()).toEqual(['Removed Peas from Freezer.']))

      leave()

      await vi.waitFor(() => expect(readToasts()).toEqual([]))
    })

    const makeStocked = () => {
      fake.pantry = {
        locations: [
          makeFreezer([{ id: sid(2), foodId: 'flour', name: 'Flour', state: 'Have' }, makePeas(), { id: sid(3), foodId: 'rice', name: 'Rice', state: 'Out' }]),
          makeCupboard(),
        ],
        version: 3,
      }
    }

    it.each([
      ['the next row', 'peas', 'rice'],
      ['the row before when the last row goes', 'rice', 'peas'],
    ])('puts focus on %s', async (_, removed, focused) => {
      makeStocked()
      const app = await open()

      await remove(app, removed)

      await vi.waitFor(() => expect(row(app, removed)).toBeNull())
      await vi.waitFor(() => expect(document.activeElement).toBe(nameButton(app, focused)))
    })

    it('puts focus on the field to add a food when no row is left in the location', async () => {
      const app = await open()

      await remove(app, 'peas')

      await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
      await vi.waitFor(() => expect(document.activeElement).toBe(foodField(app)))
    })

    it('puts focus on + on a phone when no row is left in the location', async () => {
      const app = await open({}, 390)

      await remove(app, 'peas')

      await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
      await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-pantry-add-open]')))
    })
  })

  it('leaves the row’s state button on while a change is on its way', async () => {
    let accept!: () => void
    const gate = new Promise<void>((resolve) => (accept = resolve))
    const app = await open({
      [`PUT ${pantryPath}/stock/${sid(1)}/amount`]: async () => {
        await gate
        return Response.json(fake.pantry)
      },
    })
    await openItem(app, 'peas')
    press('[data-pantry-amount-edit]')
    await vi.waitFor(() => expect(inPanel('input[name="pantry-amount"]')).not.toBeNull())
    type(inPanel<HTMLInputElement>('input[name="pantry-amount"]')!, '2')

    press('[data-pantry-amount-save]')

    await vi.waitFor(() => expect(inPanel<HTMLButtonElement>('[data-pantry-remove]')!.disabled).toBe(true))
    expect(stateButton(app, 'peas').disabled).toBe(false)
    accept()
  })
})

describe('an own item', () => {
  const mix = () => ({ id: sid(1), name: 'Frozen peas mix', state: 'Low' as const })
  const ownRow = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-stock][data-own-item]')

  async function openOwn(app: App) {
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())
    ownRow(app)!.querySelector<HTMLButtonElement>('[data-pantry-open]')!.click()
    await vi.waitFor(() => expect(panel()).not.toBeNull())
  }

  async function openSearch(app: App) {
    await openOwn(app)
    press('[data-pantry-link]')
    await vi.waitFor(() => expect(inPanel('input[type="search"]')).not.toBeNull())
  }

  const search = () => inPanel<HTMLInputElement>('input[type="search"]')!
  const useFlour = async () => {
    type(search(), 'flour')
    await vi.waitFor(() => expect(inPanel('[data-food-id="flour"]')).not.toBeNull(), { timeout: 2000 })
    press('[data-food-id="flour"] [data-pantry-add-food]')
  }

  beforeEach(() => {
    fake.pantry = { locations: [makeFreezer([mix()]), makeCupboard()], version: 3 }
  })

  it('is a row like any other', async () => {
    const app = await open()
    await vi.waitFor(() => expect(ownRow(app)).not.toBeNull())

    expect(ownRow(app)!.hasAttribute('data-food-id')).toBe(false)
    expect(readText(ownRow(app)!.querySelector('[data-pantry-stock-name]'))).toBe('Frozen peas mix')
  })

  it('offers Choose a food in its panel, and a food does not', async () => {
    const app = await open()
    await openOwn(app)
    expect(readText(inPanel('[data-pantry-link]'))).toBe('Choose a food')
    await closePanel()
    stockOf(sid(1)).foodId = 'flour'
    await clearOffline()
    leavePantry()
    const again = await open()

    await openItem(again, 'flour')

    expect(inPanel('[data-pantry-link]')).toBeNull()
  })

  it('becomes the food chosen for it, searching from its words, in the panel', async () => {
    const app = await open()
    await openSearch(app)
    expect(search().value).toBe('Frozen peas mix')
    expect(document.body.querySelectorAll('[role="dialog"]')).toHaveLength(1)

    await useFlour()

    await vi.waitFor(() => expect(inPanel('input[type="search"]')).toBeNull())
    expect(fake.sent.link).toEqual({ foodId: 'flour' })
    await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
    expect(readText(findDialog()!.querySelector('h2'))).toBe('Flour')
  })

  it('keeps the search when the food is refused', async () => {
    const app = await open({ [`PUT ${pantryPath}/stock/${sid(1)}/food`]: () => makeProblemResponse(409, 'pantry-food-already-stocked', 'Already there.') })
    await openSearch(app)

    await useFlour()

    await expectToast('already in the location')
    expect(search().value).toBe('flour')
  })

  it('lists a food the location already holds, and has no row for the words themselves', async () => {
    fake.pantry = { locations: [makeFreezer([mix(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Out' }])], version: 3 }
    const app = await open()
    await openSearch(app)

    type(search(), 'flour')

    await vi.waitFor(() => expect(inPanel('[data-food-id="flour"]')).not.toBeNull(), { timeout: 2000 })
    expect(inPanel('[data-pantry-typed]')).toBeNull()
  })
})
