import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FoundRecipeDetail, ImportDetail, ImportListItem, ImportState } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { findDialog } from '@/test/queries'

const imports = `/api/households/${householdId}/imports`
const parentId = '44444444-0000-4000-8000-000000000001'
const childId = '44444444-0000-4000-8000-000000000002'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}

const makeFound = (index: number, title: string): FoundRecipeDetail => ({
  index,
  title,
  ingredientLines: 4,
  steps: 2,
  preview: ['2 cups flour', '1 tbsp salt', '3 eggs'],
})
const recipes = [makeFound(0, 'Lentil Soup'), makeFound(1, 'Pear Tart'), makeFound(2, 'Beet Salad')]

const makeListItem = (id: string, state: ImportState, over: Partial<ImportListItem> = {}): ImportListItem => ({
  id,
  kind: 'File',
  state,
  name: 'cookbook.pdf',
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  parentId: null,
  partIndex: null,
  recipeId: null,
  ...over,
})

const makeWaiting = (over: Partial<ImportDetail> = {}): ImportDetail => ({
  id: parentId,
  url: null,
  state: 'NeedsChoice',
  startedBy: cook.id,
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  duplicates: [],
  kind: 'File',
  fileName: 'cookbook.pdf',
  found: recipes,
  children: [],
  ...over,
})

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>
const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).not.toMatch(/^(Opening the import|Loading)/))
  await app.settle()
  return app
}

const openQueue = async (answers: Answers = {}) => {
  const app = await open('/recipes/import', answers)
  await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')).not.toBeNull())
  return app
}

