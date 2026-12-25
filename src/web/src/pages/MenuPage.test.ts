import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { MenuDetail, MenuDishDetail } from '@/api'
import { makeRecipeItem } from '@/test/planFakes'
import { cake, cakeId, lamb, lambId, makeDish, makeListed, makeNewYear, menuId, menuPath, menusPath, openMenuPage, readBodies, type MenuApp } from '@/test/menuFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { setVisibility } from '@/test/pageVisibility'
import { chooseFromMenu } from '@/test/menus'
import { findDialog, findRequests, readText } from '@/test/queries'
import { householdId, makeFraction } from '@/test/recipeFakes'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'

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

const recipesPath = `/api/households/${householdId}/recipes`
const dishPath = (id: string) => `${menuPath}/dishes/${id}`

const setTimeOfDay = (day: number, hour: number, minute: number) => {
  vi.setSystemTime(new Date(2026, 11, day, hour, minute))
  setVisibility('visible')
}
const readBand = (app: MenuApp) => {
  const band = app.root.querySelector('[data-menu-band]')
  return band ? [readText(band.querySelector('[data-menu-next]')), readText(band.querySelector('[data-menu-next-when]'))] : null
}
const findRow = (app: MenuApp, id: string) => app.root.querySelector<HTMLElement>(`[data-menu-dish][data-dish-id="${id}"]`)!
const refuse = (detail: string) => Response.json({ detail }, { status: 400, headers: { 'content-type': 'application/problem+json' } })
const waitFor = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))
/** An answer kept back until `release` is called. */
function holdAnswer(answer: (request: Request) => Response | Promise<Response>) {
  let release = () => {}
  const released = new Promise<void>((resolve) => (release = resolve))
  return { release, answer: async (request: Request) => released.then(() => answer(request)) }
}
/** Longer than the half second a change waits before it is sent. */
const afterSaving = 700
const findField = (name: string) => document.querySelector<HTMLInputElement>(`[data-dish-panel] input[name="${name}"]`)!
function typeText(name: string, text: string) {
  findField(name).value = text
  findField(name).dispatchEvent(new Event('input', { bubbles: true }))
}
const readMakes = (app: MenuApp) => readText(findRow(app, cakeId)?.querySelector('[data-menu-dish-makes]'))
const waitForMakes = (app: MenuApp, words: string) => vi.waitFor(() => expect(readMakes(app)).toBe(words), 5000)
const waitForPuts = (app: MenuApp, count: number) => vi.waitFor(() => expect(findRequests(app, 'PUT', dishPath(cakeId))).toHaveLength(count), 5000)
async function leaveForMenus(app: MenuApp) {
  app.root.querySelector<HTMLAnchorElement>('[data-menu-header] a[href="/menus"]')!.click()
  await vi.waitFor(() => expect(app.where().path).toBe('/menus'))
}
async function comeBack(app: MenuApp) {
  await vi.waitFor(() => expect(app.root.querySelector('[data-menu-card]')).not.toBeNull())
  app.root.querySelector<HTMLAnchorElement>('[data-menu-card]')!.click()
}
const listed = { [`GET ${menusPath}`]: () => Response.json([makeListed('New Year’s Eve', '2026-12-31', { id: menuId })]) }
const clickInBody = (selector: string) => document.querySelector<HTMLButtonElement>(selector)!.click()

/** Opens a dish's panel with its "…" button. */
async function openDishPanel(app: MenuApp, title: string) {
  app.root.querySelector<HTMLButtonElement>(`button[aria-label="Change ${title}"]`)!.click()
  await vi.waitFor(() => expect(document.querySelector('[data-dish-panel]')).not.toBeNull())
}

const gone = makeDish('gone', 'Old pie', { recipeGone: true, yield: undefined })
const rolls = makeDish('rolls', 'Rolls', { scale: makeFraction(1, 3), yield: undefined })
const withUnplaced = makeNewYear({ dishes: [lamb, cake, gone, rolls], untimedDishIds: ['rolls'] })

