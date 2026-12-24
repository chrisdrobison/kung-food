import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FoundFoodDetail } from '@/api'
import { makeProblemResponse } from '@/test/authFakes'
import { findMenuButton } from '@/test/menus'
import {
  base,
  clickInToast,
  countSent,
  fake,
  foodField,
  leavePantry,
  lid,
  location,
  makeCupboard,
  makeFound,
  makeFreezer,
  makePeas,
  openReady,
  pantryPath,
  resetPantry,
  row,
  sid,
  stockOf,
  type,
  type Answers,
  type App,
} from '@/test/pantryPage'
import { readText } from '@/test/queries'
import { expectToast, readToasts } from '@/test/toasts'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))

const addBox = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-add-box]')!
const findResult = (app: App, food: string) => app.root.querySelector<HTMLElement>(`[data-pantry-food-result][data-food-id="${food}"]`)
const readResult = (app: App, food: string) =>
  [...findResult(app, food)!.querySelectorAll('[data-pantry-result-part]')].map((part) => readText(part))
const findPlace = (app: App, id: string) => app.root.querySelector<HTMLButtonElement>(`[data-pantry-add-place="${id}"]`)!
const addPlaces = (app: App) => app.root.querySelectorAll('[data-pantry-add-place]')

/** Chooses where to add to, among the chips under the field. */
async function choosePlace(app: App, id: string) {
  if (!findPlace(app, id)) foodField(app).focus()
  await vi.waitFor(() => expect(findPlace(app, id)).not.toBeNull())
  findPlace(app, id).click()
}

const plus = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-add-open]')!

/** Focuses the add field and types, as a member does. */
function typeInAddBox(app: App, typed: string) {
  foodField(app).focus()
  type(foodField(app), typed)
}

async function findFood(app: App, typed: string) {
  typeInAddBox(app, typed)
  await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-food-result],[data-pantry-food-nothing]')).not.toBeNull(), { timeout: 2000 })
}

const findTypedRow = (app: App) => app.root.querySelector<HTMLElement>('[data-pantry-food-result][data-pantry-typed]')
const listRows = (app: App) =>
  [...app.root.querySelectorAll('[data-pantry-add-box] [data-pantry-food-result]')].map((result) =>
    [...result.querySelectorAll('[data-pantry-result-part]')].map((part) => readText(part)),
  )

const press = (app: App, key: string) => foodField(app).dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
const pause = (ms: number) => new Promise((done) => setTimeout(done, ms))
const answerFoods = (...foods: FoundFoodDetail[]): Answers => ({ [`GET ${base}/foods`]: () => Response.json(foods) })

beforeEach(resetPantry)
afterEach(leavePantry)