const text = (app: App) => app.root.textContent ?? ''
const findBoxes = (app: App) => [...app.root.querySelectorAll<HTMLElement>('[data-found-recipe] [role="checkbox"]')]
const findInDialog = (label: string) =>
  [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const findSentRequests = (app: App, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('choosing among the recipes found in a document', () => {
  const buildChoosingRoutes = (extra: Answers = {}) => ({
    [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting()),
    ...extra,
  })

  it('says how many recipes the file holds and lists each with its counts and first lines', async () => {
    const app = await open(`/recipes/import/${parentId}`, buildChoosingRoutes())

    expect(app.root.querySelector('h1')!.textContent).toBe('This file holds 3 recipes')
    expect(app.root.querySelectorAll('[data-found-recipe]')).toHaveLength(3)
    const first = app.root.querySelector('[data-found-recipe]')!
    expect(first.textContent).toContain('Lentil Soup')
    expect(first.textContent).toContain('4 ingredient lines, 2 steps')
    expect(first.textContent).toContain('2 cups flour')
    expect(first.textContent).toContain('3 eggs')
  })

  it('names pasted text as text', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting({ kind: 'Text', fileName: null })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('This text holds 3 recipes')
  })

  it('labels every checkbox with its recipe and ties its counts to it for a screen reader', async () => {
    const app = await open(`/recipes/import/${parentId}`, buildChoosingRoutes())

    const first = findBoxes(app)[0]!
    expect(first.getAttribute('aria-describedby')).toBe('found-0-facts')
    expect(document.getElementById('found-0-facts')!.textContent).toContain('4 ingredient lines')
    expect(app.root.querySelector('label[for="' + first.id + '"]')?.textContent).toContain('Lentil Soup')
  })

  it('disables the import button and says why until a recipe is ticked, and Select all and Clear tick and untick everything', async () => {
    const app = await open(`/recipes/import/${parentId}`, buildChoosingRoutes())
    const choose = app.button('Import the selected recipes')

    expect(choose.disabled).toBe(true)
    expect(choose.getAttribute('aria-describedby')).toBe('choose-reason')
    expect(text(app)).toContain('Tick at least one recipe to import it.')
    expect(app.button('Clear').disabled).toBe(true)

    app.button('Select all').click()
    await app.settle()
    expect(findBoxes(app).map((box) => box.getAttribute('aria-checked'))).toEqual(['true', 'true', 'true'])
    expect(app.button('Import the selected recipes').disabled).toBe(false)
    expect(text(app)).not.toContain('Tick at least one recipe')
    expect(app.button('Select all').disabled).toBe(true)

    app.button('Clear').click()
    await app.settle()
    expect(findBoxes(app).map((box) => box.getAttribute('aria-checked'))).toEqual(['false', 'false', 'false'])
    expect(app.button('Import the selected recipes').disabled).toBe(true)
  })

  it('sends the ticked recipes by place, shows the ones started and stays on the page', async () => {
    let chosen = false
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(
          chosen
            ? makeWaiting({
                children: [
                  {
                    ...makeListItem(childId, 'Fetched', { parentId, partIndex: 1, name: 'Pear Tart' }),
                  },
                ],
              })
            : makeWaiting(),
        ),
      [`POST ${imports}/${parentId}/choices`]: () => {
        chosen = true
        return Response.json([makeWaiting({ id: childId, state: 'Fetched', parentId, partIndex: 1 })], { status: 202 })
      },
      [`GET ${imports}/${childId}`]: () => Response.json(makeWaiting({ id: childId, state: 'Fetched' })),
    })

    findBoxes(app)[1]!.click()
    await app.settle()
    app.button('Import the selected recipes').click()
    await vi.waitFor(() => expect(text(app)).toContain('Already chosen'))

    expect(await findSentRequests(app, 'POST', `${imports}/${parentId}/choices`)[0]!.json()).toEqual({ indexes: [1] })
    expect(app.where().fullPath).toBe(`/recipes/import/${parentId}`)
    const chosenRows = [...app.root.querySelectorAll('[data-chosen-recipe]')]
    expect(chosenRows).toHaveLength(1)
    expect(chosenRows[0]!.textContent).toContain('Pear Tart')
    expect(chosenRows[0]!.textContent).toContain('Being read')
    expect(chosenRows[0]!.querySelector('a')!.getAttribute('href')).toBe(`/recipes/import/${childId}`)
    expect(app.root.querySelectorAll('[data-found-recipe]')).toHaveLength(2)
    expect(app.root.querySelector('h1')!.textContent).toBe('This file holds 3 recipes')
  })

  it('offers to import it all as one recipe, sends only that, and shows the whole-file import in place of the button', async () => {
    let chosen = false
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(
          chosen
            ? makeWaiting({
                children: [makeListItem(childId, 'Fetched', { parentId, partIndex: -1, name: 'cookbook.pdf' })],
              })
            : makeWaiting(),
        ),
      [`POST ${imports}/${parentId}/choices`]: () => {
        chosen = true
        return Response.json([makeWaiting({ id: childId, state: 'Fetched', parentId, partIndex: -1 })], { status: 202 })
      },
      [`GET ${imports}/${childId}`]: () => Response.json(makeWaiting({ id: childId, state: 'Fetched' })),
    })
    const button = app.root.querySelector<HTMLButtonElement>('[data-import-whole]')!
    expect(button.textContent).toContain('Import it all as one recipe')
    expect(button.disabled).toBe(false)
    app.root.querySelector<HTMLElement>('[data-import-whole-about]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')?.textContent).toContain('Use this if the file is really one recipe in several parts'))
    document.body.querySelector<HTMLElement>('[data-import-whole-about]')!.click()

    button.click()
    await vi.waitFor(() => expect(text(app)).toContain('Already chosen'))

    expect(await findSentRequests(app, 'POST', `${imports}/${parentId}/choices`)[0]!.json()).toEqual({ whole: true })
    expect(app.root.querySelector('[data-import-whole]')).toBeNull()
    const rows = [...app.root.querySelectorAll('[data-chosen-recipe]')]
    expect(rows).toHaveLength(1)
    expect(rows[0]!.textContent).toContain('cookbook.pdf')
    expect(rows[0]!.textContent).toContain('Being read')
    expect(rows[0]!.querySelector('a')!.getAttribute('href')).toBe(`/recipes/import/${childId}`)
    expect(app.root.querySelectorAll('[data-found-recipe]')).toHaveLength(3)
  })

  it('lists the entries of a Paprika file that were left out and offers no whole-file import', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(
          makeWaiting({ fileName: 'library.paprikarecipes', skipped: [{ name: 'junk', reason: 'It is not JSON text.' }] }),
        ),
    })

    const left = app.root.querySelector('[data-skipped]')!
    expect(left.querySelector('h2')!.textContent).toBe('Left out')
    const rows = [...left.querySelectorAll('[data-skipped-entry]')]
    expect(rows.map((row) => [...row.querySelectorAll('p')].map((line) => line.textContent))).toEqual([['junk', 'It is not JSON text.']])
    expect(app.root.querySelector('[data-import-whole]')).toBeNull()
    expect(app.root.querySelectorAll('[data-found-recipe]')).toHaveLength(3)
  })

  it('says 1 recipe, not 1 recipes, for a file with one', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting({ found: [makeFound(0, 'Lentil Soup')], skipped: [] })),
    })

    expect(app.root.querySelector('h1')!.textContent).toBe('This file holds 1 recipe')
    expect(app.root.querySelector('[data-skipped]')).toBeNull()
  })

  it('links a chosen recipe that was saved to the recipe and one that failed shows why', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(
          makeWaiting({
            children: [
              makeListItem('c-saved', 'Saved', { parentId, partIndex: 0, name: 'Lentil Soup', recipeId: 'recipe-1' }),
              makeListItem('c-failed', 'Failed', {
                parentId,
                partIndex: 2,
                name: 'Beet Salad',
                failure: { code: 'NothingReadable', message: 'The file was read, but no recipe could be found in its text.' },
              }),
            ],
          }),
        ),
    })

    const rows = [...app.root.querySelectorAll('[data-chosen-recipe]')]
    expect(rows[0]!.textContent).toContain('Saved as a recipe')
    expect(rows[0]!.querySelector('a')!.getAttribute('href')).toBe('/recipes/recipe-1')
    expect(rows[1]!.textContent).toContain('no recipe could be found')
    expect(app.root.querySelectorAll('[data-found-recipe]')).toHaveLength(1)
  })

  it('says every recipe was chosen when none is left to tick', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () =>
        Response.json(
          makeWaiting({
            children: recipes.map((recipe) =>
              makeListItem(`c-${recipe.index}`, 'Drafted', { parentId, partIndex: recipe.index, name: recipe.title }),
            ),
          }),
        ),
    })

    expect(app.root.querySelector('[data-found-recipe]')).toBeNull()
    expect(app.button('Import the selected recipes')).toBeUndefined()
  })

  it('shows the reason when the server refuses the choice and sends nothing else', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      ...buildChoosingRoutes(),
      [`POST ${imports}/${parentId}/choices`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:import-has-no-choice', title: 'x', status: 409, detail: 'This import is not waiting for a choice of recipes.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })

    findBoxes(app)[0]!.click()
    await app.settle()
    app.button('Import the selected recipes').click()
    await vi.waitFor(() => expect(text(app)).toContain('This import is not waiting for a choice of recipes.'))
  })

  it('keeps reading the import while a chosen recipe is being read and shows it when it is ready', async () => {
    let reads = 0
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => {
        reads++
        return Response.json(
          makeWaiting({ children: [makeListItem(childId, reads > 1 ? 'Drafted' : 'Queued', { parentId, partIndex: 0, name: 'Lentil Soup' })] }),
        )
      },
    })
    expect(text(app)).toContain('Being read')

    await vi.waitFor(() => expect(text(app)).toContain('Ready to review'), { timeout: 4000 })
    expect(reads).toBe(2)
  })

  it('has no sideways scroll classes that could push the list past a 360 px screen', async () => {
    const app = await open(`/recipes/import/${parentId}`, buildChoosingRoutes())

    expect(app.root.innerHTML).not.toMatch(/overflow-x-(scroll|auto)|whitespace-nowrap/)
  })
})

