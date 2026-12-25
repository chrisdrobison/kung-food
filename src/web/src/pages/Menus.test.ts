import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { findRequests, readText, findDialog } from '@/test/queries'
import { listedDishes, makeListed, makeNewYear, menuId, menuPath, menusPath, openMenuList, openMenuPage, readBodies } from '@/test/menuFakes'
import { chooseFromMenu, readMenuEntries } from '@/test/menus'

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 20, 10, 0))
  localStorage.clear()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

const readCards = (root: ParentNode) => [...root.querySelectorAll('[data-menu-card]')].map((card) => [...card.querySelectorAll('[data-menu-name],[data-menu-when],[data-menu-card-dish],[data-menu-card-empty],[data-menu-facts]')].map(readText))

const setInput = (name: string, value: string) => {
  const input = document.querySelector<HTMLInputElement>(`input[name="${name}"]`)!
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}
const readInput = (name: string) => document.querySelector<HTMLInputElement>(`input[name="${name}"]`)!.value
const clickInBody = (selector: string) => document.querySelector<HTMLButtonElement>(selector)!.click()

describe('the list of menus', () => {
  it('shows a menu coming up as a card that says it all and leads to it, and a past one as a row', async () => {
    const app = await openMenuList([
      makeListed('New Year’s Eve', '2026-12-31', { id: menuId, people: 8, firstStartAt: '2026-12-31T15:00:00', dishes: listedDishes('Caprese salad', 'Lentil soup', 'Roast lamb', 'Lemon cake') }),
      makeListed('Thanksgiving', '2026-11-26', { dishes: listedDishes('Lentil soup', 'Roast lamb') }),
    ])

    expect(readCards(app.root)).toEqual([['New Year’s Eve', 'Thursday 31 December, 7:00 pm', 'Caprese salad', 'Lentil soup', 'Roast lamb', 'Lemon cake', 'For 8 · first start 3:00 pm']])
    const card = app.root.querySelector('[data-menu-card]')!
    expect(card.getAttribute('href')).toBe(`/menus/${menuId}`)
    expect(card.querySelectorAll('[data-recipe-cover]')).toHaveLength(4)
    expect([...app.root.querySelectorAll('[data-menu-past-row] > span')].map(readText)).toEqual(['Thanksgiving', 'Thu 26 Nov · Lentil soup, Roast lamb'])
  })

  it('says a menu has no dishes yet', async () => {
    const app = await openMenuList([makeListed('Empty', '2026-12-21')])

    expect(readCards(app.root)).toEqual([['Empty', 'Monday 21 December, 7:00 pm', 'No dishes yet']])
  })

  it('asks for what a new menu lacks and sends nothing, then makes it and opens it', async () => {
    const app = await openMenuList([], {
      [`POST ${menusPath}`]: () => Response.json(makeNewYear({ dishes: [], timeline: [] }), { status: 201 }),
      [`GET ${menuPath}`]: () => Response.json(makeNewYear({ dishes: [], timeline: [] })),
    })

    app.root.querySelector<HTMLButtonElement>('[data-new-menu]')!.click()
    await vi.waitFor(() => expect(document.querySelector('[data-menu-form]')).not.toBeNull())
    expect([readInput('menu-date'), readInput('menu-time'), readInput('menu-people')]).toEqual(['', '18:00', '4'])
    setInput('menu-people', '0')
    clickInBody('[data-menu-save]')

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('Enter how many people, from 1 to 100.'))
    expect(findDialog()!.textContent).toContain('Give the menu a name.')
    expect(findDialog()!.textContent).toContain('Choose the day.')
    expect(findRequests(app, 'POST', menusPath)).toHaveLength(0)

    setInput('menu-name', 'New Year’s Eve')
    setInput('menu-date', '2026-12-31')
    setInput('menu-people', '8')
    clickInBody('[data-menu-save]')

    await vi.waitFor(() => expect(app.where().path).toBe(`/menus/${menuId}`))
    expect(await readBodies(app, 'POST', menusPath)).toEqual([{ name: 'New Year’s Eve', date: '2026-12-31', serveTime: '18:00', people: 8 }])
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-menu-facts]'))).toBe('For 8'))
  })

  it('switches everything that changes a menu off with no connection, and says why', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    const app = await openMenuList([])

    expect(readText(app.root.querySelector('[data-menus-offline]'))).toBe('Menus need a connection.')
    expect(app.root.querySelector<HTMLButtonElement>('[data-new-menu]')!.disabled).toBe(true)
  })
})

describe('a menu', () => {
  it('opens a menu made with no people with no "For", and can be given people', async () => {
    const app = await openMenuPage(makeNewYear({ people: undefined }), { [`PUT ${menuPath}`]: () => Response.json(makeNewYear({ people: 8 })) })

    expect(readText(app.root.querySelector('[data-menu-facts]'))).toBe('First start 3:00 pm')
    const trigger = app.root.querySelector<HTMLButtonElement>('button[aria-label="More for this menu"]')!
    await chooseFromMenu(trigger, 'Edit')
    await vi.waitFor(() => expect(document.querySelector('[data-menu-form]')).not.toBeNull())
    expect(readInput('menu-people')).toBe('')
    expect(findDialog()!.textContent).toContain('Dishes that serve everyone change with it.')
    setInput('menu-people', '8')
    clickInBody('[data-menu-save]')

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-menu-facts]'))).toBe('For 8 · first start 3:00 pm'))
    expect(await readBodies(app, 'PUT', menuPath)).toEqual([{ name: 'New Year’s Eve', date: '2026-12-31', serveTime: '19:00', people: 8 }])
  })

  it('has nothing to press that changes it with no connection, and says why', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    const app = await openMenuPage(makeNewYear())

    expect(readText(app.root.querySelector('[data-menu-offline]'))).toBe('Menus need a connection.')
    expect(app.root.querySelector<HTMLButtonElement>('[data-menu-add]')!.disabled).toBe(true)
    expect([...app.root.querySelectorAll<HTMLButtonElement>('[data-menu-dish-change]')].map((button) => button.disabled)).toEqual([true, true])
    const trigger = app.root.querySelector<HTMLButtonElement>('button[aria-label="More for this menu"]')!
    const entries = await readMenuEntries(trigger)
    expect(entries.map((entry) => entry.hasAttribute('data-disabled'))).toEqual([true, true])
  })
})