describe('the bars of a menu', () => {
  it('give each dish a bar with what it serves, its times and the recipe at its scale', async () => {
    const app = await openMenuPage(makeNewYear())

    const row = findRow(app, lambId)
    expect(readText(row.querySelector('[data-menu-dish-makes]'))).toBe('Serves 8')
    expect(readText(row.querySelector('[data-menu-bar-words]'))).toBe('Start 4:00 pm, cook 4:20 pm')
    expect(row.querySelector('[data-menu-dish-title]')!.getAttribute('href')).toBe(`/recipes/${lamb.recipeId}?scale=2`)
    expect(parseFloat(row.querySelector<HTMLElement>('[data-menu-bar]')!.style.width)).toBeCloseTo(60)
    expect(parseFloat(row.querySelector<HTMLElement>('[data-menu-bar-cooking]')!.style.width)).toBeCloseTo((160 / 180) * 100)
    expect(app.root.querySelector('[data-menu-schedule]')).toBeNull()
  })

  it('draws the scale for the width of the track', async () => {
    stubContainerWidth(260)
    const app = await openMenuPage(makeNewYear(), {}, { width: 1280 })

    expect([...app.root.querySelectorAll('[data-menu-tick]')].map(readText)).toEqual(['2 pm', '4 pm'])
    expect(readText(app.root.querySelector('[data-menu-serve-label]'))).toBe('Serve 7:00 pm')
  })

  it('says a dish has no times or its recipe is gone, with no bar', async () => {
    const app = await openMenuPage(withUnplaced)

    expect(readText(findRow(app, 'rolls').querySelector('[data-menu-no-times]'))).toBe('No times yet. Add them')
    expect(findRow(app, 'rolls').querySelector('[data-menu-no-times] a')!.getAttribute('href')).toBe(`/recipes/${rolls.recipeId}/edit`)
    expect(readText(findRow(app, 'rolls').querySelector('[data-menu-dish-makes]'))).toBe('1/3×')
    expect(readText(findRow(app, 'gone').querySelector('[data-menu-dish-makes]'))).toBe('Recipe gone')
    expect(app.root.querySelectorAll('[data-menu-bar]')).toHaveLength(2)
  })
})

describe('the list of a menu on a narrow screen', () => {
  it('lists what to do in time order, then serving, then the dishes with no times or no recipe', async () => {
    const app = await openMenuPage(withUnplaced, {}, { width: 390, pointer: 'coarse' })

    expect([...app.root.querySelectorAll('[data-menu-step]')].map((step) => [readText(step.querySelector('[data-menu-step-time]')), readText(step.querySelector('[data-menu-step-words]'))])).toEqual([
      ['3:00 pm', 'Start · serves 8'],
      ['4:00 pm', 'Start · serves 8'],
      ['4:20 pm', 'Start cooking Roast lamb with lemon'],
      ['7:00 pm', 'Serve'],
    ])
    expect([...app.root.querySelectorAll('[data-menu-unplaced]')].map((row) => [...row.querySelectorAll('[data-menu-dish-title], [data-menu-dish-title] ~ span')].map(readText))).toEqual([
      ['Old pie', 'Recipe gone'],
      ['Rolls', 'No times yet. Add them'],
    ])
    expect(app.root.querySelector('[data-menu-bars]')).toBeNull()
  })
})

