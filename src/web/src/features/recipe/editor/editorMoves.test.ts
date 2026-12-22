import 'fake-indexeddb/auto'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu } from '@/test/menus'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'

const mounted: { unmount: () => void }[] = []

afterEach(async () => {
  mounted.splice(0).forEach((app) => app.unmount())
  await clearOffline()
  vi.restoreAllMocks()
})

async function openSoup() {
  const app = await mountRoutedApp(`/recipes/${soupId}/edit`, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET /api/households/${householdId}/recipes/${soupId}`]: () => Response.json(soup),
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('form')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof openSoup>>

const handle = (app: App, name: string) => app.root.querySelector<HTMLElement>(`[aria-label^="${name}"]`)!
const live = (app: App) => app.root.querySelector('[aria-live="polite"]')!
const press = async (app: App, el: Element, key: 'ArrowUp' | 'ArrowDown', init: KeyboardEventInit = { altKey: true }) => {
  const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init })
  el.dispatchEvent(event)
  await app.settle()
  await app.settle()
  return event
}
const readTextOf = (app: App, group: number) =>
  [...app.root.querySelectorAll(`[aria-label="ingredient group ${group}"] input[name$=".text"]`)].map((i) => (i as HTMLInputElement).value)

describe('moving a line with the keyboard', () => {
  it('gives the handle a name that says what it moves and which keys move it', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 2 of ingredient group 1')
    expect(button.tagName).toBe('BUTTON')
    expect(button.getAttribute('aria-label')).toContain('Alt')
    expect(button.getAttribute('aria-label')).toContain('up or down arrow')
  })

  it('moves the focused handle down one place, keeps focus on it and says so', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 1 of ingredient group 1')
    button.focus()
    const event = await press(app, button, 'ArrowDown')
    expect(event.defaultPrevented).toBe(true)
    expect(readTextOf(app, 1).slice(0, 2)).toEqual(['4 garlic', '1/3 cup flour'])
    expect(document.activeElement).toBe(handle(app, 'Move Ingredient 2 of ingredient group 1'))
    expect(live(app).textContent).toBe('Flour moved to position 2 of 5 in Soup')
  })

  it('moves from inside the text field and keeps the cursor in that field', async () => {
    const app = await openSoup()
    const field = app.input('Ingredient 2')
    field.focus()
    await press(app, field, 'ArrowUp')
    expect(readTextOf(app, 1).slice(0, 2)).toEqual(['4 garlic', '1/3 cup flour'])
    expect(document.activeElement).toBe(app.input('Ingredient 1'))
    expect(live(app).textContent).toBe('Garlic moved to position 1 of 5 in Soup')
  })

  it('moves the last line of a group into the next group and keeps focus on it', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 5 of ingredient group 1')
    button.focus()
    await press(app, button, 'ArrowDown')
    expect(readTextOf(app, 1)).toHaveLength(4)
    expect(readTextOf(app, 2)).toEqual(['a handful of parsley, torn', '1 tbsp oil'])
    expect(document.activeElement).toBe(handle(app, 'Move Ingredient 1 of ingredient group 2'))
    expect(live(app).textContent).toBe('A handful of parsley, torn moved to position 1 of 2 in Finish')
  })

  it('says so at the very start and does not move anything', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 1 of ingredient group 1')
    await press(app, button, 'ArrowUp')
    expect(readTextOf(app, 1)[0]).toBe('1/3 cup flour')
    expect(live(app).textContent).toBe('Flour is already first.')
  })

  it('ignores the arrow keys without Alt, and with other modifiers', async () => {
    const app = await openSoup()
    const field = app.input('Ingredient 1')
    expect((await press(app, field, 'ArrowDown', {})).defaultPrevented).toBe(false)
    expect((await press(app, field, 'ArrowDown', { altKey: true, shiftKey: true })).defaultPrevented).toBe(false)
    expect(readTextOf(app, 1)[0]).toBe('1/3 cup flour')
    expect(live(app).textContent).toBe('')
  })

  it('never offers a handle on the blank row kept at the end of a group', async () => {
    const app = await openSoup()
    app.button('Add a line').click()
    await app.settle()
    expect(app.root.querySelector('[aria-label^="Move Ingredient 6 of"]')).toBeNull()
    expect(handle(app, 'Move Ingredient 5 of ingredient group 1')).not.toBeNull()
  })

  it('announces through one polite live region', async () => {
    const app = await openSoup()
    expect(app.root.querySelectorAll('[aria-live]:not([data-toast-live])')).toHaveLength(1)
    expect(live(app).getAttribute('aria-live')).toBe('polite')
  })
})

describe('moving an ingredient group with the keyboard', () => {
  it('moves the whole group from its handle and says where it went', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move ingredient group 1')
    button.focus()
    await press(app, button, 'ArrowDown')
    expect(readTextOf(app, 1)).toEqual(['1 tbsp oil'])
    expect(readTextOf(app, 2)).toHaveLength(5)
    expect(document.activeElement).toBe(handle(app, 'Move ingredient group 2'))
    expect(live(app).textContent).toBe('Soup moved to position 2 of 2')
  })

  it('moves it from its name field too', async () => {
    const app = await openSoup()
    const name = app.input('Name of ingredient group 2')
    name.focus()
    await press(app, name, 'ArrowUp')
    expect(readTextOf(app, 1)).toEqual(['1 tbsp oil'])
    expect(document.activeElement).toBe(app.input('Name of ingredient group 1'))
    expect(live(app).textContent).toBe('Finish moved to position 1 of 2')
  })
})

describe('removing an ingredient group', () => {
  const findMenuOf = (app: App, group: number) =>
    app.root.querySelector<HTMLButtonElement>(`button[aria-label="More for ingredient group ${group}"]`)!
  const removeGroup = (app: App, group: number) => chooseFromMenu(findMenuOf(app, group), 'Remove group, keep its lines')

  it('moves its lines into the previous group and says how many', async () => {
    const app = await openSoup()
    await removeGroup(app, 2)
    await app.settle()
    expect(app.root.querySelector('[aria-label="ingredient group 2"]')).toBeNull()
    expect(readTextOf(app, 1)).toEqual([
      '1/3 cup flour',
      '4 garlic',
      '1/2 to 1 tsp chilli',
      'salt to taste',
      'a handful of parsley, torn',
      '1 tbsp oil',
    ])
    expect(live(app).textContent).toBe('Finish removed. 1 line moved to Soup.')
    expect(document.activeElement).toBe(app.input('Name of ingredient group 1'))
  })

  it('moves the lines of the first group into the next one', async () => {
    const app = await openSoup()
    await removeGroup(app, 1)
    await app.settle()
    expect(readTextOf(app, 1)).toHaveLength(6)
    expect(readTextOf(app, 1)[0]).toBe('1/3 cup flour')
    expect(live(app).textContent).toBe('Soup removed. 5 lines moved to Finish.')
  })

  it('offers no removal while there is only one group', async () => {
    const app = await openSoup()
    await removeGroup(app, 2)
    await app.settle()
    expect(app.root.querySelector('[aria-label^="More for ingredient group"]')).toBeNull()
  })
})

describe('steps and step groups', () => {
  const readStepsOf = (app: App, group: number) =>
    [...app.root.querySelectorAll(`[aria-label="step group ${group}"] textarea`)].map((i) => (i as HTMLTextAreaElement).value)

  it('moves a step down into the next group, with focus kept on its handle', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move step 2 of step group 1')
    button.focus()
    await press(app, button, 'ArrowDown')
    expect(readStepsOf(app, 1)).toEqual(['Warm the oil.'])
    expect(readStepsOf(app, 2)).toEqual(['Add the lentils.', 'Serve hot.'])
    expect(document.activeElement).toBe(handle(app, 'Move step 1 of step group 2'))
    expect(live(app).textContent).toBe('Add the lentils. moved to position 1 of 2 in step group 2')
  })

  it('moves a step within its group from the text field', async () => {
    const app = await openSoup()
    const field = app.input('Step 1')
    field.focus()
    await press(app, field, 'ArrowDown')
    expect(readStepsOf(app, 1)).toEqual(['Add the lentils.', 'Warm the oil.'])
    expect(document.activeElement).toBe(app.input('Step 2'))
  })

  it('moves a step group and removes one, keeping its steps', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move step group 2')
    await press(app, button, 'ArrowUp')
    expect(readStepsOf(app, 1)).toEqual(['Serve hot.'])
    expect(live(app).textContent).toBe('Step group 2 moved to position 1 of 2')

    await chooseFromMenu(
      app.root.querySelector<HTMLButtonElement>('button[aria-label="More for step group 1"]')!,
      'Remove group, keep its steps',
    )
    await app.settle()
    expect(readStepsOf(app, 1)).toEqual(['Serve hot.', 'Warm the oil.', 'Add the lentils.'])
    expect(live(app).textContent).toBe('Step group 1 removed. 1 step moved to Cook.')
  })
})

describe('saving after a move', () => {
  it('sends the same ids in the new order', async () => {
    const app = await mountRoutedApp(`/recipes/${soupId}/edit`, {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET /api/households/${householdId}/recipes/${soupId}`]: () => Response.json(soup),
      [`PUT /api/households/${householdId}/recipes/${soupId}`]: () => Response.json({ ...soup, version: 2 }),
    })
    mounted.push(app)
    await vi.waitFor(() => expect(app.root.querySelector('form')).not.toBeNull())
    const button = handle(app, 'Move Ingredient 5 of ingredient group 1')
    await press(app, button, 'ArrowDown')
    app.button('Save recipe').click()
    await vi.waitFor(() => expect(app.requests.some((r) => r.method === 'PUT')).toBe(true))
    const body = (await app.requests.find((r) => r.method === 'PUT')!.json()) as { ingredientGroups: { lines: { id: string }[] }[] }
    expect(body.ingredientGroups.map((g) => g.lines.map((l) => l.id))).toEqual([
      ['flour', 'garlic', 'chilli', 'salt'],
      ['loose', 'oil'],
    ])
  })
})

describe('the unit list', () => {
  it('keeps Alt with the down arrow for opening itself', async () => {
    const app = await openSoup()
    await chooseFromMenu(
      app.root.querySelector<HTMLButtonElement>('button[aria-label="More for Ingredient 1 of ingredient group 1"]')!,
      'Show the parts',
    )
    const select = app.root.querySelector('[aria-label="ingredient group 1"] select')!
    const before = readTextOf(app, 1)
    const event = await press(app, select, 'ArrowDown')
    expect(event.defaultPrevented).toBe(false)
    expect(readTextOf(app, 1)).toEqual(before)
  })
})
