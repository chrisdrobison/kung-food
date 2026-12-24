import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useLiveStore } from '@/features/live/useLiveStore'
import { makeProblemResponse } from '@/test/authFakes'
import { hubs } from '@/test/liveHubFake'
import { chooseFromMenu, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import {
  bump,
  fake,
  foodField,
  leavePantry,
  lid,
  listPath,
  location,
  makeCupboard,
  makeFreezer,
  makePeas,
  open,
  pantryPath,
  panel,
  putOnList,
  reads,
  resetPantry,
  row,
  sid,
  stateButton,
  type,
  withModel,
  type App,
} from '@/test/pantryPage'
import { findDialog, readText } from '@/test/queries'
import { householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

async function choosePantryMenuItem(app: App, item: string) {
  await chooseFromMenu(findMenuButton(app.root, 'More for the pantry')!, item)
}

async function openManageLocations(app: App) {
  await choosePantryMenuItem(app, 'Manage locations')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function chooseLocationRow(location: string, item: string) {
  const line = findDialog()!.querySelector<HTMLElement>(`[data-pantry-location-row][data-location-id="${location}"]`)!
  await chooseFromMenu(line.querySelector<HTMLButtonElement>('button[aria-haspopup="menu"]')!, item)
  return line
}

const stock = (n: number, name: string, state: 'Have' | 'Low' | 'Out' = 'Have', useBy?: string) => ({ id: sid(n), foodId: name.toLowerCase(), name, state, useBy })

beforeEach(resetPantry)
afterEach(leavePantry)

describe('the pantry page', () => {
  it('is just the form for a first location when the household has none', async () => {
    fake.pantry = { locations: [], version: 0 }
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('input[name="pantry-location"]')).not.toBeNull())
    expect(readText(app.root.querySelector('h1'))).toBe('Pantry')
    expect(readText(app.root.querySelector('[data-pantry-add-location]'))).toBe('Add a location')
    expect(app.root.querySelector('[data-pantry-location]')).toBeNull()
    expect(findMenuButton(app.root, 'More for the pantry')).toBeNull()
    expect(readText(app.root.querySelector('[data-pantry-page]'))).not.toContain('such as')
  })

  it('adds a first location, which then offers a field to add foods, with focus in it and nothing floating', async () => {
    fake.pantry = { locations: [], version: 0 }
    const app = await open()
    await vi.waitFor(() => expect(app.root.querySelector('input[name="pantry-location"]')).not.toBeNull())

    type(app.root.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, ' Freezer ')
    app.root.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-location]')).not.toBeNull())
    expect(fake.sent.addLocation).toEqual({ name: ' Freezer ' })
    expect(readText(app.root.querySelector('[data-pantry-location] h2'))).toBe('Freezer')
    await vi.waitFor(() => expect(document.activeElement).toBe(foodField(app)))
    expect(app.root.querySelector('[data-combobox-panel]')).toBeNull()
    expect(app.root.querySelector('input[name="pantry-location"]')).toBeNull()
  })

  it('shows each location with how many items it has, and a row as a name and a state only', async () => {
    fake.pantry.locations[0]!.stock = [{ ...makePeas('Low'), amount: { quantity: { numerator: '1', denominator: '1' }, unit: 'kg' }, useBy: '2030-01-01' }]
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

    const sections = [...app.root.querySelectorAll('[data-pantry-location]')]
    expect(sections.map((s) => readText(s.querySelector('h2')))).toEqual(['Freezer', 'Cupboard'])
    expect(sections.map((s) => s.getAttribute('data-location-id'))).toEqual([lid(1), lid(2)])
    expect(sections.map((s) => readText(s.querySelector('[data-pantry-location-count]')))).toEqual(['1 item', '0 items'])
    expect(readText(row(app, 'peas'))).toBe('PeasLow')
  })

  describe('use these first', () => {
    beforeEach(() => {
      vi.useFakeTimers({ toFake: ['Date'] })
      vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
      fake.pantry.locations[0]!.stock = [
        stock(1, 'Cream', 'Have', '2026-12-16'),
        stock(2, 'Yogurt', 'Low', '2026-12-17'),
        stock(3, 'Shrimp', 'Have', '2026-12-18'),
        stock(4, 'Ham', 'Have', '2026-12-19'),
        stock(5, 'Peas', 'Have', '2027-02-01'),
      ]
    })

    const names = (app: App) => [...app.root.querySelectorAll('[data-pantry-tile-name]')].map((name) => readText(name))

    it('has three tiles, soonest first, and "1 more" shows the rest', async () => {
      const app = await open()
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-tile]')).not.toBeNull())

      expect(readText(app.root.querySelector('[data-pantry-use-first] h2'))).toBe('Use these first')
      expect(names(app)).toEqual(['Cream', 'Yogurt', 'Shrimp'])
      expect([...app.root.querySelectorAll('[data-pantry-tile]')].map((tile) => [readText(tile.querySelector('[data-pantry-tile-words]')), tile.getAttribute('data-tone')])).toEqual([
        ['Use today', 'bad'],
        ['Use by tomorrow', 'caution'],
        ['Use by Friday', 'caution'],
      ])
      const more = app.root.querySelector<HTMLButtonElement>('[data-pantry-more-tiles]')!
      expect(readText(more)).toBe('1 more')
      more.click()

      await vi.waitFor(() => expect(names(app)).toEqual(['Cream', 'Yogurt', 'Shrimp', 'Ham']))
    })

    it('goes by the new day when the page is shown again after midnight', async () => {
      const app = await open()
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-tile]')).not.toBeNull())

      vi.setSystemTime(new Date(2026, 11, 17, 7, 0))
      document.dispatchEvent(new Event('visibilitychange'))

      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-pantry-tile-words]'))).toBe('Use-by date was 16 Dec'))
    })

    it('opens the item of a tile, with its use-by words in their tone, and gives focus back to the tile', async () => {
      const app = await open()
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-tile]')).not.toBeNull())
      const tile = app.root.querySelector<HTMLButtonElement>('[data-pantry-tile]')!

      tile.focus()
      tile.click()

      await vi.waitFor(() => expect(panel()).not.toBeNull())
      expect(panel()!.getAttribute('data-stock-id')).toBe(sid(1))
      const described = findDialog()!.getAttribute('aria-describedby')!
      expect(readText(document.getElementById(described))).toBe('Use today')
      expect(document.getElementById(described)!.className).toContain('text-tone-bad-ink')
      expect(tile.hasAttribute('data-selected')).toBe(true)
      findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      await vi.waitFor(() => expect(panel()).toBeNull())
      await vi.waitFor(() => expect(document.activeElement).toBe(tile))
    })
  })

  describe('low and out', () => {
    const line = (app: App) => readText(app.root.querySelector('[data-pantry-low-words]'))
    const button = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-low-add]')

    beforeEach(() => {
      fake.pantry.locations[0]!.stock = [stock(1, 'Eggs', 'Low'), stock(2, 'Flour', 'Low'), stock(3, 'Beans', 'Low'), stock(4, 'Masala', 'Out')]
      putOnList({ text: 'Flour', foodId: 'flour' }, { text: 'Beans', foodId: 'beans', checked: true }, { text: 'Masala', foodId: 'masala' })
    })

    it('says how many are on the list and adds the one that is not', async () => {
      const app = await open()
      await vi.waitFor(() => expect(button(app)).not.toBeNull())
      expect(line(app)).toBe('4 items are low or out, and 3 are on your list.')
      expect(readText(button(app))).toBe('Add eggs to shopping')

      button(app)!.click()

      await vi.waitFor(() => expect(line(app)).toBe('4 items are low or out, and all are on your list.'))
      expect(fake.sent.added).toEqual(['Eggs'])
      expect(button(app)).toBeNull()
      await expectToast('Added eggs to the shopping list.')
    })

    it('adds every one that is not on the list, and says how many', async () => {
      putOnList()
      const app = await open()
      await vi.waitFor(() => expect(button(app)).not.toBeNull())
      expect(readText(button(app))).toBe('Add 4 to shopping')

      button(app)!.click()

      await expectToast('Added 4 items to the shopping list.')
      expect(fake.sent.added).toEqual(['Masala', 'Beans', 'Eggs', 'Flour'])
    })

    it('has the count only and no button when the list could not be read', async () => {
      const app = await open({ [`GET ${listPath}`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })

      await vi.waitFor(() => expect(line(app)).toBe('4 items are low or out.'))
      expect(button(app)).toBeNull()
    })
  })

  describe('the header', () => {
    const openMenuEntries = async (app: App) => {
      await openMenu(findMenuButton(app.root, 'More for the pantry')!)
      return findMenuEntries().map((entry) => readText(entry))
    }

    it('has Scan a barcode as its button with no model, and no photo or receipt', async () => {
      const app = await open()
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-scan-open]')).not.toBeNull())

      expect(readText(app.root.querySelector('header [data-pantry-scan-open]'))).toBe('Scan a barcode')
      expect(app.root.querySelector('[data-pantry-photo]')).toBeNull()
      expect(await openMenuEntries(app)).toEqual(['Add a location', 'Manage locations'])
    })

    it('has From a photo as its button with a model, and the rest in its menu', async () => {
      const app = await open(withModel)
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-photo]')).not.toBeNull())

      expect(readText(app.root.querySelector('header [data-pantry-photo]'))).toBe('From a photo')
      expect(await openMenuEntries(app)).toEqual(['From a receipt', 'Scan a barcode', 'Add a location', 'Manage locations'])
    })

    it('has icon buttons on a phone, with + named "Add an item"', async () => {
      const app = await open(withModel, 390)
      await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-photo]')).not.toBeNull())

      expect(app.root.querySelector('[data-pantry-photo]')!.getAttribute('aria-label')).toBe('From a photo')
      expect(app.root.querySelector('[data-pantry-add-open]')!.getAttribute('aria-label')).toBe('Add an item')
    })
  })

  it('asks before it removes a location that holds foods, and says they go too', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(1), 'Remove')

    await vi.waitFor(() => expect(readText(findDialog())).toContain('Remove Freezer and the 1 item in it?'))
    expect(fake.sent.removedLocation).toBeUndefined()
    findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-location-remove-confirm]')!.click()

    await vi.waitFor(() => expect(fake.sent.removedLocation).toBe(lid(1)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(row(app, 'peas')).toBeNull()
  })

  it('removes an empty location at once', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(2), 'Remove')

    await vi.waitFor(() => expect(fake.sent.removedLocation).toBe(lid(2)))
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(1))
    expect(readText(findDialog())).not.toContain('Remove Cupboard and')
  })

  it('keeps the four things to do with a location in a menu, with the ends of the order not offered to move further', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)
    const line = (id: string) => findDialog()!.querySelector<HTMLElement>(`[data-pantry-location-row][data-location-id="${id}"]`)!

    expect(line(lid(1)).querySelectorAll('button')).toHaveLength(1)
    await openMenu(line(lid(1)).querySelector('button')!)
    expect(findMenuEntries().map((e) => [readText(e), e.hasAttribute('data-disabled')])).toEqual([
      ['Rename', false],
      ['Move up', true],
      ['Move down', false],
      ['Remove', false],
    ])
  })

  it('sends the whole order when a location moves down', async () => {
    const app = await open()
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    await chooseLocationRow(lid(1), 'Move down')

    await vi.waitFor(() => expect(fake.sent.order).toEqual({ locationIds: [lid(2), lid(1)] }))
    await vi.waitFor(() =>
      expect([...app.root.querySelectorAll('[data-pantry-location]')].map((s) => s.getAttribute('data-location-id'))).toEqual([lid(2), lid(1)]),
    )
  })

  it('renames a location, with Save as a second button and Done the one filled button', async () => {
    const app = await open({
      [`PUT ${pantryPath}/locations/${lid(2)}`]: async (request) => {
        fake.sent.rename = await request.json()
        location(lid(2)).name = (fake.sent.rename as { name: string }).name
        return bump()
      },
    })
    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    await openManageLocations(app)

    const line = await chooseLocationRow(lid(2), 'Rename')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('name')).toBe('pantry-location-name'))
    type(line.querySelector<HTMLInputElement>('input[name="pantry-location-name"]')!, 'Pantry shelf')
    const save = line.querySelector<HTMLButtonElement>('[data-pantry-location-rename-save]')!
    expect(save.className).toContain('ring-edge')
    expect(findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-locations-done]')!.className).not.toContain('ring-edge')
    save.click()

    await vi.waitFor(() => expect(fake.sent.rename).toEqual({ name: 'Pantry shelf' }))
    expect(document.activeElement).toBe(line.querySelector('button[aria-haspopup="menu"]'))
    await vi.waitFor(() =>
      expect(readText(app.root.querySelector(`[data-pantry-location][data-location-id="${lid(2)}"] h2`))).toBe('Pantry shelf'),
    )
  })

  describe('adding a location from the menu of the pantry', () => {
    it('opens a small dialog that closes when the server accepted the name', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())

      await choosePantryMenuItem(app, 'Add a location')
      await vi.waitFor(() => expect(findDialog()).not.toBeNull())
      expect(findDialog()!.querySelector('label')!.textContent).toContain('New location')
      type(findDialog()!.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, 'Fridge')
      expect(readText(findDialog()!.querySelector('[data-pantry-add-location]'))).toBe('Add a location')
      findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

      await vi.waitFor(() => expect(findDialog()).toBeNull())
      expect(fake.sent.addLocation).toEqual({ name: 'Fridge' })
      expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(3)
    })

    it('says in a sentence inside the dialog when the name is taken, and stays open', async () => {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      await choosePantryMenuItem(app, 'Add a location')
      await vi.waitFor(() => expect(findDialog()).not.toBeNull())

      type(findDialog()!.querySelector<HTMLInputElement>('input[name="pantry-location"]')!, 'freezer')
      findDialog()!.querySelector<HTMLButtonElement>('[data-pantry-add-location]')!.click()

      await expectToast('A location with that name already exists.')
      expect(app.root.querySelectorAll('[data-pantry-location]')).toHaveLength(2)

      findDialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
      await vi.waitFor(() => expect(findDialog()).toBeNull())
      await vi.waitFor(() => expect(readToasts()).toEqual([]))
    })
  })

  it('says it could not load, and tries again', async () => {
    let failing = true
    const app = await open({
      [`GET ${pantryPath}`]: () => (failing ? makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') : Response.json(fake.pantry)),
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-failed]')).not.toBeNull())
    failing = false
    app.button('Try again').click()

    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(app.root.querySelector('[data-pantry-failed]')).toBeNull()
  })

  it('says it needs a connection when offline and never asks the server', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-offline]')).not.toBeNull())
    expect(readText(app.root.querySelector('[data-pantry-offline]'))).toBe('The pantry needs a connection.')
    expect(readText(app.root.querySelector('h1'))).toBe('Pantry')
    expect(app.requests.some((r) => r.url.endsWith('/pantry'))).toBe(false)
  })

  describe('while others change it', () => {
    async function openConnectedApp() {
      const app = await open()
      await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
      useLiveStore().connect(() => Promise.resolve(householdId))
      await vi.waitFor(() => expect(useLiveStore().live).toBe(true))
      await new Promise((done) => setTimeout(done, 50))
      return { app, hub: hubs[0]!, before: reads(app) }
    }

    it('reads again once for a notice of a newer version, and not for one it already holds', async () => {
      const { app, hub, before } = await openConnectedApp()
      fake.pantry = { locations: [makeFreezer([makePeas(), { id: sid(2), foodId: 'flour', name: 'Flour', state: 'Low' }]), makeCupboard()], version: 4 }

      hub.emit({ entity: 'pantry', version: 4 })

      await vi.waitFor(() => expect(row(app, 'flour')).not.toBeNull())
      expect(reads(app)).toBe(before + 1)

      hub.emit({ entity: 'pantry', version: 4 })
      hub.emit({ entity: 'pantry', version: 2 })
      await new Promise((done) => setTimeout(done, 50))
      expect(reads(app)).toBe(before + 1)
    })

    it('does not read again for the echo of its own change', async () => {
      const { app, hub, before } = await openConnectedApp()

      stateButton(app, 'peas').click()
      await vi.waitFor(() => expect(fake.sent.state).toEqual({ state: 'Low' }), { timeout: 2000 })
      await new Promise((done) => setTimeout(done, 50))
      hub.emit({ entity: 'pantry', version: Number(fake.pantry.version) })
      await new Promise((done) => setTimeout(done, 50))

      expect(reads(app)).toBe(before)
    })

    it('says changes from others may be late when the connection is down, and Refresh reads again', async () => {
      const { app, before } = await openConnectedApp()
      fake.pantry = { locations: [makeFreezer(), makeCupboard()], version: 9 }

      useLiveStore().late = true

      await vi.waitFor(() => expect(readText(app.root.querySelector('[data-pantry-live-down]'))).toContain('Changes from others may be late.'))
      app.root.querySelector<HTMLButtonElement>('[data-pantry-refresh]')!.click()
      await vi.waitFor(() => expect(row(app, 'peas')).toBeNull())
      expect(reads(app)).toBe(before + 1)
    })
  })
})