describe('on the day', () => {
  it('says what comes next as the clock moves, and nothing before the day or after serving', async () => {
    setTimeOfDay(30, 12, 0)
    const app = await openMenuPage(makeNewYear(), {}, { width: 390 })
    expect(readBand(app)).toBeNull()

    setTimeOfDay(31, 16, 10)
    await vi.waitFor(() => expect(readBand(app)).toEqual(['Start cooking Roast lamb with lemon', '4:20 pm, in 10 min']))
    const readMarks = () => [...app.root.querySelectorAll('[data-menu-step]')].map((step) => (step.hasAttribute('data-next') ? 'next' : step.hasAttribute('data-passed') ? 'passed' : ''))
    expect(readMarks()).toEqual(['passed', 'passed', 'next', ''])

    setTimeOfDay(31, 16, 21)
    await vi.waitFor(() => expect(readBand(app)).toEqual(['Serve', '7:00 pm, in 2 hr 39 min']))

    setTimeOfDay(31, 19, 1)
    await vi.waitFor(() => expect(readBand(app)).toBeNull())
    expect(readMarks()).toEqual(['', '', '', ''])
  })

  it('draws a line at the present time on the bars', async () => {
    setTimeOfDay(31, 16, 30)
    const app = await openMenuPage(makeNewYear())

    expect(app.root.querySelector<HTMLElement>('[data-menu-now]')!.style.left).toBe('50%')
  })

  it('follows the clock with nothing pressed', async () => {
    vi.useRealTimers()
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] })
    vi.setSystemTime(new Date(2026, 11, 31, 16, 20))
    const app = await openMenuPage(makeNewYear())
    await vi.waitFor(() => expect(readBand(app)?.[1]).toBe('4:20 pm, now'))

    await vi.advanceTimersByTimeAsync(60_000)

    await vi.waitFor(() => expect(readBand(app)?.[0]).toBe('Serve'))
  })
})

/** A server that keeps the menu and changes its dishes as asked. */
function keepMenu(initial: MenuDetail) {
  const kept = { menu: initial }
  const answerWith = (dishes: MenuDishDetail[]) => {
    kept.menu = { ...kept.menu, dishes }
    return Response.json(kept.menu)
  }
  return {
    kept,
    answers: {
      [`GET ${menuPath}`]: () => Response.json(kept.menu),
      [`PUT ${dishPath(cakeId)}`]: async (request: Request) => {
        const { scale } = await request.clone().json()
        return answerWith(kept.menu.dishes.map((dish) => (dish.id === cakeId ? { ...dish, scale } : dish)))
      },
      [`DELETE ${dishPath(cakeId)}`]: () => answerWith(kept.menu.dishes.filter((dish) => dish.id !== cakeId)),
      [`POST ${menuPath}/dishes`]: async (request: Request) => {
        const { recipeId, position } = await request.clone().json()
        const added = recipeId === cake.recipeId ? cake : makeDish(`d-${recipeId}`, recipeId, { recipeId })
        const dishes = [...kept.menu.dishes]
        dishes.splice(position ?? dishes.length, 0, added)
        return answerWith(dishes)
      },
    },
  }
}