describe('discarding an import that waits', () => {
  it('asks first, says what goes, and does nothing when cancelled', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting()),
      [`DELETE ${imports}/${parentId}`]: () => new Response(null, { status: 204 }),
    })

    app.button('Discard').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    expect(findDialog()!.textContent).toContain('Discard this import?')
    expect(findDialog()!.textContent).toContain('The saved copy of the file is removed for good; recipes already chosen from it are kept.')
    findInDialog('Cancel').click()
    await app.settle()
    expect(findSentRequests(app, 'DELETE', `${imports}/${parentId}`)).toHaveLength(0)
  })

  it('discards on confirmation and returns to the import screen', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting()),
      [`GET ${imports}`]: () => Response.json([]),
      [`DELETE ${imports}/${parentId}`]: () => new Response(null, { status: 204 }),
    })

    app.button('Discard').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    findInDialog('Discard import').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/import'))
    expect(findSentRequests(app, 'DELETE', `${imports}/${parentId}`)).toHaveLength(1)
  })

  it('keeps the dialog open with the reason when the server refuses', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting()),
      [`DELETE ${imports}/${parentId}`]: () =>
        Response.json(
          { type: 'urn:kungfood:problem:import-not-discardable', title: 'x', status: 409, detail: 'Only an import that is waiting for a choice, waiting for review or failed can be discarded.' },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })

    app.button('Discard').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    findInDialog('Discard import').click()

    await expectToast('can be discarded')
    expect(app.where().fullPath).toBe(`/recipes/import/${parentId}`)
  })

  it('says so on the screen of an import that was discarded', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeWaiting({ state: 'Discarded', found: null, children: null })),
    })

    expect(app.root.querySelector('[data-discarded]')!.textContent).toContain('discarded')
  })
})

