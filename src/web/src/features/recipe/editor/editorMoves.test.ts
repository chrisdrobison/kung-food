import 'fake-indexeddb/auto'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { findField, findNamedButton, findRowNames, openRow, pressButton } from '@/test/editor'
import { mountRoutedApp } from '@/test/mountRoutedApp'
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
const findGroup = (app: App, group: number) => app.root.querySelector(`[aria-label="ingredient group ${group}"]`)!
/** The group's lines as their rows name them. */
const readTextOf = (app: App, group: number) =>
  findRowNames(findGroup(app, group))
    .filter((name) => !name.startsWith('Edit heading'))
    .map((name) => name.replace('Edit ', ''))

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
    expect(readTextOf(app, 1).slice(0, 2)).toEqual(['4 garlic', '⅓ cup flour, sifted'])
    expect(document.activeElement).toBe(handle(app, 'Move Ingredient 2 of ingredient group 1'))
    expect(live(app).textContent).toBe('Flour moved to position 2 of 5 in Soup')
  })

  it('moves from inside the open field and keeps the cursor in that field', async () => {
    const app = await openSoup()
    await openRow(app.root, 'Edit 4 garlic')
    const field = findField(app.root, 'ingredientGroups[0].lines[1].text')
    await press(app, field, 'ArrowUp')
    expect(document.activeElement).toBe(findField(app.root, 'ingredientGroups[0].lines[0].text'))
    expect((document.activeElement as HTMLInputElement).value).toBe('4 garlic')
    expect(live(app).textContent).toBe('Garlic moved to position 1 of 5 in Soup')
  })

  it('moves the open line with its button, which keeps the focus', async () => {
    const app = await openSoup()
    await openRow(app.root, 'Edit ⅓ cup flour, sifted')
    expect(findNamedButton(app.root, 'Move up')!.disabled).toBe(true)
    await pressButton(app.root, 'Move down')
    expect(document.activeElement).toBe(findNamedButton(app.root, 'Move down'))
    await pressButton(app.root, 'Move up')
    expect(document.activeElement).toBe(findNamedButton(app.root, 'Move down'))
  })

  it('moves the last line of a group into the next group and keeps focus on it', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 5 of ingredient group 1')
    button.focus()
    await press(app, button, 'ArrowDown')
    expect(readTextOf(app, 1)).toHaveLength(4)
    expect(readTextOf(app, 2)).toEqual(['a handful of parsley, torn', '1 tbsp olive oil'])
    expect(document.activeElement).toBe(handle(app, 'Move Ingredient 1 of ingredient group 2'))
    expect(live(app).textContent).toBe('A handful of parsley, torn moved to position 1 of 2 in Finish')
  })

  it('says so at the very start and does not move anything', async () => {
    const app = await openSoup()
    const button = handle(app, 'Move Ingredient 1 of ingredient group 1')
    await press(app, button, 'ArrowUp')
    expect(readTextOf(app, 1)[0]).toBe('⅓ cup flour, sifted')
    expect(live(app).textContent).toBe('Flour is already first.')
  })

  it('ignores the arrow keys without Alt, and with other modifiers', async () => {
    const app = await openSoup()
    await openRow(app.root, 'Edit ⅓ cup flour, sifted')
    const field = findField(app.root, 'ingredientGroups[0].lines[0].text')
    expect((await press(app, field, 'ArrowDown', {})).defaultPrevented).toBe(false)
    expect((await press(app, field, 'ArrowDown', { altKey: true, shiftKey: true })).defaultPrevented).toBe(false)
    expect(field.value).toBe('1/3 cup flour')
    expect(live(app).textContent).toBe('')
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
    expect(readTextOf(app, 1)).toEqual(['1 tbsp olive oil'])
    expect(readTextOf(app, 2)).toHaveLength(5)
    expect(document.activeElement).toBe(handle(app, 'Move ingredient group 2'))
    expect(live(app).textContent).toBe('Soup moved to position 2 of 2')
  })

  it('moves it from its open name field too', async () => {
    const app = await openSoup()
    await openRow(app.root, 'Edit heading Finish')
    await press(app, findField(app.root, 'ingredientGroups[1].name'), 'ArrowUp')
    expect(readTextOf(app, 1)).toEqual(['1 tbsp olive oil'])
    expect(document.activeElement).toBe(findField(app.root, 'ingredientGroups[0].name'))
    expect(live(app).textContent).toBe('Finish moved to position 1 of 2')
  })
})

describe('removing an ingredient heading', () => {
  const removeHeading = async (app: App, name: string) => {
    await openRow(app.root, `Edit heading ${name}`)
    await pressButton(app.root, `Remove heading ${name}`)
    await app.settle()
  }

  it('moves its lines into the previous group, says how many and focuses that group', async () => {
    const app = await openSoup()
    await removeHeading(app, 'Finish')
    expect(app.root.querySelector('[aria-label="ingredient group 2"]')).toBeNull()
    expect(readTextOf(app, 1)).toHaveLength(6)
    expect(live(app).textContent).toBe('Finish removed. 1 line moved to Soup.')
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Edit heading Soup')
  })

  it('only takes the name from the first group', async () => {
    const app = await openSoup()
    await removeHeading(app, 'Soup')
    expect(readTextOf(app, 1)).toHaveLength(5)
    expect(readTextOf(app, 2)).toEqual(['1 tbsp olive oil'])
    expect(live(app).textContent).toBe('Soup removed.')
  })
})

describe('steps and step groups', () => {
  const readStepsOf = (app: App, group: number) =>
    findRowNames(app.root.querySelector(`[aria-label="step group ${group}"]`)!)
      .filter((name) => name.startsWith('Edit step'))
      .map((name) => name.replace(/^Edit step \d+: /, ''))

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
    await openRow(app.root, 'Edit step 1: Warm the oil.')
    await press(app, findField(app.root, 'stepGroups[0].steps[0]'), 'ArrowDown')
    expect(document.activeElement).toBe(findField(app.root, 'stepGroups[0].steps[1]'))
    expect((document.activeElement as HTMLTextAreaElement).value).toBe('Warm the oil.')
  })

  it('moves a step group and removes its heading, keeping the steps', async () => {
    const app = await openSoup()
    await openRow(app.root, 'Edit heading Cook')
    await pressButton(app.root, 'Move down')
    expect(readStepsOf(app, 1)).toEqual(['Serve hot.'])
    expect(live(app).textContent).toBe('Cook moved to position 2 of 2')

    await pressButton(app.root, 'Remove heading Cook')
    await app.settle()
    expect(readStepsOf(app, 1)).toEqual(['Serve hot.', 'Warm the oil.', 'Add the lentils.'])
    expect(live(app).textContent).toBe('Cook removed. 2 steps moved to step group 1.')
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
    await openRow(app.root, 'Edit ⅓ cup flour, sifted')
    await pressButton(app.root, 'Change the parts')
    const select = app.root.querySelector('[aria-label="ingredient group 1"] select')!
    const event = await press(app, select, 'ArrowDown')
    expect(event.defaultPrevented).toBe(false)
    expect(findField(app.root, 'ingredientGroups[0].lines[0].text').value).toBe('1/3 cup flour')
  })
})