describe("a dish's panel", () => {
  it('sends one change for three quick presses and keeps it when closed at once', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)
    expect(readText(document.querySelector('[data-dish-start]'))).toBe('Start at 3:00 pm')

    for (let press = 0; press < 3; press++) clickInBody('[data-dish-panel] [data-stepper-more]')
    clickInBody('[data-dish-done]')

    await vi.waitFor(() => expect(readText(findRow(app, cakeId).querySelector('[data-menu-dish-makes]'))).toBe('Serves 11'))
    expect(await readBodies(app, 'PUT', dishPath(cakeId))).toEqual([{ scale: { numerator: 11, denominator: 4 } }])
  })

  it('takes a typed scale such as 1/3 for a recipe with no amount', async () => {
    const plain = { ...cake, yield: undefined, scale: makeFraction(1) }
    const server = keepMenu(makeNewYear({ dishes: [lamb, plain] }))
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    const field = document.querySelector<HTMLInputElement>('input[name="scale"]')!
    field.value = '1/3'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    clickInBody('[data-dish-done]')

    await vi.waitFor(() => expect(readText(findRow(app, cakeId).querySelector('[data-menu-dish-makes]'))).toBe('1/3×'))
    expect(await readBodies(app, 'PUT', dishPath(cakeId))).toEqual([{ scale: { numerator: 1, denominator: 3 } }])
  })

  it('goes back and says why when a change is refused', async () => {
    const app = await openMenuPage(makeNewYear(), { [`PUT ${dishPath(cakeId)}`]: () => refuse('The scale is not allowed.') })
    await openDishPanel(app, cake.title)
    const readServings = () => document.querySelector<HTMLInputElement>('[data-dish-panel] input[name="servings"]')!.value

    clickInBody('[data-dish-panel] [data-stepper-more]')
    await vi.waitFor(() => expect(readServings()).toBe('9'))

    await vi.waitFor(() => expect(document.body.textContent).toContain('The scale is not allowed.'))
    await vi.waitFor(() => expect(readServings()).toBe('8'))
  })

  describe('with a scale typed key by key', () => {
    const plain = { ...cake, yield: undefined, scale: makeFraction(2) }
    async function openScaleField() {
      const server = keepMenu(makeNewYear({ dishes: [lamb, plain] }))
      const put = holdAnswer(server.answers[`PUT ${dishPath(cakeId)}`]!)
      const app = await openMenuPage(server.kept.menu, { ...server.answers, [`PUT ${dishPath(cakeId)}`]: put.answer })
      await openDishPanel(app, cake.title)
      return { app, server, release: put.release }
    }

    it('saves nothing for one half typed, says what it takes, and opens again on the kept one', async () => {
      const { app } = await openScaleField()

      typeText('scale', '1')
      typeText('scale', '1/')
      await waitFor(afterSaving)
      expect(findField('scale').value).toBe('1/')
      expect(findDialog()!.textContent).toContain('Enter the scale as a whole number or a fraction, such as 2 or 1/3.')
      clickInBody('[data-dish-done]')
      await vi.waitFor(() => expect(document.querySelector('[data-dish-panel]')).toBeNull())
      await openDishPanel(app, cake.title)

      expect(findField('scale').value).toBe('2')
      expect(findDialog()!.textContent).not.toContain('Enter the scale')
      expect(findRequests(app, 'PUT', dishPath(cakeId))).toHaveLength(0)
    })

    it('goes back to the kept one when it is refused', async () => {
      const app = await openMenuPage(makeNewYear({ dishes: [lamb, plain] }), { [`PUT ${dishPath(cakeId)}`]: () => refuse('The scale is not allowed.') })
      await openDishPanel(app, cake.title)

      typeText('scale', '3')

      await vi.waitFor(() => expect(readToasts()).toEqual(['The scale is not allowed.']), 5000)
      await vi.waitFor(() => expect(findField('scale').value).toBe('2'))
    })

    it('leaves the typing alone when an earlier save answers', async () => {
      const { app, server, release } = await openScaleField()
      typeText('scale', '3')
      await waitForPuts(app, 1)
      typeText('scale', '1/')

      release()
      await waitForMakes(app, '3×')
      await waitFor(50)
      expect(findField('scale').value).toBe('1/')
      typeText('scale', '1/3')

      await waitForMakes(app, '1/3×')
      expect(server.kept.menu.dishes[1]!.scale).toEqual(makeFraction(1, 3))
    })

    it('saves one that was typed, broken off and typed again while another save was on its way', async () => {
      const { app, release } = await openScaleField()
      typeText('scale', '3')
      await waitForPuts(app, 1)
      for (const text of ['5', '5/', '5']) typeText('scale', text)
      release()

      await waitForMakes(app, '5×')
      expect(findField('scale').value).toBe('5')
    })
  })

  it('saves nothing for a number of servings that was cleared', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    typeText('servings', '1')
    await waitFor(0)
    typeText('servings', '')
    await waitFor(afterSaving)
    expect(findField('servings').value).toBe('')
    findField('servings').dispatchEvent(new Event('change', { bubbles: true }))

    await vi.waitFor(() => expect(findField('servings').value).toBe('8'))
    expect(findRequests(app, 'PUT', dishPath(cakeId))).toHaveLength(0)
  })

  it('saves half a serving typed and left with Escape', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    typeText('servings', '2')
    await waitFor(0)
    typeText('servings', '2.5')
    await waitFor(0)
    findField('servings').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))

    await waitForMakes(app, 'Serves 2½')
    expect(document.querySelector('[data-dish-panel]')).toBeNull()
  })

  it('makes one fewer with −', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    clickInBody('[data-dish-panel] [data-stepper-fewer]')

    await waitForMakes(app, 'Serves 7')
  })

  it('opens again on what is being saved', async () => {
    const server = keepMenu(makeNewYear())
    const put = holdAnswer(server.answers[`PUT ${dishPath(cakeId)}`]!)
    const app = await openMenuPage(server.kept.menu, { ...server.answers, [`PUT ${dishPath(cakeId)}`]: put.answer })
    await openDishPanel(app, cake.title)
    for (let press = 0; press < 3; press++) clickInBody('[data-dish-panel] [data-stepper-more]')
    clickInBody('[data-dish-done]')
    await vi.waitFor(() => expect(document.querySelector('[data-dish-panel]')).toBeNull())

    await openDishPanel(app, cake.title)
    expect(findField('servings').value).toBe('11')
    clickInBody('[data-dish-panel] [data-stepper-more]')
    put.release()

    await waitForMakes(app, 'Serves 12')
  })

  it('sends a typed number once, though leaving the field says it again', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)
    typeText('servings', '12')
    await waitForMakes(app, 'Serves 12')

    findField('servings').dispatchEvent(new Event('change', { bubbles: true }))
    await waitFor(afterSaving)

    expect(findRequests(app, 'PUT', dishPath(cakeId))).toHaveLength(1)
  })

  it('keeps a change when another dish is opened at once', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')

    await openDishPanel(app, lamb.title)

    await vi.waitFor(() => expect(readText(findRow(app, cakeId).querySelector('[data-menu-dish-makes]'))).toBe('Serves 9'))
    expect(document.querySelector<HTMLInputElement>('[data-dish-panel] input[name="servings"]')!.value).toBe('8')
  })

  it('sends a change at once when the page is left, and says when it is refused', async () => {
    const app = await openMenuPage(makeNewYear(), { [`PUT ${dishPath(cakeId)}`]: () => refuse('The scale is not allowed.') })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')
    const pressed = performance.now()
    await leaveForMenus(app)

    await expectToast('The scale is not allowed.')
    expect(performance.now() - pressed).toBeLessThan(500)
  })

  it('shows what was being saved when the page is left and opened again', async () => {
    const server = keepMenu(makeNewYear())
    const put = holdAnswer(server.answers[`PUT ${dishPath(cakeId)}`]!)
    const app = await openMenuPage(server.kept.menu, { ...server.answers, ...listed, [`PUT ${dishPath(cakeId)}`]: put.answer })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')
    await leaveForMenus(app)
    await comeBack(app)
    await waitForMakes(app, 'Serves 8')
    put.release()

    await waitForMakes(app, 'Serves 9')
  })

  it('reads the menu again when a save got no answer', async () => {
    const server = keepMenu(makeNewYear())
    const put = server.answers[`PUT ${dishPath(cakeId)}`]!
    const app = await openMenuPage(server.kept.menu, {
      ...server.answers,
      [`PUT ${dishPath(cakeId)}`]: async (request) => {
        await put(request)
        throw new TypeError('Failed to fetch')
      },
    })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')

    await waitForMakes(app, 'Serves 9')
    await expectToast('Could not reach Kung Food.')
    expect(findField('servings').value).toBe('9')
  })

  it('stays on the later of two changes when the first is refused', async () => {
    const server = keepMenu(makeNewYear())
    const put = server.answers[`PUT ${dishPath(cakeId)}`]!
    const first = holdAnswer(() => refuse('Not now.'))
    let sent = 0
    const app = await openMenuPage(server.kept.menu, { ...server.answers, [`PUT ${dishPath(cakeId)}`]: (request) => (sent++ === 0 ? first.answer(request) : put(request)) })
    await openDishPanel(app, cake.title)
    typeText('servings', '12')
    await waitForPuts(app, 1)
    typeText('servings', '20')
    await waitFor(afterSaving)

    const shown: string[] = []
    const watching = setInterval(() => shown.push(findField('servings').value), 1)
    first.release()
    await waitForMakes(app, 'Serves 20')
    clearInterval(watching)

    expect(new Set(shown)).toEqual(new Set(['20']))
    expect(readToasts()).toEqual(['Not now.'])
  })

  it('keeps saying one dish was refused while another is saved', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, {
      ...server.answers,
      [`PUT ${dishPath(cakeId)}`]: () => refuse('Cake refused.'),
      [`PUT ${dishPath(lambId)}`]: () => Response.json(server.kept.menu),
    })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')
    await openDishPanel(app, lamb.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')

    await vi.waitFor(() => expect(findRequests(app, 'PUT', dishPath(lambId))).toHaveLength(1), 5000)
    await waitFor(50)
    expect(readToasts()).toEqual(['Cake refused.'])
  })

  it('keeps a change made just before the dish could not be taken off', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, { ...server.answers, [`DELETE ${dishPath(cakeId)}`]: () => refuse('Not now.') })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')
    clickInBody('[data-dish-take-off]')

    await expectToast('Not now.')
    expect(readText(findRow(app, cakeId).querySelector('[data-menu-dish-makes]'))).toBe('Serves 9')
  })

  it('takes a dish off and Undo puts it back in its place at its scale', async () => {
    const server = keepMenu(makeNewYear({ dishes: [cake, lamb] }))
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    clickInBody('[data-dish-take-off]')
    await vi.waitFor(() => expect(findRow(app, cakeId)).toBeNull())
    await pressUndo()

    await vi.waitFor(() => expect([...app.root.querySelectorAll('[data-menu-dish-title]')].map(readText)).toEqual([cake.title, lamb.title]))
    expect(await readBodies(app, 'POST', `${menuPath}/dishes`)).toEqual([{ recipeId: cake.recipeId, scale: cake.scale, position: 0 }])
  })

  it('undoes on the page that shows the menu now', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, { ...server.answers, ...listed })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-take-off]')
    await vi.waitFor(() => expect(findRow(app, cakeId)).toBeNull())
    await leaveForMenus(app)
    await comeBack(app)
    await vi.waitFor(() => expect(findRow(app, lambId)).not.toBeNull())

    await pressUndo()

    await waitForMakes(app, 'Serves 8')
  })

  it('puts the dish back on its card when undone from the list', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, {
      ...server.answers,
      [`GET ${menusPath}`]: () => Response.json([makeListed('New Year’s Eve', '2026-12-31', { id: menuId, dishes: server.kept.menu.dishes })]),
    })
    const readCard = () => [...app.root.querySelectorAll('[data-menu-card-dish]')].map(readText)
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-take-off]')
    await vi.waitFor(() => expect(findRow(app, cakeId)).toBeNull())
    await leaveForMenus(app)
    await vi.waitFor(() => expect(readCard()).toEqual([lamb.title]))

    await pressUndo()

    await vi.waitFor(() => expect(readCard()).toEqual([lamb.title, cake.title]))
  })

  it('returns focus to the dish shown last, and to Add dishes once it is taken off', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    const isFocused = (label: string) => vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label') ?? readText(document.activeElement)).toBe(label))
    await openDishPanel(app, lamb.title)
    await openDishPanel(app, cake.title)
    findField('servings').focus()
    clickInBody('[data-dish-done]')
    await isFocused(`Change ${cake.title}`)

    await openDishPanel(app, cake.title)
    await vi.waitFor(() => expect(findField('servings')).not.toBeNull())
    findField('servings').focus()
    clickInBody('[data-dish-take-off]')

    await isFocused('Add dishes')
  })

  it('takes a dish off once when pressed twice', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)
    const button = document.querySelector<HTMLButtonElement>('[data-dish-take-off]')!
    button.click()
    button.click()

    await expectToast(`Took ${cake.title} off.`)
    await waitFor(50)
    expect(findRequests(app, 'DELETE', dishPath(cakeId))).toHaveLength(1)
  })

  it('takes a dish whose recipe is gone off with no Undo', async () => {
    const server = keepMenu(makeNewYear({ dishes: [lamb, { ...cake, recipeGone: true, yield: undefined }] }))
    const app = await openMenuPage(server.kept.menu, server.answers)
    await openDishPanel(app, cake.title)

    clickInBody('[data-dish-take-off]')

    await vi.waitFor(() => expect(findRow(app, cakeId)).toBeNull())
    await waitFor(50)
    expect(readToasts()).toEqual([])
  })

  it('has nothing to press that changes the dish once the connection is gone', async () => {
    const app = await openMenuPage(makeNewYear())
    await openDishPanel(app, cake.title)

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(document.querySelector<HTMLButtonElement>('[data-dish-take-off]')!.disabled).toBe(true))
    expect(document.querySelector('[data-dish-servings]')!.hasAttribute('inert')).toBe(true)
  })
})

