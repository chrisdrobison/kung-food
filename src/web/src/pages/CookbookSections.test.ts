import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast, pressUndo } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeCookbookItem } from '@/test/cookbookFakes'

const bakeId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const bakesId = '66666666-0000-4000-8000-000000000002'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bakeId}`

const lentils = makeCookbookItem(soupId, 'Lentil soup')
const bread = makeCookbookItem('55555555-0000-4000-8000-000000000001', 'Soda bread')
const stew = makeCookbookItem('55555555-0000-4000-8000-000000000002', 'Bean stew')

let cookbook: { id: string; name: string; recipes: ReturnType<typeof makeCookbookItem>[]; sections: { id: string; name: string; recipeIds: string[] }[] }

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`GET ${base}/recipes`]: () => Response.json([lentils, bread, stew]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${base}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
  [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }),
  ...extra,
})

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/cookbooks/${bakeId}`, buildAnswerRoutes(extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-name]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const bookMenu = (app: App) => findMenuButton(app.root, 'More for this cookbook')!
const announced = (app: App) => app.root.querySelector('[data-cookbook-announcement]')!.textContent
const headings = (app: App) => [...app.root.querySelectorAll('[data-section-heading]')].map((h) => readText(h))
const findNameButton = (app: App, name: string) => [...app.root.querySelectorAll<HTMLButtonElement>('[data-section-name-button]')].find((b) => readText(b) === name)!
const findNameField = (app: App) => app.root.querySelector<HTMLInputElement>('[data-section-name-field] input')
const pressKey = (el: Element, key: string) => el.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))
const leave = (el: HTMLElement) => el.dispatchEvent(new FocusEvent('focusout', { bubbles: true }))
const countSent = (app: App, method: string, path: string) => findRequests(app, method, path).length

async function openNameField(app: App, name: string) {
  findNameButton(app, name).click()
  await vi.waitFor(() => expect(document.activeElement).toBe(findNameField(app)))
  return findNameField(app)!
}
const titles = (el: Element | null | undefined) => [...(el?.querySelectorAll('[data-cookbook-recipe] [data-recipe-title]') ?? [])].map((t) => readText(t))
const altKey = (el: HTMLElement, key: 'ArrowDown' | 'ArrowUp') => el.dispatchEvent(new KeyboardEvent('keydown', { key, altKey: true, bubbles: true, cancelable: true }))
const findRecipeHandle = (app: App, title: string) =>
  [...app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe]')].find((r) => readText(r.querySelector('[data-recipe-title]')) === title)!.querySelector<HTMLElement>('[data-sort-handle]')!
const findSectionHandle = (app: App, name: string) =>
  [...app.root.querySelectorAll<HTMLElement>('[data-order-section]')].find((s) => readText(s.querySelector('[data-section-name]')) === name)!.querySelector<HTMLElement>('[data-sort-handle="cookbook-section"]')!

async function startOrdering(app: App) {
  await chooseFromMenu(bookMenu(app), 'Change order')
  await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())
}

