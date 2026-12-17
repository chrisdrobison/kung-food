import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, entryNamed, menuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const bakeId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const bakesId = '66666666-0000-4000-8000-000000000002'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bakeId}`

const item = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const lentils = item(soupId, 'Lentil soup')
const bread = item('55555555-0000-4000-8000-000000000001', 'Soda bread')
const stew = item('55555555-0000-4000-8000-000000000002', 'Bean stew')

let cookbook: { id: string; name: string; recipes: ReturnType<typeof item>[]; sections: { id: string; name: string; recipeIds: string[] }[] }

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const answers = (extra: Answers = {}): Answers => ({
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
  const app = await mountRoutedApp(`/cookbooks/${bakeId}`, answers(extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-name]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (label: string) => [...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const requests = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const bookMenu = (app: App) => menuButton(app.root, 'More for this cookbook')!
const announced = (app: App) => app.root.querySelector('[data-cookbook-announcement]')!.textContent
const headings = (app: App) => [...app.root.querySelectorAll('[data-section-heading]')].map((h) => text(h))
const titles = (el: Element | null | undefined) => [...(el?.querySelectorAll('[data-cookbook-recipe] [data-recipe-title]') ?? [])].map((t) => text(t))
const altKey = (el: HTMLElement, key: 'ArrowDown' | 'ArrowUp') => el.dispatchEvent(new KeyboardEvent('keydown', { key, altKey: true, bubbles: true, cancelable: true }))
const recipeHandle = (app: App, title: string) =>
  [...app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe]')].find((r) => text(r.querySelector('[data-recipe-title]')) === title)!.querySelector<HTMLElement>('[data-sort-handle]')!
const sectionHandle = (app: App, name: string) =>
  [...app.root.querySelectorAll<HTMLElement>('[data-order-section]')].find((s) => text(s.querySelector('[data-section-name]')) === name)!.querySelector<HTMLElement>('[data-sort-handle="cookbook-section"]')!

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
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the sections of a cookbook page', () => {
  it('shows the recipes in no section first with no heading, then each section with its name and count, and says an empty one has no recipes', async () => {
    const app = await open()

    const lists = [...app.root.querySelectorAll('[data-recipe-list]')]
    expect(lists).toHaveLength(2)
    expect(titles(lists[0])).toEqual(['Bean stew', 'Soda bread'])
    expect(headings(app)).toEqual(['Soups 1', 'Bakes 0'])
    expect(app.root.querySelector('h1')!.compareDocumentPosition(app.root.querySelector('h2')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(titles(lists[1])).toEqual(['Lentil soup'])
    expect(text(app.root.querySelector('[data-section-empty]'))).toBe('No recipes yet.')
    expect(app.root.querySelector('[data-cookbook-count]')!.textContent).toBe('3')
  })

  it('makes a section from the cookbook menu, sends its name, announces it and puts focus on its heading', async () => {
    const app = await open({
      [`POST ${bookPath}/sections`]: () => Response.json({ id: '66666666-0000-4000-8000-000000000003', name: 'Sides', recipeIds: [] }, { status: 201 }),
    })
    await chooseFromMenu(bookMenu(app), 'New section')
    await vi.waitFor(() => expect(text(dialog()!.querySelector('h2'))).toBe('New section'))
    app.type(dialog()!.querySelector<HTMLInputElement>('input')!, ' Sides ')

    inDialog('Add section').click()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups 1', 'Bakes 0', 'Sides 0']))
    expect(await requests(app, 'POST', `${bookPath}/sections`)[0]!.json()).toEqual({ name: ' Sides ' })
    await vi.waitFor(() => expect(announced(app)).toBe('Sides added.'))
    await vi.waitFor(() => expect(text(document.activeElement)).toBe('Sides 0'))
  })

  it('shows what the server refused on the name field and keeps the dialog open', async () => {
    const app = await open({ [`POST ${bookPath}/sections`]: () => problem(409, 'cookbook-section-name-taken', 'Another section of the cookbook has that name.') })
    await chooseFromMenu(bookMenu(app), 'New section')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    app.type(dialog()!.querySelector<HTMLInputElement>('input')!, 'soups')

    inDialog('Add section').click()

    await vi.waitFor(() => expect(dialog()!.textContent).toContain('Another section of the cookbook has that name.'))
    expect(headings(app)).toEqual(['Soups 1', 'Bakes 0'])
  })

  it('renames a section from its menu', async () => {
    const app = await open({ [`PUT ${bookPath}/sections/${soupsId}`]: () => Response.json({ id: soupsId, name: 'Stews', recipeIds: [lentils.id] }) })
    await chooseFromMenu(menuButton(app.root, 'More for Soups')!, 'Rename section')
    await vi.waitFor(() => expect(text(dialog()!.querySelector('h2'))).toBe('Rename section'))
    expect(dialog()!.querySelector<HTMLInputElement>('input')!.value).toBe('Soups')
    app.type(dialog()!.querySelector<HTMLInputElement>('input')!, 'Stews')

    inDialog('Save').click()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Stews 1', 'Bakes 0']))
    expect(await requests(app, 'PUT', `${bookPath}/sections/${soupsId}`)[0]!.json()).toEqual({ name: 'Stews' })
  })

  it('asks before removing a section, keeps its recipes in the cookbook at the end of those in no section and leaves the others', async () => {
    const app = await open({ [`DELETE ${bookPath}/sections/${soupsId}`]: () => new Response(null, { status: 204 }) })
    await chooseFromMenu(menuButton(app.root, 'More for Soups')!, 'Remove section')
    await vi.waitFor(() => expect(text(dialog()!.querySelector('h2'))).toBe('Remove this section?'))
    expect(text(dialog()!.querySelector('[data-section-remove-warning]'))).toBe('“Soups” is removed. Its recipes stay in the cookbook.')

    inDialog('Remove section').click()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Bakes 0']))
    expect(titles(app.root.querySelector('[data-recipe-list]'))).toEqual(['Bean stew', 'Soda bread', 'Lentil soup'])
    expect(requests(app, 'DELETE', `${bookPath}/sections/${soupsId}`)).toHaveLength(1)
  })

  it('offers Move to section above Remove from cookbook only when there are sections', async () => {
    const app = await open()
    await openMenu(recipeMenuOf(app, 'Bean stew'))
    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => text(e))).toEqual(['Move to section', 'Remove from cookbook'])
  })

  it('offers no Move to section when the cookbook has no sections', async () => {
    cookbook.sections = []
    const app = await open()
    await openMenu(recipeMenuOf(app, 'Bean stew'))
    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => text(e))).toEqual(['Remove from cookbook'])
  })

  it('moves a recipe to the end of the chosen section by sending the order, and says so', async () => {
    const app = await open()
    await chooseFromMenu(recipeMenuOf(app, 'Bean stew'), 'Move to section')
    await vi.waitFor(() => expect(text(dialog()!.querySelector('h2'))).toBe('Move “Bean stew”'))
    const radios = [...dialog()!.querySelectorAll<HTMLElement>('[role="radio"]')]
    expect(radios.map((r) => text(r.closest('label')))).toEqual(['No section', 'Soups', 'Bakes'])
    expect(radios.map((r) => r.getAttribute('aria-checked'))).toEqual(['true', 'false', 'false'])
    radios[1]!.click()

    inDialog('Move').click()

    await vi.waitFor(() => expect(announced(app)).toBe('Bean stew moved to Soups.'))
    expect(titles([...app.root.querySelectorAll('[data-recipe-list]')][1])).toEqual(['Lentil soup', 'Bean stew'])
    await vi.waitFor(() => expect(document.activeElement).toBe(recipeMenuOf(app, 'Bean stew')))
    await vi.waitFor(() => expect(requests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await requests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({
      recipeIds: [bread.id],
      sections: [
        { id: soupsId, recipeIds: [lentils.id, stew.id] },
        { id: bakesId, recipeIds: [] },
      ],
    })
  })

  it('moves a recipe out of its section with the current one chosen to start with', async () => {
    const app = await open()
    await chooseFromMenu(recipeMenuOf(app, 'Lentil soup'), 'Move to section')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    const radios = [...dialog()!.querySelectorAll<HTMLElement>('[role="radio"]')]
    expect(radios.map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true', 'false'])
    radios[0]!.click()

    inDialog('Move').click()

    await vi.waitFor(() => expect(announced(app)).toBe('Lentil soup moved out of its section.'))
    expect(titles(app.root.querySelector('[data-recipe-list]'))).toEqual(['Bean stew', 'Soda bread', 'Lentil soup'])
  })
})

const recipeMenuOf = (app: App, title: string) => menuButton(app.root, `More for ${title}`)!

describe('changing the order with sections', () => {
  it('labels the recipes in no section and gives each section a name row with a handle', async () => {
    const app = await open()

    await startOrdering(app)

    expect(text(app.root.querySelector('[data-order-none]'))).toBe('No section')
    expect([...app.root.querySelectorAll('[data-order-section] [data-section-name]')].map((n) => text(n))).toEqual(['Soups', 'Bakes'])
    expect(sectionHandle(app, 'Soups').getAttribute('aria-label')).toContain('Move Soups, position 1 of 2')
  })

  it('goes on into the next list with Alt and the arrow at the end of one, says where, saves the order and keeps the handle focused', async () => {
    const app = await open()
    await startOrdering(app)
    recipeHandle(app, 'Soda bread').focus()

    altKey(recipeHandle(app, 'Soda bread'), 'ArrowDown')

    await vi.waitFor(() => expect(announced(app)).toBe('Soda bread moved to position 1 of 2 in Soups.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(recipeHandle(app, 'Soda bread')))
    await vi.waitFor(() => expect(requests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await requests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({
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
    sectionHandle(app, 'Soups').focus()

    altKey(sectionHandle(app, 'Soups'), 'ArrowDown')

    await vi.waitFor(() => expect(announced(app)).toBe('Soups moved to position 2 of 2.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(sectionHandle(app, 'Soups')))
    await vi.waitFor(() => expect(requests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect((await requests(app, 'PUT', `${bookPath}/order`)[0]!.json()).sections.map((s: { id: string }) => s.id)).toEqual([bakesId, soupsId])
  })

  it('says a section is already first instead of moving it', async () => {
    const app = await open()
    await startOrdering(app)

    altKey(sectionHandle(app, 'Soups'), 'ArrowUp')

    await vi.waitFor(() => expect(announced(app)).toBe('Soups is already first.'))
    expect(requests(app, 'PUT', `${bookPath}/order`)).toHaveLength(0)
  })

  it('shows every section while the order is changed, an empty one too, and offers Change order for a lone recipe when there is a section', async () => {
    cookbook = { ...cookbook, recipes: [stew], sections: [{ id: bakesId, name: 'Bakes', recipeIds: [] }] }
    const app = await open()

    await openMenu(bookMenu(app))
    expect(entryNamed('Change order')).toBeDefined()
    entryNamed('Change order')!.click()

    await vi.waitFor(() => expect(sectionHandle(app, 'Bakes')).toBeDefined())
  })

  it('puts the order back and says so when the server refuses it', async () => {
    const app = await open({ [`PUT ${bookPath}/order`]: () => problem(500, 'server-error', 'Something went wrong.') })
    await startOrdering(app)

    altKey(recipeHandle(app, 'Soda bread'), 'ArrowDown')

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-problem]')!.textContent).toContain('put back as it was'))
    expect(titles(app.root.querySelector('[data-order-list] ul'))).toEqual(['Bean stew', 'Soda bread'])
  })

  it('loads the recipes and the sections again when the server says someone else changed the cookbook', async () => {
    const app = await open({ [`PUT ${bookPath}/order`]: () => problem(409, 'cookbook-order-mismatch', 'That order is not the cookbook.') })
    await startOrdering(app)
    cookbook = { ...cookbook, sections: [{ id: bakesId, name: 'Bakes', recipeIds: [stew.id] }, ...cookbook.sections.slice(0, 1)] }

    altKey(recipeHandle(app, 'Soda bread'), 'ArrowDown')

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-problem]')!.textContent).toContain('Someone else changed this cookbook'))
    expect([...app.root.querySelectorAll('[data-order-section] [data-section-name]')].map((n) => text(n))).toEqual(['Bakes', 'Soups'])
    expect(titles(app.root.querySelector('[data-order-list]'))).toEqual(['Soda bread', 'Bean stew', 'Lentil soup'])
  })
})