describe('adding a food', () => {
  it('puts it in the only location as Have, empties the field and keeps focus there, and says what was added', async () => {
    fake.pantry = { locations: [makeFreezer()], version: 3 }
    const app = await openReady()
    expect(app.root.querySelector('[data-pantry-add-place]')).toBeNull()

    await findFood(app, 'pea')
    expect(readResult(app, 'peas')).toEqual(['Peas', 'Add'])
    findResult(app, 'peas')!.click()

    await vi.waitFor(() => expect(row(app, 'peas')).not.toBeNull())
    expect(fake.sent.stock).toEqual({ foodId: 'peas', state: 'Have' })
    await vi.waitFor(() => expect(foodField(app).value).toBe(''))
    expect(document.activeElement).toBe(foodField(app))
    await vi.waitFor(() => expect(readToasts()).toEqual(['Added Peas to Freezer.']))
  })

  it('has no field to add to in a place of its own: the locations to add to float under the field as soon as it is in use', async () => {
    const app = await openReady()
    expect(app.root.querySelector('header [data-pantry-add-box]')).not.toBeNull()
    expect(addPlaces(app)).toHaveLength(0)

    foodField(app).focus()

    await vi.waitFor(() => expect(addPlaces(app)).toHaveLength(2))
    const group = addBox(app).querySelector('[data-combobox-panel] [role="group"]')!
    expect(readText(app.root.querySelector(`[id="${group.getAttribute('aria-labelledby')}"]`))).toBe('Add to')
    const readPressed = (on: App) => [lid(1), lid(2)].map((id) => findPlace(on, id).getAttribute('aria-pressed'))
    expect(readPressed(app)).toEqual(['true', 'false'])

    findPlace(app, lid(2)).focus()
    expect(addPlaces(app)).toHaveLength(2)
    findPlace(app, lid(2)).click()
    await findFood(app, 'flo')
    findResult(app, 'flour')!.click()

    await vi.waitFor(() => expect(readToasts()).toEqual(['Added Flour to Cupboard.']))
    expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['flour'])
    leavePantry()
    const again = await openReady()
    foodField(again).focus()
    await vi.waitFor(() => expect(addPlaces(again)).toHaveLength(2))
    expect(readPressed(again)).toEqual(['false', 'true'])
  })

  it('restocks a food the chosen location is out of, and adds no second one', async () => {
    fake.pantry = { locations: [makeFreezer([makePeas('Out')]), makeCupboard()], version: 3 }
    const app = await openReady()

    await findFood(app, 'pea')
    expect(readResult(app, 'peas')).toEqual(['Peas', 'Out', 'Restock'])
    findResult(app, 'peas')!.click()

    await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Have'))
    expect(fake.sent.state).toEqual({ state: 'Have' })
    expect(countSent(app, 'POST', '/stock')).toBe(0)
    await vi.waitFor(() => expect(readToasts()).toEqual(['Restocked Peas in Freezer.']))
  })

  it('says a food the chosen location has, and picking it changes nothing', async () => {
    const app = await openReady()

    await findFood(app, 'pea')
    expect(readResult(app, 'peas')).toEqual(['Peas', 'Have', 'Already here'])
    findResult(app, 'peas')!.click()

    await vi.waitFor(() => expect(readToasts()).toEqual(['Peas is already in Freezer.']))
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
    expect(foodField(app).value).toBe('pea')
  })

  it('says where else a food is held, else which other name matched', async () => {
    const app = await openReady(answerFoods(makeFound('peas', 'Peas', { matchedName: 'garden peas' }), makeFound('green-onion', 'Green onion', { matchedName: 'scallion' })))
    await choosePlace(app, lid(2))

    await findFood(app, 'a')

    expect(readResult(app, 'peas')).toEqual(['Peas', 'In Freezer', 'Add'])
    expect(readResult(app, 'green-onion')).toEqual(['Green onion', 'scallion', 'Add'])
  })

  it('adds the exact match on Enter pressed before the results arrive, and only once', async () => {
    const app = await openReady(answerFoods(makeFound('flour', 'Flour'), makeFound('peas', 'Peas', { exact: true })))

    typeInAddBox(app, 'peas')
    press(app, 'Enter')
    press(app, 'Enter')
    await choosePlace(app, lid(2))

    await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']), { timeout: 2000 })
    await pause(400)
    expect(countSent(app, 'POST', '/stock')).toBe(1)
    expect(foodField(app).value).toBe('')
    expect(document.activeElement).toBe(foodField(app))
  })

  it('adds exactly what was typed on Enter when no food has that name, waiting for the results first', async () => {
    const app = await openReady()
    await choosePlace(app, lid(2))

    typeInAddBox(app, 'chili crisp')
    press(app, 'Enter')
    expect(countSent(app, 'POST', '/stock')).toBe(0)

    await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.name)).toEqual(['chili crisp']), { timeout: 2000 })
    expect(fake.sent.stock).toEqual({ name: 'chili crisp', state: 'Have' })
    await expectToast('Added chili crisp to Cupboard.')
    expect(foodField(app).value).toBe('')
  })

  it('ends the list with the typed text, after the foods and the own items that hold it', async () => {
    fake.pantry = {
      locations: [
        makeFreezer([{ id: sid(1), name: 'Peas and carrots mix', state: 'Low' }]),
        { ...makeCupboard(), stock: [{ id: sid(2), name: 'Split PEA soup', state: 'Have' }, { id: sid(3), name: 'Dog food', state: 'Have' }] },
      ],
      version: 3,
    }
    const app = await openReady(answerFoods(makeFound('peas', 'Peas')))
    await choosePlace(app, lid(2))

    await findFood(app, 'pea')

    expect(listRows(app)).toEqual([
      ['Peas', 'Add'],
      ['Peas and carrots mix', 'In Freezer', 'Add'],
      ['Split PEA soup', 'Have', 'Already here'],
      ['“pea”', 'New item', 'Add'],
    ])
  })

  it('restocks an own item of the chosen location, and takes it on Enter instead of adding the words again', async () => {
    fake.pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Chili Crisp', state: 'Out' }])], version: 3 }
    const app = await openReady(answerFoods())

    await findFood(app, 'chili crisp')
    expect(listRows(app)).toEqual([['Chili Crisp', 'Out', 'Restock']])
    press(app, 'Enter')

    await vi.waitFor(() => expect(stockOf(sid(1)).state).toBe('Have'))
    expect(countSent(app, 'POST', '/stock')).toBe(0)
    await expectToast('Restocked Chili Crisp in Freezer.')
  })

  it('adds an own item held elsewhere under its own words on Enter, with no row that calls it new', async () => {
    fake.pantry = { locations: [makeFreezer([{ id: sid(1), name: 'Chili Crisp', state: 'Have' }]), makeCupboard()], version: 3 }
    const app = await openReady(answerFoods())
    await choosePlace(app, lid(2))

    await findFood(app, 'chili crisp')
    expect(listRows(app)).toEqual([['Chili Crisp', 'In Freezer', 'Add']])
    press(app, 'Enter')

    await vi.waitFor(() => expect(fake.sent.stock).toEqual({ name: 'Chili Crisp', state: 'Have' }))
  })

  it.each([
    ['a food has exactly that name', () => answerFoods(makeFound('peas', 'Peas', { exact: true })), 'peas'],
    ['the text has no letter or digit', () => answerFoods(), '!!'],
  ])('has no row for the typed text when %s', async (_, answers, typed) => {
    const app = await openReady(answers())

    await findFood(app, typed)

    expect(findTypedRow(app)).toBeNull()
  })

  it('takes the row for the typed text away while the results are for an earlier text', async () => {
    let hold = false
    const app = await openReady({ [`GET ${base}/foods`]: () => (hold ? new Promise<Response>(() => {}) : Response.json([makeFound('peas', 'Peas')])) })
    await findFood(app, 'p')
    expect(findTypedRow(app)).not.toBeNull()

    hold = true
    typeInAddBox(app, 'pe')

    await vi.waitFor(() => expect(findTypedRow(app)).toBeNull())
    expect(findResult(app, 'peas')).not.toBeNull()
  })

  it('still offers the typed text when the search failed, and undoes by what the server added under its own name', async () => {
    const app = await openReady({ [`GET ${base}/foods`]: () => makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') })
    await choosePlace(app, lid(2))
    typeInAddBox(app, 'flour')
    await vi.waitFor(() => expect(findTypedRow(app)).not.toBeNull(), { timeout: 2000 })
    expect(app.root.querySelector('[data-pantry-search-failed]')).not.toBeNull()

    findTypedRow(app)!.click()

    await expectToast('Added Flour to Cupboard.')
    clickInToast('Undo')
    await vi.waitFor(() => expect(location(lid(2)).stock).toEqual([]))
  })

  it('forgets an Enter when the text changes before its results arrive', async () => {
    const app = await openReady(answerFoods(makeFound('flour', 'Flour', { exact: true })))

    typeInAddBox(app, 'flour')
    press(app, 'Enter')
    typeInAddBox(app, 'flours')
    await vi.waitFor(() => expect(findResult(app, 'flour')).not.toBeNull(), { timeout: 2000 })
    await pause(50)

    expect(countSent(app, 'POST', '/stock')).toBe(0)
  })

  it('tells a screen reader how many foods there are, and says when there is none', async () => {
    let foods = [makeFound('peas', 'Peas'), makeFound('flour', 'Flour')]
    const app = await openReady({ [`GET ${base}/foods`]: () => Response.json(foods) })
    const told = () => readText(addBox(app).querySelector('[data-pantry-add-status]'))

    await findFood(app, 'p')
    await vi.waitFor(() => expect(told()).toBe('3 to pick. Use the up and down arrows and Enter.'))

    foods = []
    typeInAddBox(app, '!!')
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-pantry-food-nothing]'))).toBe('No food by that name.'), { timeout: 2000 })
    expect(told()).toBe('No food by that name.')
  })

  it('keeps the old rows while newer ones load', async () => {
    let hold = false
    const app = await openReady({ [`GET ${base}/foods`]: () => (hold ? new Promise<Response>(() => {}) : Response.json([makeFound('peas', 'Peas')])) })
    await findFood(app, 'p')

    hold = true
    typeInAddBox(app, 'pe')
    await pause(400)

    expect(findResult(app, 'peas')).not.toBeNull()
  })

  it('says a failed search among the results, and tries again', async () => {
    let failing = true
    const app = await openReady({
      [`GET ${base}/foods`]: () => (failing ? makeProblemResponse(500, 'internal', 'Something went wrong. Try again.') : Response.json([makeFound('peas', 'Peas')])),
    })

    typeInAddBox(app, 'pea')
    await vi.waitFor(() => expect(app.root.querySelector('[data-pantry-search-failed]')).not.toBeNull(), { timeout: 2000 })
    expect(readText(app.root.querySelector('[data-pantry-search-failed]'))).toContain('Something went wrong.')
    failing = false
    app.button('Try again').click()

    await vi.waitFor(() => expect(findResult(app, 'peas')).not.toBeNull(), { timeout: 2000 })
    expect(app.root.querySelector('[data-pantry-search-failed]')).toBeNull()
  })

  it('keeps the text and the results when the save is refused', async () => {
    const app = await openReady({ [`POST ${pantryPath}/locations/${lid(2)}/stock`]: () => makeProblemResponse(400, 'pantry-food-unknown', 'Unknown.') })
    await choosePlace(app, lid(2))
    await findFood(app, 'flo')

    findResult(app, 'flour')!.click()

    await expectToast('Kung Food does not know that food.')
    expect(foodField(app).value).toBe('flo')
    expect(findResult(app, 'flour')).not.toBeNull()
    expect(document.activeElement).toBe(foodField(app))
  })

  it('closes the results on Escape, on focus leaving the box and on a press outside it', async () => {
    const app = await openReady()
    const isOpen = () => findResult(app, 'flour') !== null

    await findFood(app, 'flo')
    press(app, 'Escape')
    await vi.waitFor(() => expect(isOpen()).toBe(false))

    await findFood(app, 'flou')
    findMenuButton(app.root, 'More for the pantry')!.focus()
    await vi.waitFor(() => expect(isOpen()).toBe(false))

    foodField(app).focus()
    await vi.waitFor(() => expect(isOpen()).toBe(true))
    app.root.querySelector('h1')!.dispatchEvent(new Event('pointerdown', { bubbles: true }))
    await vi.waitFor(() => expect(isOpen()).toBe(false))
  })

  describe('undo', () => {
    it('takes away what was added, and keeps one toast for the last change', async () => {
      const app = await openReady()
      await choosePlace(app, lid(2))
      await findFood(app, 'pea')
      findResult(app, 'peas')!.click()
      await vi.waitFor(() => expect(readToasts()).toEqual(['Added Peas to Cupboard.']))
      await findFood(app, 'flo')
      findResult(app, 'flour')!.click()
      await vi.waitFor(() => expect(readToasts()).toEqual(['Added Flour to Cupboard.']))

      clickInToast('Undo')

      await vi.waitFor(() => expect(location(lid(2)).stock.map((s) => s.foodId)).toEqual(['peas']))
      await vi.waitFor(() => expect(readToasts()).toEqual(['Undone.']))
    })

    it('puts a restocked food back as it was', async () => {
      fake.pantry = { locations: [makeFreezer([makePeas('Low')]), makeCupboard()], version: 3 }
      const app = await openReady()
      await findFood(app, 'pea')
      findResult(app, 'peas')!.click()
      await vi.waitFor(() => expect(readToasts()).toEqual(['Restocked Peas in Freezer.']))

      clickInToast('Undo')

      await vi.waitFor(() => expect(row(app, 'peas')!.getAttribute('data-state')).toBe('Low'))
      expect(countSent(app, 'DELETE', '/stock')).toBe(0)
    })
  })

  describe('on a phone', () => {
    const isFull = (app: App) => addBox(app).hasAttribute('data-full')
    const done = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-pantry-add-done]')
    const readLine = (app: App) => readText(addBox(app).querySelector('[data-pantry-add-said]'))

    it('has no box in the page: + fills the screen with focus in the field at once, until Done gives focus back to +', async () => {
      const app = await openReady({}, 390)
      const field = foodField(app)
      const holder = app.root.querySelector('[data-pantry-add]')!
      expect(isFull(app)).toBe(false)
      expect(holder.hasAttribute('inert')).toBe(true)
      expect(holder.classList.contains('sr-only')).toBe(true)

      plus(app).click()

      expect(document.activeElement).toBe(field)
      expect(holder.hasAttribute('inert')).toBe(false)
      await vi.waitFor(() => expect(isFull(app)).toBe(true))
      expect(foodField(app)).toBe(field)
      expect(document.documentElement.style.overflow).toBe('hidden')
      expect(addPlaces(app)).toHaveLength(2)
      done(app)!.click()
      await vi.waitFor(() => expect(isFull(app)).toBe(false))
      expect(document.activeElement).toBe(plus(app))
      expect(document.documentElement.style.overflow).toBe('')
    })

    it('gives the pantry back on a second Escape, or when focus goes elsewhere, but not on a bare blur', async () => {
      const app = await openReady({}, 390)
      plus(app).click()
      await findFood(app, 'flo')
      foodField(app).blur()
      await pause(20)
      expect(isFull(app)).toBe(true)

      foodField(app).focus()
      press(app, 'Escape')
      await vi.waitFor(() => expect(findResult(app, 'flour')).toBeNull())
      expect(isFull(app)).toBe(true)
      press(app, 'Escape')
      await vi.waitFor(() => expect(isFull(app)).toBe(false))
      expect(document.activeElement).toBe(plus(app))

      plus(app).click()
      await vi.waitFor(() => expect(isFull(app)).toBe(true))
      findMenuButton(app.root, 'More for the pantry')!.focus()
      await vi.waitFor(() => expect(isFull(app)).toBe(false))
    })

    it('says the change under the field with Undo, and shows no toast', async () => {
      const app = await openReady({}, 390)
      plus(app).click()
      await findFood(app, 'flo')

      findResult(app, 'flour')!.click()

      await vi.waitFor(() => expect(readLine(app)).toBe('Added Flour to Freezer.'))
      expect(readToasts()).toEqual([])
      expect(isFull(app)).toBe(true)
      expect(document.activeElement).toBe(foodField(app))
      app.root.querySelector<HTMLButtonElement>('[data-pantry-add-undo]')!.click()

      await vi.waitFor(() => expect(readLine(app)).toBe('Undone.'))
      expect(row(app, 'flour')).toBeNull()
      expect(app.root.querySelector('[data-pantry-add-undo]')).toBeNull()
    })

    it('says why a save was refused inside the box', async () => {
      const app = await openReady({ [`POST ${pantryPath}/locations/${lid(1)}/stock`]: () => makeProblemResponse(400, 'pantry-food-unknown', 'Unknown.') }, 390)
      plus(app).click()
      await findFood(app, 'flo')

      findResult(app, 'flour')!.click()

      await vi.waitFor(() => expect(readText(addBox(app).querySelector('[data-pantry-add-problem]'))).toBe('Kung Food does not know that food.'))
    })
  })
})