beforeEach(async () => {
  cookbook = {
    id: bakeId,
    name: 'Weeknights',
    recipes: [stew, lentils, bread],
    sections: [
      { id: soupsId, name: 'Soups', recipeIds: [lentils.id] },
      { id: bakesId, name: 'Bakes', recipeIds: [] },
    ],
  }
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the sections of a cookbook page', () => {
  it('shows the recipes in no section first with no heading, then each section with its name, and says an empty one has no recipes', async () => {
    const app = await open()

    const lists = [...app.root.querySelectorAll('[data-recipe-list]')]
    expect(lists).toHaveLength(2)
    expect(titles(lists[0])).toEqual(['Bean stew', 'Soda bread'])
    expect(headings(app)).toEqual(['Soups', 'Bakes'])
    expect(app.root.querySelector('h1')!.compareDocumentPosition(app.root.querySelector('h2')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(titles(lists[1])).toEqual(['Lentil soup'])
    expect(readText(app.root.querySelector('[data-section-empty]'))).toBe('No recipes yet.')
    expect(app.root.querySelector('[data-cookbook-count]')!.textContent).toBe('3 recipes')
  })

})

const sidesId = '66666666-0000-4000-8000-000000000003'
const madeSides = () => Response.json({ id: sidesId, name: 'Sides', recipeIds: [] }, { status: 201 })
const refuseName = () => makeProblemResponse(409, 'cookbook-section-name-taken', 'Another section of the cookbook has that name.')
const renamedStews = () => Response.json({ id: soupsId, name: 'Stews', recipeIds: [lentils.id] })

describe('naming a section where it stands', () => {
  it('turns the name into a field with its text selected, labelled Section name', async () => {
    const app = await open()

    const field = await openNameField(app, 'Soups')

    expect(field.value).toBe('Soups')
    expect([field.selectionStart, field.selectionEnd]).toEqual([0, 5])
    expect(readText(app.root.querySelector(`label[for="${field.id}"]`))).toBe('Section name')
  })

  it('saves once on Enter, though leaving the field follows, and puts focus back on the name', async () => {
    const app = await open({ [`PUT ${bookPath}/sections/${soupsId}`]: renamedStews })
    const field = await openNameField(app, 'Soups')
    app.type(field, 'Stews')

    pressKey(field, 'Enter')
    leave(field)

    await vi.waitFor(() => expect(headings(app)).toEqual(['Stews', 'Bakes']))
    await app.settle()
    expect(countSent(app, 'PUT', `${bookPath}/sections/${soupsId}`)).toBe(1)
    await vi.waitFor(() => expect(document.activeElement).toBe(findNameButton(app, 'Stews')))
  })

  it('saves when the field is left, without taking focus back', async () => {
    const app = await open({ [`PUT ${bookPath}/sections/${soupsId}`]: renamedStews })
    const field = await openNameField(app, 'Soups')
    app.type(field, 'Stews')

    findNameButton(app, 'Bakes').focus()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Stews', 'Bakes']))
    expect(countSent(app, 'PUT', `${bookPath}/sections/${soupsId}`)).toBe(1)
    expect(document.activeElement).toBe(findNameButton(app, 'Bakes'))
  })

  it.each([
    ['Escape is pressed', 'Stews', 'Escape'],
    ['the name is unchanged', 'Soups', 'Enter'],
    ['the name is emptied', '  ', 'Enter'],
  ])('puts the name back and sends nothing when %s', async (_, typed, key) => {
    const app = await open()
    const field = await openNameField(app, 'Soups')
    app.type(field, typed)

    pressKey(field, key)

    await vi.waitFor(() => expect(findNameField(app)).toBeNull())
    expect(headings(app)).toEqual(['Soups', 'Bakes'])
    expect(countSent(app, 'PUT', `${bookPath}/sections/${soupsId}`)).toBe(0)
    await vi.waitFor(() => expect(document.activeElement).toBe(findNameButton(app, 'Soups')))
  })

  it('keeps the field open with the reason when the name is refused, and Escape puts the old name back', async () => {
    const app = await open({ [`PUT ${bookPath}/sections/${soupsId}`]: refuseName })
    const field = await openNameField(app, 'Soups')
    app.type(field, 'bakes')

    pressKey(field, 'Enter')

    await vi.waitFor(() => expect(app.root.textContent).toContain('Another section of the cookbook has that name.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findNameField(app)))
    pressKey(findNameField(app)!, 'Escape')
    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups', 'Bakes']))
    expect(app.root.textContent).not.toContain('Another section of the cookbook has that name.')
  })

  it('renames from the section menu in the same field', async () => {
    const app = await open({ [`PUT ${bookPath}/sections/${soupsId}`]: renamedStews })

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Rename')

    await vi.waitFor(() => expect(document.activeElement).toBe(findNameField(app)))
    app.type(findNameField(app)!, 'Stews')
    pressKey(findNameField(app)!, 'Enter')
    await vi.waitFor(() => expect(headings(app)).toEqual(['Stews', 'Bakes']))
    expect(await findRequests(app, 'PUT', `${bookPath}/sections/${soupsId}`)[0]!.json()).toEqual({ name: 'Stews' })
  })
})

describe('New section', () => {
  const start = async (app: App) => {
    app.root.querySelector<HTMLButtonElement>('[data-section-new]')!.click()
    await vi.waitFor(() => expect(document.activeElement).toBe(findNameField(app)))
    return findNameField(app)!
  }

  it('makes the section once it has a name, announces it and puts focus on its name', async () => {
    const app = await open({ [`POST ${bookPath}/sections`]: madeSides })
    const field = await start(app)
    app.type(field, ' Sides ')

    pressKey(field, 'Enter')

    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups', 'Bakes', 'Sides']))
    expect(await findRequests(app, 'POST', `${bookPath}/sections`)[0]!.json()).toEqual({ name: 'Sides' })
    await vi.waitFor(() => expect(announced(app)).toBe('Sides added.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findNameButton(app, 'Sides')))
    expect(findNameField(app)).toBeNull()
  })

  it('makes nothing when the field is left empty', async () => {
    const app = await open()
    const field = await start(app)

    leave(field)

    await vi.waitFor(() => expect(findNameField(app)).toBeNull())
    expect(headings(app)).toEqual(['Soups', 'Bakes'])
    expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(0)
  })

  it('keeps the field with the reason when the name is refused', async () => {
    const app = await open({ [`POST ${bookPath}/sections`]: refuseName })
    const field = await start(app)
    app.type(field, 'soups')

    pressKey(field, 'Enter')

    await vi.waitFor(() => expect(app.root.textContent).toContain('Another section of the cookbook has that name.'))
    expect(findNameField(app)!.value).toBe('soups')
    expect(headings(app)).toEqual(['Soups', 'Bakes'])
  })
})

describe('the menu of a section', () => {
  it('offers Rename, Move up, Move down and Remove section, with the moves off at the ends', async () => {
    const app = await open()

    await openMenu(findMenuButton(app.root, 'More for Soups')!)

    const entries = [...document.body.querySelectorAll('[role="menuitem"]')]
    expect(entries.map((e) => readText(e))).toEqual(['Rename', 'Move up', 'Move down', 'Remove section'])
    expect(entries.map((e) => e.getAttribute('aria-disabled') === 'true' || e.hasAttribute('data-disabled'))).toEqual([false, true, false, false])
  })

  it('moves the section down and saves the order', async () => {
    const app = await open()

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Move down')

    await vi.waitFor(() => expect(headings(app)).toEqual(['Bakes', 'Soups']))
    await vi.waitFor(() => expect(countSent(app, 'PUT', `${bookPath}/order`)).toBe(1))
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for Soups')))
  })
})

describe('removing a section', () => {
  const mainsId = '66666666-0000-4000-8000-000000000004'
  const againId = '66666666-0000-4000-8000-000000000005'
  const removed = () => {
    cookbook = { ...cookbook, sections: cookbook.sections.filter((section) => section.id !== soupsId) }
    return new Response(null, { status: 204 })
  }
  const madeAgain = () => Response.json({ id: againId, name: 'Soups', recipeIds: [] }, { status: 201 })

  beforeEach(() => {
    cookbook.sections = [
      { id: bakesId, name: 'Bakes', recipeIds: [] },
      { id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] },
      { id: mainsId, name: 'Mains', recipeIds: [] },
    ]
  })

  it('asks nothing, keeps the recipes in no section and offers Undo', async () => {
    const app = await open({ [`DELETE ${bookPath}/sections/${soupsId}`]: removed })

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')

    await vi.waitFor(() => expect(headings(app)).toEqual(['Bakes', 'Mains']))
    expect(findDialog()).toBeNull()
    expect(titles(app.root.querySelector('[data-recipe-list]'))).toEqual(['Soda bread', 'Lentil soup', 'Bean stew'])
    await expectToast('“Soups” was removed.')
  })

  it('reads the household\'s cookbooks again, for the cover', async () => {
    const app = await open({ [`DELETE ${bookPath}/sections/${soupsId}`]: removed })
    await app.settle()
    const reads = countSent(app, 'GET', `${base}/cookbooks`)

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')

    await vi.waitFor(() => expect(countSent(app, 'GET', `${base}/cookbooks`)).toBeGreaterThan(reads))
  })

  it('brings back the section, its place and its recipes in order on Undo', async () => {
    const app = await open({ [`DELETE ${bookPath}/sections/${soupsId}`]: removed, [`POST ${bookPath}/sections`]: madeAgain })
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')

    await pressUndo()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Bakes', 'Soups', 'Mains']))
    expect(await findRequests(app, 'POST', `${bookPath}/sections`)[0]!.json()).toEqual({ name: 'Soups' })
    await vi.waitFor(() => expect(countSent(app, 'PUT', `${bookPath}/order`)).toBe(1))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({
      recipeIds: [bread.id],
      sections: [
        { id: bakesId, recipeIds: [] },
        { id: againId, recipeIds: [lentils.id, stew.id] },
        { id: mainsId, recipeIds: [] },
      ],
    })
  })

  it('loads the cookbook again and says so when it changed before the Undo', async () => {
    const app = await open({
      [`DELETE ${bookPath}/sections/${soupsId}`]: removed,
      [`POST ${bookPath}/sections`]: madeAgain,
      [`PUT ${bookPath}/order`]: () => {
        cookbook = { ...cookbook, sections: [{ id: againId, name: 'Soups', recipeIds: [] }] }
        return makeProblemResponse(409, 'cookbook-order-mismatch', 'The order no longer fits.')
      },
    })
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')

    await pressUndo()

    await vi.waitFor(() => expect(document.body.textContent).toContain('The cookbook changed, so it was loaded again. “Soups” is back, but not in its place.'))
    expect(headings(app)).toEqual(['Soups'])
  })

  it('keeps the section and says why when the server refuses', async () => {
    const app = await open({ [`DELETE ${bookPath}/sections/${soupsId}`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')

    await expectToast('put back as it was')
    expect(headings(app)).toEqual(['Bakes', 'Soups', 'Mains'])
  })
})

describe('changing the order with sections', () => {
  it('labels the recipes in no section and gives each section a name row with a handle', async () => {
    const app = await open()

    await startOrdering(app)

    expect(readText(app.root.querySelector('[data-order-none]'))).toBe('No section')
    expect([...app.root.querySelectorAll('[data-order-section] [data-section-name]')].map((n) => readText(n))).toEqual(['Soups', 'Bakes'])
    expect(findSectionHandle(app, 'Soups').getAttribute('aria-label')).toContain('Move Soups, position 1 of 2')
  })

  it('goes on into the next list with Alt and the arrow at the end of one, says where, saves the order and keeps the handle focused', async () => {
    const app = await open()
    await startOrdering(app)
    findRecipeHandle(app, 'Soda bread').focus()

    altKey(findRecipeHandle(app, 'Soda bread'), 'ArrowDown')

    await vi.waitFor(() => expect(announced(app)).toBe('Soda bread moved to position 1 of 2 in Soups.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findRecipeHandle(app, 'Soda bread')))
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({
      recipeIds: [stew.id],
      sections: [
        { id: soupsId, recipeIds: [bread.id, lentils.id] },
        { id: bakesId, recipeIds: [] },
      ],
    })
  })

  it('moves a section with Alt and the arrow, says its place and keeps its handle focused', async () => {
    const app = await open()
    await startOrdering(app)
    findSectionHandle(app, 'Soups').focus()

    altKey(findSectionHandle(app, 'Soups'), 'ArrowDown')

    await vi.waitFor(() => expect(announced(app)).toBe('Soups moved to position 2 of 2.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findSectionHandle(app, 'Soups')))
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect((await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).sections.map((s: { id: string }) => s.id)).toEqual([bakesId, soupsId])
  })

  it('says a section is already first instead of moving it', async () => {
    const app = await open()
    await startOrdering(app)

    altKey(findSectionHandle(app, 'Soups'), 'ArrowUp')

    await vi.waitFor(() => expect(announced(app)).toBe('Soups is already first.'))
    expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(0)
  })

  it('shows every section while the order is changed, an empty one too, and offers Change order for a lone recipe when there is a section', async () => {
    cookbook = { ...cookbook, recipes: [stew], sections: [{ id: bakesId, name: 'Bakes', recipeIds: [] }] }
    const app = await open()

    await openMenu(bookMenu(app))
    expect(findEntryNamed('Change order')).toBeDefined()
    findEntryNamed('Change order')!.click()

    await vi.waitFor(() => expect(findSectionHandle(app, 'Bakes')).toBeDefined())
  })

  it('puts the order back and says so when the server refuses it', async () => {
    const app = await open({ [`PUT ${bookPath}/order`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })
    await startOrdering(app)

    altKey(findRecipeHandle(app, 'Soda bread'), 'ArrowDown')

    await expectToast('put back as it was')
    expect(titles(app.root.querySelector('[data-order-list] ul'))).toEqual(['Bean stew', 'Soda bread'])
  })

  it('loads the recipes and the sections again when the server says someone else changed the cookbook', async () => {
    const app = await open({ [`PUT ${bookPath}/order`]: () => makeProblemResponse(409, 'cookbook-order-mismatch', 'That order is not the cookbook.') })
    await startOrdering(app)
    cookbook = { ...cookbook, sections: [{ id: bakesId, name: 'Bakes', recipeIds: [stew.id] }, ...cookbook.sections.slice(0, 1)] }

    altKey(findRecipeHandle(app, 'Soda bread'), 'ArrowDown')

    await expectToast('This cookbook changed, so it was loaded again.')
    expect([...app.root.querySelectorAll('[data-order-section] [data-section-name]')].map((n) => readText(n))).toEqual(['Bakes', 'Soups'])
    expect(titles(app.root.querySelector('[data-order-list]'))).toEqual(['Soda bread', 'Bean stew', 'Lentil soup'])
  })
})

describe('a section while something else is under way', () => {
  const newField = (app: App) => app.root.querySelector<HTMLInputElement>('[data-section-new-field] input')
  const newButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-section-new]')!

  async function typeNewName(app: App, name: string) {
    newButton(app).click()
    await vi.waitFor(() => expect(document.activeElement).toBe(newField(app)))
    app.type(newField(app)!, name)
    return newField(app)!
  }

  /** A press as a browser gives it: the field is left unless the press prevents that. */
  function pressNewSection(app: App) {
    if (newButton(app).dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true }))) (document.activeElement as HTMLElement).blur()
    newButton(app).click()
  }

  function makeGate() {
    let release: () => void = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    return { passed, release: () => release() }
  }

  it('saves the typed name once on New section pressed again, and opens a new empty field', async () => {
    const gate = makeGate()
    const app = await open({
      [`POST ${bookPath}/sections`]: async () => {
        await gate.passed
        return madeSides()
      },
    })
    await typeNewName(app, 'Sides')

    pressNewSection(app)
    pressNewSection(app)
    gate.release()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups', 'Bakes', 'Sides']))
    await vi.waitFor(() => expect(newField(app)?.value).toBe(''))
    expect(document.activeElement).toBe(newField(app))
    expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(1)
  })

  it('keeps the field with its text and the reason when the name is refused on New section pressed again', async () => {
    const app = await open({ [`POST ${bookPath}/sections`]: refuseName })
    await typeNewName(app, 'Soups')

    pressNewSection(app)

    await vi.waitFor(() => expect(app.root.querySelector('[data-section-new-field]')!.textContent).toContain('Another section of the cookbook has that name.'))
    expect(newField(app)!.value).toBe('Soups')
    expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(1)
  })

  it('only focuses an empty new field on New section pressed again', async () => {
    const app = await open()
    await typeNewName(app, '')

    pressNewSection(app)

    await vi.waitFor(() => expect(document.activeElement).toBe(newField(app)))
    expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(0)
  })

  it('closes the new section field on Change order, and still saves the name', async () => {
    const gate = makeGate()
    const app = await open({
      [`POST ${bookPath}/sections`]: async () => {
        await gate.passed
        return madeSides()
      },
    })
    const field = await typeNewName(app, 'Sides')
    field.blur()

    await startOrdering(app)
    gate.release()
    await app.settle()
    app.root.querySelector<HTMLButtonElement>('[data-order-done]')!.click()
    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups', 'Bakes', 'Sides']))

    expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(1)
    expect(newField(app)).toBeNull()
  })

  it('leaves focus where it was moved while the name was being saved', async () => {
    const gate = makeGate()
    const app = await open({
      [`PUT ${bookPath}/sections/${soupsId}`]: async () => {
        await gate.passed
        return renamedStews()
      },
    })
    const field = await openNameField(app, 'Soups')
    app.type(field, 'Stews')
    pressKey(field, 'Enter')
    const elsewhere = app.root.querySelector<HTMLButtonElement>('[data-add-recipes-open]')!
    elsewhere.focus()

    gate.release()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Stews', 'Bakes']))
    await app.settle()
    expect(document.activeElement).toBe(elsewhere)
  })

  it('removes a section once for two presses of Remove section', async () => {
    const gate = makeGate()
    const app = await open({
      [`DELETE ${bookPath}/sections/${soupsId}`]: async () => {
        await gate.passed
        return new Response(null, { status: 204 })
      },
    })
    const sectionMenu = () => findMenuButton(app.root, 'More for Soups')!

    await chooseFromMenu(sectionMenu(), 'Remove section')
    await chooseFromMenu(sectionMenu(), 'Remove section')
    gate.release()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Bakes']))
    await app.settle()
    expect(countSent(app, 'DELETE', `${bookPath}/sections/${soupsId}`)).toBe(1)
  })

  it('sends nothing for a second press of Remove section that runs once the section is gone', async () => {
    const gate = makeGate()
    const app = await open({
      [`DELETE ${bookPath}/sections/${soupsId}`]: async () => {
        await gate.passed
        return new Response(null, { status: 204 })
      },
    })
    const sectionMenu = () => findMenuButton(app.root, 'More for Soups')!
    await chooseFromMenu(sectionMenu(), 'Remove section')
    await vi.waitFor(() => expect(countSent(app, 'DELETE', `${bookPath}/sections/${soupsId}`)).toBe(1))
    await openMenu(sectionMenu())

    // The menu runs the pressed item on a timer once it has closed, held here until the first removal is answered.
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    findEntryNamed('Remove section')!.click()
    gate.release()
    while (headings(app).includes('Soups')) await app.settle()
    vi.advanceTimersByTime(1000)
    await app.settle()

    expect(headings(app)).toEqual(['Bakes'])
    expect(countSent(app, 'DELETE', `${bookPath}/sections/${soupsId}`)).toBe(1)
  })
})