describe('the queue of imports in progress', () => {
  const queue = (items: ImportListItem[]) => ({ [`GET ${imports}`]: () => Response.json(items) })

  it('lists what is not finished with a status for each and a link to open it', async () => {
    const app = await openQueue(queue([
      makeListItem('a', 'Drafted', { name: 'Pear Tart' }),
      makeListItem('b', 'Failed', { name: 'broken.pdf', failure: { code: 'Unreadable', message: 'The file could not be read.' } }),
      makeListItem('c', 'NeedsChoice', { name: 'cookbook.pdf' }),
    ]))

    const section = app.root.querySelector('[data-import-queue]')!
    expect(section.querySelector('h2')!.textContent).toBe('Imports in progress')
    const rows = [...section.querySelectorAll('[data-import-item]')]
    expect(rows.map((row) => row.getAttribute('data-state'))).toEqual(['Drafted', 'Failed', 'NeedsChoice'])
    expect(rows[0]!.textContent).toContain('Ready to review')
    expect(rows[1]!.textContent).toContain('Did not work')
    expect(rows[1]!.textContent).toContain('The file could not be read.')
    expect(rows[2]!.textContent).toContain('Waiting for you to choose recipes')
    expect(rows[0]!.querySelector('a')!.getAttribute('href')).toBe('/recipes/import/a')
  })

  it('groups the recipes chosen from a document under it', async () => {
    const app = await openQueue(queue([
      makeListItem('doc', 'NeedsChoice'),
      makeListItem('x', 'Drafted', { name: 'Pear Tart', parentId: 'doc', partIndex: 1 }),
      makeListItem('y', 'Failed', { name: 'Beet Salad', parentId: 'doc', partIndex: 2 }),
    ]))

    const group = app.root.querySelector('[data-import-children]')!
    expect(group.closest('li')!.querySelector('[data-import-item]')!.getAttribute('data-import-id')).toBe('doc')
    expect([...group.querySelectorAll('[data-import-item]')].map((row) => row.getAttribute('data-import-id'))).toEqual(['x', 'y'])
    expect(app.root.querySelectorAll('[data-import-queue] > ul > li')).toHaveLength(1)
  })

  it('shows nothing when there is nothing in progress', async () => {
    const app = await open('/recipes/import', queue([]))
    await vi.waitFor(() => expect(findSentRequests(app, 'GET', imports)).toHaveLength(1))
    await app.settle()

    expect(app.root.querySelector('[data-import-queue]')).toBeNull()
  })

  it('reads the list again while an item is being read', async () => {
    let reads = 0
    const app = await openQueue({
      [`GET ${imports}`]: () => {
        reads++
        return Response.json([makeListItem('a', reads > 1 ? 'Drafted' : 'Queued', { name: 'Pear Tart' })])
      },
    })
    expect(app.root.querySelector('[data-import-item]')!.textContent).toContain('Being read')

    await vi.waitFor(() => expect(app.root.querySelector('[data-import-item]')!.textContent).toContain('Ready to review'), { timeout: 4000 })
    expect(reads).toBe(2)
  })

  it('discards an item after confirmation and reads the list again', async () => {
    let discarded = false
    const app = await openQueue({
      [`GET ${imports}`]: () => Response.json(discarded ? [] : [makeListItem('a', 'Failed', { name: 'broken.pdf' })]),
      [`DELETE ${imports}/a`]: () => {
        discarded = true
        return new Response(null, { status: 204 })
      },
    })

    await chooseFromMenu(findMenuButton(app.root, 'More for broken.pdf')!, 'Discard')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('broken.pdf')
    findInDialog('Discard import').click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-import-queue]')).toBeNull())
    expect(findSentRequests(app, 'DELETE', `${imports}/a`)).toHaveLength(1)
  })

  it('says the list could not be loaded when the server cannot be reached', async () => {
    const app = await openQueue()

    expect(app.root.querySelector('[data-import-queue]')!.textContent).toContain('Importing needs a connection.')
  })

  it('offers a way back to the document from a chosen recipe that failed', async () => {
    const app = await open(`/recipes/import/${childId}`, {
      [`GET ${imports}/${childId}`]: () =>
        Response.json({
          ...makeWaiting({ id: childId, state: 'Failed', found: null, children: null, parentId }),
          failure: { code: 'NothingReadable', message: 'No recipe could be found.' },
        }),
    })

    expect(text(app)).toContain('This import did not work')
    expect(app.root.querySelector('[data-back-to-choice]')!.getAttribute('href')).toBe(`/recipes/import/${parentId}`)
  })
})
