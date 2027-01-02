import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { breadId, buildPlanAnswers, buildWeekPath, findDay, findMeal, findMealButton, friday, listMealTitles, makeMeal, makeRecipeItem, makeWeekPlan, makeWorld, monday, openPlan, pressUndo, readSentBodies, robin, tuesday, type PlanWorld, wednesday } from '@/test/planFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findMenuButton, readMenuEntries } from '@/test/menus'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeFraction, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const photo = {
  state: 'Ready' as const,
  width: 800,
  height: 600,
  placeholder: null,
  version: 'v1',
  variants: [{ edge: 640, width: 640, height: 480 }],
  failureReason: null,
}

let world: PlanWorld

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  world = makeWorld()
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the plan page', () => {
  it('shows the current week by the device date, seven days with today marked', async () => {
    const app = await openPlan(world)

    expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe(monday)
    const days = [...app.root.querySelectorAll('[data-plan-day]')]
    expect(days.map((d) => d.getAttribute('data-date'))).toEqual(['2026-12-14', '2026-12-15', '2026-12-16', '2026-12-17', '2026-12-18', '2026-12-19', '2026-12-20'])
    expect(days.filter((d) => d.hasAttribute('data-today')).map((d) => d.getAttribute('data-date'))).toEqual([wednesday])
    expect(readText(app.root.querySelector('[data-plan-week-title]'))).toBe('Plan, 14 to 20 December')
    expect(readText(findDay(app, wednesday).querySelector('[data-plan-today]'))).toBe('Today')
    expect(findDay(app, wednesday).querySelector('h2')!.textContent).toContain('Wednesday 16 December')
  })

  it('shortens the heading on a phone and puts the year on a week of another year', async () => {
    const app = await openPlan(world, { [`GET ${buildWeekPath('2027-01-04')}`]: () => Response.json(makeWeekPlan([], '2027-01-04')) }, { path: '/plan/2027-01-04', width: 390 })

    expect(readText(app.root.querySelector('[data-plan-week-title]'))).toBe('Plan, 4 to 10 Jan 2027')
  })

  it('has one filled button, Suggest a dinner, with Add to shopping beside it below 80rem and the rest in a menu', async () => {
    world.meals = [makeMeal('m1', tuesday)]
    const app = await openPlan(world, {}, { width: 1100 })

    const actions = app.root.querySelector<HTMLElement>('[data-plan-actions]')!
    const filled = [...actions.querySelectorAll('button')].filter((b) => b.className.includes('bg-primary'))
    expect(filled.map((b) => b.textContent!.trim())).toEqual(['Suggest a dinner'])
    expect(actions.querySelector('[data-plan-shop]')!.textContent!.trim()).toBe('Add to shopping')
    const entries = await readMenuEntries(findMenuButton(actions, 'More for the plan')!)
    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Menus', 'Calendar feed'])
  })

  it('moves Add to shopping and This week into the menu on a phone', async () => {
    world.meals = [makeMeal('m1', tuesday)]
    const app = await openPlan(world, {}, { path: '/plan/2026-12-21', width: 390, pointer: 'coarse' })

    const actions = app.root.querySelector<HTMLElement>('[data-plan-actions]')!
    expect(actions.querySelector('[data-plan-shop]')).toBeNull()
    expect(app.root.querySelector('[data-plan-this-week]')).toBeNull()
    expect(actions.querySelector('[data-plan-suggest]')!.getAttribute('aria-label')).toBe('Suggest a dinner')
    const trigger = findMenuButton(actions, 'More for the plan')!
    const entries = await readMenuEntries(trigger)
    expect(entries.map((entry) => entry.textContent!.trim())).toEqual(['Add to shopping', 'This week', 'Menus', 'Calendar feed'])
    await chooseFromMenu(trigger, 'This week')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
  })

  it.each([
    ['fine', 'Drag a recipe onto a day, or click it and then click a day.'],
    ['coarse', 'Tap a recipe below, then tap its day.'],
  ] as const)('says how to place a recipe with a %s pointer', async (pointer, words) => {
    const app = await openPlan(world, {}, { pointer })

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-plan-hint]'))).toBe(words))
  })

  it('goes to the previous and the next week, and back to this week, with the week in the address', async () => {
    const app = await openPlan(world)
    expect(app.root.querySelector('[data-plan-this-week]')).toBeNull()

    app.root.querySelector<HTMLButtonElement>('[data-plan-next]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-21'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-week]')!.getAttribute('data-week')).toBe('2026-12-21'))
    expect(findRequests(app, 'GET', buildWeekPath('2026-12-21')).length).toBe(1)

    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    app.root.querySelector<HTMLButtonElement>('[data-plan-prev]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-07'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-this-week]')).not.toBeNull())
    app.root.querySelector<HTMLButtonElement>('[data-plan-this-week]')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-plan-week-title]')))
    expect(app.root.querySelector('[data-plan-this-week]')).toBeNull()
  })

  it('moves an address that is not a Monday to the week of that date, and one that is not a date to this week', async () => {
    const app = await openPlan(world, {}, { path: '/plan/2026-12-16' })
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
    await app.router.push('/plan/soon')
    await vi.waitFor(() => expect(app.where().path).toBe('/plan/2026-12-14'))
  })

  it('shows each meal as one button with its picture, name, time and scale, and who eats and the note under it', async () => {
    world.meals = [
      makeMeal('m1', tuesday, { scale: makeFraction(2), eaterIds: [robin.id], everyone: false, note: 'Less spice', totalMinutes: 40, photo }),
      makeMeal('m2', tuesday, { position: 1, kind: 'EatingOut', recipeId: null, title: null, note: "Robin's, 5 pm" }),
    ]
    const app = await openPlan(world)

    const first = findMeal(app, 'm1')
    expect(first.getAttribute('data-kind')).toBe('Recipe')
    expect(findMealButton(app, 'm1').getAttribute('aria-label')).toBe('Lentil soup, Tuesday 15 December')
    expect(readText(first.querySelector('[data-planned-title]'))).toBe('Lentil soup')
    expect(readText(first.querySelector('[data-planned-time]'))).toBe('40 min')
    expect(readText(first.querySelector('[data-planned-scale]'))).toBe('2×')
    expect(first.querySelector('[data-planned-photo]')).not.toBeNull()
    expect(readText(first.querySelector('[data-planned-eaters]'))).toBe('Eating: Robin')
    expect(readText(first.querySelector('[data-planned-note]'))).toBe('Less spice')

    const second = findMeal(app, 'm2')
    expect(readText(second.querySelector('[data-planned-title]'))).toBe('Eating out')
    expect(second.textContent).toContain("Robin's, 5 pm")
    expect(second.querySelector('[data-planned-photo]')).toBeNull()
    expect(second.querySelector('[data-planned-photo-empty]')).toBeNull()
    expect(second.querySelector('[data-planned-eaters]')).toBeNull()
  })

  it('draws a cover for a recipe with no photo and says a deleted one is deleted', async () => {
    world.meals = [makeMeal('m1', tuesday), makeMeal('m2', friday, { recipeGone: true })]
    const app = await openPlan(world)

    expect(findMeal(app, 'm1').querySelector('[data-planned-photo-empty]')).not.toBeNull()
    const gone = findMeal(app, 'm2')
    expect(readText(gone.querySelector('[data-planned-gone]'))).toBe('This recipe was deleted.')
    expect(gone.querySelector('[data-planned-photo-empty]')).toBeNull()
  })

  it('offers Add a dinner on an empty day and another meal in the heading of a day that has one', async () => {
    world.meals = [makeMeal('m1', tuesday)]
    const app = await openPlan(world)

    const empty = findDay(app, friday)
    expect(empty.querySelector('[data-plan-add]')!.getAttribute('aria-label')).toBe('Add a dinner on Friday 18 December')
    expect(empty.textContent).toContain('Add a dinner')
    expect(empty.textContent).toContain('Nothing planned')
    expect(findDay(app, tuesday).querySelectorAll('[data-plan-add]')).toHaveLength(1)
    expect(findDay(app, tuesday).querySelector('[data-plan-add]')!.getAttribute('aria-label')).toBe('Add another meal on Tuesday 15 December')
  })

  it('adds a recipe chosen from the search to a day, focus goes back to the day, and Undo takes it off', async () => {
    const app = await openPlan(world, {
      [`POST ${buildWeekPath(monday)}/meals`]: () => {
        world.meals = [makeMeal('m1', tuesday)]
        return Response.json(makeWeekPlan(world.meals))
      },
      [`DELETE ${buildWeekPath(monday)}/meals/m1`]: () => {
        world.meals = []
        return Response.json(makeWeekPlan(world.meals))
      },
    })

    findDay(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-plan-add-result]')).toHaveLength(2))
    ;[...findDialog()!.querySelectorAll<HTMLButtonElement>('[data-plan-add-result]')].find((b) => b.textContent?.includes('Lentil'))!.click()

    await vi.waitFor(() => expect(listMealTitles(app, tuesday)).toEqual(['Lentil soup']))
    expect(await readSentBodies(app, 'POST', `${buildWeekPath(monday)}/meals`)).toEqual([{ day: tuesday, kind: 'Recipe', recipeId: soupId }])
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findDay(app, tuesday).querySelector('[data-plan-add]')))

    await expectToast('Lentil soup is planned for Tuesday 15.')
    await pressUndo()
    await vi.waitFor(() => expect(listMealTitles(app, tuesday)).toEqual([]))
  })

  describe('the Add a meal panel', () => {
    const openAdd = async (app: Awaited<ReturnType<typeof openPlan>>, date: string) => {
      findDay(app, date).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
      await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-add-panel]')).toBeTruthy())
    }
    const listResults = () => [...findDialog()!.querySelectorAll('[data-plan-add-result]')].map(readText)

    it('lists the recipes with the fewest things to buy first, each with its time, last cook, planned day and what is to buy', async () => {
      world.meals = [makeMeal('m1', tuesday)]
      world.recipes = [makeRecipeItem(soupId, 'Lentil soup'), makeRecipeItem(breadId, 'Soda bread', { totalMinutes: 45, lastCookedOn: '2026-12-15' })]
      world.fits = [
        { recipeId: soupId, missing: ['lentils', 'stock'], substituted: [], unrecognised: 0, useSoon: [] },
        { recipeId: breadId, missing: [], substituted: [], unrecognised: 0, useSoon: [] },
      ]
      const app = await openPlan(world)

      await openAdd(app, friday)

      await vi.waitFor(() =>
        expect(listResults()).toEqual(['Soda bread45 min · cooked yesterday✓ Have it all', 'Lentil soupNever cookedPlanned for Tue 152 to buy']),
      )
    })

    it('narrows the recipes with a chip', async () => {
      world.recipes = [makeRecipeItem(soupId, 'Lentil soup', { totalMinutes: 30 }), makeRecipeItem(breadId, 'Soda bread', { totalMinutes: 45 })]
      const app = await openPlan(world)
      await openAdd(app, friday)
      await vi.waitFor(() => expect(listResults()).toHaveLength(2))

      findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-chip="quick"]')!.click()

      await vi.waitFor(() => expect(listResults()).toEqual(['Lentil soup30 min · never cooked']))
    })

    it.each([
      ['fine', true],
      ['coarse', false],
    ] as const)('with a %s pointer, starts in the search field: %s', async (pointer, starts) => {
      const app = await openPlan(world, {}, { pointer })

      await openAdd(app, friday)

      await vi.waitFor(() => expect(findDialog()!.contains(document.activeElement)).toBe(true))
      expect(document.activeElement === findDialog()!.querySelector('input[type="search"]')).toBe(starts)
    })

    it('goes to another day pressed on the page beside it, and gives way to Suggest a dinner', async () => {
      const app = await openPlan(world)
      await openAdd(app, friday)
      expect(readText(findDialog())).toContain('Friday 18 December')
      expect(document.querySelector('[data-slot="overlay"]')).toBeNull()

      findDay(app, tuesday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
      await vi.waitFor(() => expect(readText(findDialog())).toContain('Tuesday 15 December'))
      expect(readText(findDialog()!.querySelector('[role="status"]'))).toBe('Adding to Tuesday 15 December')

      app.root.querySelector<HTMLButtonElement>('[data-plan-suggest]')!.click()
      await vi.waitFor(() => expect(document.querySelector('[data-suggest-panel]')).not.toBeNull())
      expect(document.querySelector('[data-plan-add-panel]')).toBeNull()
    })

    it('sends one add for two presses, and stays on another day chosen before the answer comes', async () => {
      let answer!: () => void
      const app = await openPlan(world, {
        [`POST ${buildWeekPath(monday)}/meals`]: async () => {
          await new Promise<void>((done) => (answer = done))
          world.meals = [makeMeal('m1', tuesday)]
          return Response.json(makeWeekPlan(world.meals))
        },
      })
      await openAdd(app, tuesday)
      await vi.waitFor(() => expect(listResults()).toHaveLength(2))
      const row = findDialog()!.querySelector<HTMLButtonElement>(`[data-recipe-id="${soupId}"]`)!
      row.click()
      row.click()
      findDay(app, friday).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()

      await vi.waitFor(() => expect(answer).toBeDefined())
      answer()

      await vi.waitFor(() => expect(listMealTitles(app, tuesday)).toEqual(['Lentil soup']))
      await expectToast('Lentil soup is planned for Tuesday 15.')
      expect(readText(findDialog())).toContain('Friday 18 December')
      expect(document.activeElement).not.toBe(findDay(app, tuesday).querySelector('[data-plan-add]'))
      expect(findRequests(app, 'POST', `${buildWeekPath(monday)}/meals`)).toHaveLength(1)
    })

    it('is switched off with its reason when the connection goes', async () => {
      const app = await openPlan(world)
      await openAdd(app, friday)
      await vi.waitFor(() => expect(listResults()).toHaveLength(2))

      vi.stubGlobal('navigator', { ...navigator, onLine: false })
      window.dispatchEvent(new Event('offline'))

      await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-plan-add-offline]'))).toBe('The week plan needs a connection.'))
      const changes = [...findDialog()!.querySelectorAll<HTMLButtonElement>('[data-plan-add-result], [data-plan-add-eating-out], [data-plan-add-leftovers], [data-plan-add-custom]')]
      expect(changes.map((button) => button.disabled)).toEqual([true, true, true, true, true])
    })

    it('keeps the order a search answers in', async () => {
      world.recipes = [makeRecipeItem(soupId, 'Lentil soup', { lastCookedOn: '2026-12-10' }), makeRecipeItem(breadId, 'Soda bread')]
      const app = await openPlan(world)
      await openAdd(app, friday)
      await vi.waitFor(() => expect(listResults().map((row) => row!.slice(0, 5))).toEqual(['Soda ', 'Lenti']))

      app.type(findDialog()!.querySelector<HTMLInputElement>('input[type="search"]')!, 'e')

      await vi.waitFor(() => expect(listResults().map((row) => row!.slice(0, 5))).toEqual(['Lenti', 'Soda ']))
    })

    it('stands in place of the shopping column, and gives way to a meal pressed and to another week', async () => {
      world.meals = [makeMeal('m1', tuesday)]
      const app = await openPlan(world)
      await vi.waitFor(() => expect(app.root.querySelector('[data-plan-list]')).not.toBeNull())
      await openAdd(app, friday)
      expect(app.root.querySelector('[data-plan-list]')).toBeNull()

      findMealButton(app, 'm1').click()
      await vi.waitFor(() => expect(document.querySelector('[data-dinner-panel]')).not.toBeNull())
      expect(document.querySelector('[data-plan-add-panel]')).toBeNull()

      await openAdd(app, friday)
      app.root.querySelector<HTMLButtonElement>('[data-plan-next]')!.click()
      await vi.waitFor(() => expect(document.querySelector('[data-plan-add-panel]')).toBeNull())
    })

    it('leads to the recipes when there are none', async () => {
      world.recipes = []
      const app = await openPlan(world)

      await openAdd(app, friday)

      await vi.waitFor(() => expect(findDialog()!.querySelector('a[href="/recipes"]')).not.toBeNull())
    })
  })

  it('adds eating out to a day, and says what the server refused', async () => {
    let refuse = false
    const app = await openPlan(world, {
      [`POST ${buildWeekPath(monday)}/meals`]: () => {
        if (refuse)
          return Response.json(
            { type: 'urn:kungfood:problem:plan-day-full', title: 'The day is full', status: 409, detail: 'A day holds at most 12 meals.' },
            { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
          )
        world.meals = [makeMeal('m1', wednesday, { kind: 'EatingOut', recipeId: null, title: null })]
        return Response.json(makeWeekPlan(world.meals))
      },
    })
    const chooseEatingOut = async (date: string) => {
      findDay(app, date).querySelector<HTMLButtonElement>('[data-plan-add]')!.click()
      await vi.waitFor(() => expect(findDialog()?.querySelector('[data-plan-add-eating-out]')).toBeTruthy())
      findDialog()!.querySelector<HTMLButtonElement>('[data-plan-add-eating-out]')!.click()
    }

    await chooseEatingOut(wednesday)
    await vi.waitFor(() => expect(listMealTitles(app, wednesday)).toEqual(['Eating out']))
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    refuse = true
    await chooseEatingOut(tuesday)
    await vi.waitFor(() => expect(readToasts().at(-1)).toContain('A day holds at most 12 meals.'))
    expect(listMealTitles(app, tuesday)).toEqual([])
    expect(findDialog()?.querySelector('[data-plan-add-panel]')).toBeTruthy()
  })

  it('shows the week kept on the device when the server cannot be reached, with every change off', async () => {
    world.meals = [makeMeal('m1', tuesday)]
    const first = await openPlan(world)
    first.unmount()
    document.body.innerHTML = ''
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    stubViewport(1360, 'fine')
    const app = await mountRoutedApp('/plan', { ...buildPlanAnswers(world), [`GET ${buildWeekPath(monday)}`]: () => Promise.reject(new TypeError('Failed to fetch')) }, true)

    await vi.waitFor(() => expect(listMealTitles(app, tuesday)).toEqual(['Lentil soup']))
    expect(readText(app.root.querySelector('[data-plan-offline]'))).toBe('Offline: the plan as last read on this device.')
    for (const hook of ['add', 'suggest', 'shop']) expect(app.root.querySelector<HTMLButtonElement>(`[data-plan-${hook}]`)!.disabled).toBe(true)
    expect(app.root.querySelector('[data-plan-suggest]')!.getAttribute('aria-describedby')).toBe('plan-offline-note')
    expect(app.root.querySelector('[data-plan-shelf]')).toBeNull()
  })

  it('says a connection is needed when nothing of the week is kept', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    stubViewport(1360, 'fine')
    const app = await mountRoutedApp('/plan', { ...buildPlanAnswers(world), [`GET ${buildWeekPath(monday)}`]: () => Promise.reject(new TypeError('Failed to fetch')) }, true)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-plan-offline]'))).toBe('The week plan needs a connection.'))
    expect(app.root.querySelector('[data-plan-day]')).toBeNull()
  })

  it('says it could not load the week and tries again', async () => {
    let fail = true
    stubViewport(1360, 'fine')
    const app = await mountRoutedApp(
      '/plan',
      { ...buildPlanAnswers(world), [`GET ${buildWeekPath(monday)}`]: () => (fail ? Response.json({ title: 'Broken', status: 500 }, { status: 500 }) : Response.json(makeWeekPlan([]))) },
      true,
    )
    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-problem]')).not.toBeNull())

    fail = false
    app.button('Try again').click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-plan-day]')).not.toBeNull())
  })
})