describe('adding dishes', () => {
  it('adds both of two recipes pressed quickly and stays open, with a tick on what is on the menu', async () => {
    const server = keepMenu(makeNewYear())
    const app = await openMenuPage(server.kept.menu, {
      ...server.answers,
      [`GET ${recipesPath}`]: () => Response.json([makeRecipeItem(lamb.recipeId, lamb.title), makeRecipeItem('soup', 'Soup'), makeRecipeItem('rice', 'Rice')]),
    })

    app.root.querySelector<HTMLButtonElement>('[data-menu-add]')!.click()
    await vi.waitFor(() => expect(document.querySelectorAll('[data-add-row]')).toHaveLength(3))
    expect(document.querySelectorAll('[data-recipe-added]')).toHaveLength(1)
    clickInBody('[data-recipe-id="soup"] [data-recipe-add]')
    clickInBody('[data-recipe-id="rice"] [data-recipe-add]')

    await vi.waitFor(() => expect(document.querySelectorAll('[data-recipe-added]')).toHaveLength(3))
    expect(findRequests(app, 'POST', `${menuPath}/dishes`)).toHaveLength(2)
    expect(await readBodies(app, 'POST', `${menuPath}/dishes`)).toEqual([{ recipeId: 'soup' }, { recipeId: 'rice' }])
    expect(findDialog()).not.toBeNull()
  })
  it('takes a dish off with its tick, and Undo puts back the scale that was being saved', async () => {
    const server = keepMenu(makeNewYear())
    const put = holdAnswer(server.answers[`PUT ${dishPath(cakeId)}`]!)
    const app = await openMenuPage(server.kept.menu, {
      ...server.answers,
      [`PUT ${dishPath(cakeId)}`]: put.answer,
      [`GET ${recipesPath}`]: () => Response.json([makeRecipeItem(cake.recipeId, cake.title)]),
    })
    await openDishPanel(app, cake.title)
    clickInBody('[data-dish-panel] [data-stepper-more]')
    app.root.querySelector<HTMLButtonElement>('[data-menu-add]')!.click()
    await vi.waitFor(() => expect(document.querySelector('[data-recipe-added]')).not.toBeNull())
    clickInBody('[data-recipe-added]')
    put.release()
    await vi.waitFor(() => expect(findRow(app, cakeId)).toBeNull())

    await pressUndo()

    await vi.waitFor(async () => expect(await readBodies(app, 'POST', `${menuPath}/dishes`)).toEqual([{ recipeId: cake.recipeId, scale: makeFraction(9, 4), position: 1 }]))
  })

  it('says once why a recipe could not be added', async () => {
    const app = await openMenuPage(makeNewYear(), {
      [`GET ${recipesPath}`]: () => Response.json([makeRecipeItem('soup', 'Soup')]),
      [`POST ${menuPath}/dishes`]: () => refuse('The menu already has 30 dishes.'),
    })
    app.root.querySelector<HTMLButtonElement>('[data-menu-add]')!.click()
    await vi.waitFor(() => expect(document.querySelectorAll('[data-add-row]')).toHaveLength(1))

    clickInBody('[data-recipe-id="soup"] [data-recipe-add]')

    await vi.waitFor(() => expect(readToasts()).not.toEqual([]))
    await waitFor(50)
    expect(readToasts()).toEqual(['The menu already has 30 dishes.'])
  })
})

describe('deleting a menu', () => {
  it('cannot be confirmed once the connection is gone', async () => {
    const app = await openMenuPage(makeNewYear())
    await chooseFromMenu(app.root.querySelector<HTMLButtonElement>('button[aria-label="More for this menu"]')!, 'Delete')
    await vi.waitFor(() => expect(document.querySelector('[data-menu-delete-yes]')).not.toBeNull())

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(document.querySelector<HTMLButtonElement>('[data-menu-delete-yes]')!.disabled).toBe(true))
  })
})
