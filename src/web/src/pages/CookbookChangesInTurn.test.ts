import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { type FakeCookbook, makeCookbookItem, makeCookbookServer } from '@/test/cookbookFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findDialog, findRequests, readText } from '@/test/queries'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const bookId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const bakesId = '66666666-0000-4000-8000-000000000002'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const lentils = makeCookbookItem('55555555-0000-4000-8000-000000000001', 'Lentil soup')
const stew = makeCookbookItem('55555555-0000-4000-8000-000000000002', 'Bean stew')
const bread = makeCookbookItem('55555555-0000-4000-8000-000000000003', 'Soda bread')
const recipes = [lentils, stew, bread]

const gates = new Map<string, Promise<void>>()

/** Holds the answer to one route until the returned function is called. */
function holdRoute(route: string) {
  let release = () => {}
  gates.set(route, new Promise<void>((resolve) => (release = resolve)))
  return () => {
    gates.delete(route)
    release()
  }
}

type Answers = ReturnType<typeof makeCookbookServer>['answers']

async function openKept(start: FakeCookbook, override: (answers: Answers) => Answers = () => ({})) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const server = makeCookbookServer(base, bookId, recipes, start)
  const answers = Object.fromEntries(
    Object.entries({ ...server.answers, ...override(server.answers) }).map(([route, answer]) => [
      route,
      async (request: Request) => {
        await gates.get(route)
        return answer(request)
      },
    ]),
  )
  const app = await mountRoutedApp(
    `/cookbooks/${bookId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes`]: () => Response.json(recipes),
      ...answers,
    },
    true,
  )
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-name]')).not.toBeNull())
  return { app, held: server.held }
}

type App = Awaited<ReturnType<typeof openKept>>['app']
const loose = (...of: { id: string }[]): FakeCookbook => ({ loose: of.map((r) => r.id), sections: [] })
const find = (hook: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-recipe-${hook}]`)!
const findNewButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-section-new]')!
const findNewField = (app: App) => app.root.querySelector<HTMLInputElement>('[data-section-new-field] input')
const showsTitles = (app: App) => [...app.root.querySelectorAll('[data-recipe-list] [data-recipe-title]')].map((t) => readText(t))
const countSent = (app: App, method: string, path: string) => findRequests(app, method, path).length
const pressKey = (el: Element, key: string) => el.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }))

async function openPanel(app: App, title: string) {
  app.root.querySelector<HTMLButtonElement>(`button[aria-label="Move or remove ${title}"]`)!.click()
  await vi.waitFor(() => expect(readText(findDialog()?.querySelector('h2'))).toBe(title))
}

async function takeOut(app: App, title: string) {
  await openPanel(app, title)
  find('remove').click()
  await vi.waitFor(() => expect(findDialog()).toBeNull())
  await app.settle()
}

async function leaveAndComeBack(app: App) {
  await app.router.push('/cookbooks')
  await app.settle()
  await app.router.push(`/cookbooks/${bookId}`)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-recipe]')).not.toBeNull())
}

async function openAddPanel(app: App) {
  app.root.querySelector<HTMLButtonElement>('[data-add-recipes-open]')!.click()
  await vi.waitFor(() => expect(findDialog()?.querySelector('[data-add-recipes] input')).not.toBeNull())
  const search = findDialog()!.querySelector<HTMLInputElement>('[data-add-recipes] input')!
  search.focus()
  return search
}

async function typeNewSection(app: App, name: string) {
  findNewButton(app).click()
  await vi.waitFor(() => expect(document.activeElement).toBe(findNewField(app)))
  app.type(findNewField(app)!, name)
  return findNewField(app)!
}

async function startOrdering(app: App) {
  await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Change order')
  await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())
}

/** Long enough for every answer that is not held to arrive and be shown. */
async function letAnswersArrive(app: App) {
  for (let turn = 0; turn < 5; turn++) await app.settle()
}

beforeEach(async () => {
  gates.clear()
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('changes to a cookbook made one after another', () => {
  async function expectBothSaved(app: App, held: FakeCookbook, order: { id: string; title: string }[]) {
    await vi.waitFor(() => expect(held.loose).toEqual(order.map((r) => r.id)))
    await letAnswersArrive(app)
    expect(held.loose).toEqual(order.map((r) => r.id))
    expect(showsTitles(app)).toEqual(order.map((r) => r.title))
    expect(readToasts().join()).not.toContain('loaded again')
  }

  it('saves an order still on its way before an Undo from the page that was left, and keeps both', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await takeOut(app, 'Lentil soup')
    await leaveAndComeBack(app)
    await openPanel(app, 'Soda bread')
    const release = holdRoute(`PUT ${bookPath}/order`)
    find('earlier').click()

    await pressUndo()
    await letAnswersArrive(app)
    release()

    await expectBothSaved(app, held, [lentils, bread, stew])
  })

  it('keeps an order pressed while an Undo from the page that was left is under way', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await takeOut(app, 'Lentil soup')
    await leaveAndComeBack(app)
    await openPanel(app, 'Soda bread')
    const release = holdRoute(`PUT ${bookPath}/recipes/${lentils.id}`)
    await pressUndo()
    await vi.waitFor(() => expect(countSent(app, 'PUT', `${bookPath}/recipes/${lentils.id}`)).toBe(1))

    find('earlier').click()
    await letAnswersArrive(app)
    release()

    await expectBothSaved(app, held, [lentils, bread, stew])
  })

  it('keeps an order pressed while an Undo on the same page is under way', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await takeOut(app, 'Lentil soup')
    await openPanel(app, 'Soda bread')
    const release = holdRoute(`GET ${bookPath}`)
    await pressUndo()

    find('earlier').click()
    await letAnswersArrive(app)
    release()

    await expectBothSaved(app, held, [lentils, bread, stew])
  })

  it('keeps an order pressed while a recipe is being taken out', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await openPanel(app, 'Soda bread')
    const release = holdRoute(`DELETE ${bookPath}/recipes/${bread.id}`)
    find('remove').click()
    await openPanel(app, 'Lentil soup')

    find('later').click()
    release()

    await expectBothSaved(app, held, [stew, lentils])
  })

  const twoSections: FakeCookbook = {
    loose: [],
    sections: [
      { id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] },
      { id: bakesId, name: 'Bakes', recipeIds: [bread.id] },
    ],
  }

  it.each([
    { button: 'later', moved: lentils, out: stew },
    { button: 'earlier', moved: stew, out: lentils },
  ])('keeps a recipe moved $button in its section when its neighbour is taken out first', async ({ button, moved, out }) => {
    const { app, held } = await openKept(twoSections)
    await openPanel(app, out.title)
    const release = holdRoute(`DELETE ${bookPath}/recipes/${out.id}`)
    find('remove').click()
    await openPanel(app, moved.title)

    find(button).click()
    release()

    await vi.waitFor(() => expect(countSent(app, 'PUT', `${bookPath}/order`)).toBe(1))
    await letAnswersArrive(app)
    expect(held.sections.map((s) => s.recipeIds)).toEqual([[moved.id], [bread.id]])
  })

  it('keeps a recipe moved earlier in the section an Undo brings back meanwhile', async () => {
    const { app, held } = await openKept({ loose: [bread.id], sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] }] })
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')
    await vi.waitFor(() => expect(held.sections).toHaveLength(0))
    await letAnswersArrive(app)
    await openPanel(app, 'Bean stew')
    const release = holdRoute(`POST ${bookPath}/sections`)
    await pressUndo()
    await vi.waitFor(() => expect(countSent(app, 'POST', `${bookPath}/sections`)).toBe(1))

    find('earlier').click()
    release()

    await vi.waitFor(() => expect(held.sections[0]?.recipeIds).toEqual([stew.id, lentils.id]))
    await letAnswersArrive(app)
    expect(held.loose).toEqual([bread.id])
  })

  it('keeps the order of a recipe moved while its section is being removed', async () => {
    const { app, held } = await openKept(twoSections)
    const release = holdRoute(`DELETE ${bookPath}/sections/${soupsId}`)
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')
    await openPanel(app, 'Lentil soup')

    find('later').click()
    release()

    await vi.waitFor(() => expect(held.loose).toEqual([stew.id, lentils.id]))
    await letAnswersArrive(app)
    expect(showsTitles(app)).toEqual(['Bean stew', 'Lentil soup', 'Soda bread'])
  })

  it('scrolls to the card when its recipe or its section moves', async () => {
    const { app } = await openKept(twoSections)
    await openPanel(app, 'Lentil soup')
    await letAnswersArrive(app)
    const scrolled: (string | undefined)[] = []
    vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(function (this: Element) {
      scrolled.push((this as HTMLElement).dataset.recipeId)
    })

    find('later').click()
    await letAnswersArrive(app)
    expect(scrolled).toEqual([lentils.id])

    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Move down')
    await letAnswersArrive(app)
    expect(scrolled).toEqual([lentils.id, lentils.id])
  })

  it('does not scroll the page to the card again when an answer arrives', async () => {
    const { app } = await openKept(loose(lentils, stew))
    await openPanel(app, 'Lentil soup')
    await letAnswersArrive(app)
    const release = holdRoute(`PUT ${bookPath}/order`)
    find('later').click()
    await letAnswersArrive(app)
    const scroll = vi.fn()
    app.root.querySelectorAll<HTMLElement>('[data-recipe-id]').forEach((card) => (card.scrollIntoView = scroll))

    release()
    await letAnswersArrive(app)

    expect(scroll).not.toHaveBeenCalled()
  })

  it('does not send a change queued behind a refused one', async () => {
    const { app } = await openKept(loose(lentils, stew), () => ({
      [`PUT ${bookPath}/order`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.'),
    }))
    await openPanel(app, 'Lentil soup')
    const release = holdRoute(`PUT ${bookPath}/order`)
    find('later').click()
    find('remove').click()

    release()

    await expectToast('put back as it was')
    await letAnswersArrive(app)
    expect(countSent(app, 'DELETE', `${bookPath}/recipes/${lentils.id}`)).toBe(0)
  })

  it('keeps an order pressed while a new section is being saved', async () => {
    const { app, held } = await openKept(loose(lentils, stew))
    await typeNewSection(app, 'Sides')
    const release = holdRoute(`POST ${bookPath}/sections`)
    await startOrdering(app)

    app.root
      .querySelector<HTMLElement>('[data-sort-handle]')!
      .dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true, bubbles: true, cancelable: true }))
    release()

    await vi.waitFor(() => expect(held.loose).toEqual([stew.id, lentils.id]))
    await letAnswersArrive(app)
    expect(held.sections.map((s) => s.name)).toEqual(['Sides'])
    expect(readToasts().join()).not.toContain('loaded again')
  })

  it('shows a removal that was still under way when the page was left and opened again', async () => {
    const { app } = await openKept(loose(lentils, stew, bread))
    await openPanel(app, 'Lentil soup')
    const release = holdRoute(`DELETE ${bookPath}/recipes/${lentils.id}`)
    find('remove').click()
    await leaveAndComeBack(app)
    expect(showsTitles(app)).toEqual(['Lentil soup', 'Bean stew', 'Soda bread'])

    release()

    await vi.waitFor(() => expect(showsTitles(app)).toEqual(['Bean stew', 'Soda bread']))
  })

  it('says the cookbook changed, and shows its new cover, when someone else changed it', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await openPanel(app, 'Bean stew')
    held.loose = [stew.id, bread.id]

    find('later').click()

    await expectToast('This cookbook changed, so it was loaded again. Your change was not saved.')
    await vi.waitFor(() => expect(showsTitles(app)).toEqual(['Bean stew', 'Soda bread']))
    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('On the cover'))
  })

  it('brings a section back with an order made since, and shows it on the page now open', async () => {
    const { app, held } = await openKept({
      loose: [bread.id],
      sections: [
        { id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] },
        { id: bakesId, name: 'Bakes', recipeIds: [] },
      ],
    })
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Remove section')
    await vi.waitFor(() => expect(held.sections).toHaveLength(1))
    await app.settle()
    await leaveAndComeBack(app)
    await openPanel(app, 'Soda bread')
    ;[...findDialog()!.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((radio) => readText(radio) === 'Bakes')!.click()
    await vi.waitFor(() => expect(held.sections[0]!.recipeIds).toEqual([bread.id]))

    await pressUndo()

    await vi.waitFor(() => expect(held.sections.map((s) => s.name)).toEqual(['Soups', 'Bakes']))
    await vi.waitFor(() => expect(held.sections[0]!.recipeIds).toEqual([lentils.id, stew.id]))
    await letAnswersArrive(app)
    expect(held.sections[1]!.recipeIds).toEqual([bread.id])
    expect(held.loose).toEqual([])
    expect(showsTitles(app)).toEqual(['Lentil soup', 'Bean stew', 'Soda bread'])
    expect([...app.root.querySelectorAll('[data-section-heading]')].map((h) => readText(h))).toEqual(['Soups', 'Bakes'])
  })
})

describe('a change that gets no answer', () => {
  /** Lets the test end the time limit of the requests sent from here on. */
  function stubTimeLimit() {
    const limit = new AbortController()
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit.signal)
    return { timeout, pass: () => limit.abort(new DOMException('The operation timed out.', 'TimeoutError')) }
  }

  /** Ends as a real request does: only when its signal is aborted, at once if it already is. */
  const neverAnswer = (request: Request) =>
    new Promise<Response>((_, reject) => {
      const giveUp = () => reject(request.signal.reason)
      if (request.signal.aborted) giveUp()
      else request.signal.addEventListener('abort', giveUp)
    })

  async function sendUnanswered(save: boolean, canRead: boolean) {
    let orders = 0
    let reads = 0
    const { app, held } = await openKept(loose(lentils, stew), (answers) => ({
      [`PUT ${bookPath}/order`]: async (request) => {
        if (++orders > 1) return answers[`PUT ${bookPath}/order`]!(request)
        if (save) await answers[`PUT ${bookPath}/order`]!(request.clone())
        return neverAnswer(request)
      },
      [`GET ${bookPath}`]: (request) => (++reads > 1 && !canRead ? neverAnswer(request) : answers[`GET ${bookPath}`]!(request)),
    }))
    await openPanel(app, 'Lentil soup')
    const limit = stubTimeLimit()
    find('later').click()
    await vi.waitFor(() => expect(orders).toBe(1))
    return { app, held, limit }
  }

  it('is given up after twenty seconds, and the cookbook is read to see what was saved', async () => {
    const { app, limit } = await sendUnanswered(true, true)
    expect(limit.timeout).toHaveBeenCalledWith(20_000)

    limit.timeout.mockRestore()
    limit.pass()

    await expectToast('The connection dropped, so the cookbook was loaded again. Check your last change.')
    expect(showsTitles(app)).toEqual(['Bean stew', 'Lentil soup'])
  })

  it('puts the page back when the cookbook cannot be read either', async () => {
    const { app, limit } = await sendUnanswered(true, false)

    limit.pass()

    await expectToast('The change could not be saved, so the cookbook was put back as it was. Cookbooks need a connection.')
    expect(showsTitles(app)).toEqual(['Lentil soup', 'Bean stew'])
  })

  it('lets the changes made after it be saved', async () => {
    const { held, limit } = await sendUnanswered(false, true)
    limit.timeout.mockRestore()
    limit.pass()
    await expectToast('The connection dropped')

    find('later').click()

    await vi.waitFor(() => expect(held.loose).toEqual([stew.id, lentils.id]))
  })
})

describe('a section name refused', () => {
  const taken: FakeCookbook = { loose: [], sections: [{ id: soupsId, name: 'Soups', recipeIds: [] }] }
  const notSaved = '“Soups” was not saved. There is already a section with that name.'

  it('is told in a toast when Change order took its field away', async () => {
    const { app } = await openKept(taken)
    await typeNewSection(app, 'Soups')
    const release = holdRoute(`POST ${bookPath}/sections`)
    await startOrdering(app)

    release()

    await expectToast(notSaved)
  })

  it('is told in a toast when the page was left', async () => {
    const { app } = await openKept(taken)
    const field = await typeNewSection(app, 'Soups')
    const release = holdRoute(`POST ${bookPath}/sections`)
    field.blur()
    await app.router.push('/cookbooks')
    await app.settle()

    release()

    await expectToast(notSaved)
  })

  it('leaves focus where it was moved after Enter', async () => {
    const { app } = await openKept(taken)
    const field = await typeNewSection(app, 'Soups')
    const release = holdRoute(`POST ${bookPath}/sections`)
    pressKey(field, 'Enter')
    const search = await openAddPanel(app)

    release()
    await vi.waitFor(() => expect(field.getAttribute('aria-invalid')).toBe('true'))
    await letAnswersArrive(app)

    expect(document.activeElement).toBe(search)
  })

  it('puts focus in the field after a press of New section', async () => {
    const { app } = await openKept(taken)
    await typeNewSection(app, 'Soups')
    findNewButton(app).focus()

    findNewButton(app).click()

    await vi.waitFor(() => expect(findNewField(app)!.getAttribute('aria-invalid')).toBe('true'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findNewField(app)))
  })

  it('stays in the field when Rename is chosen while it is being saved', async () => {
    const { app } = await openKept({
      loose: [],
      sections: [
        { id: soupsId, name: 'Soups', recipeIds: [] },
        { id: bakesId, name: 'Bakes', recipeIds: [] },
      ],
    })
    app.root.querySelector<HTMLButtonElement>('[data-section-name-button]')!.click()
    await vi.waitFor(() => expect(document.activeElement?.tagName).toBe('INPUT'))
    const field = document.activeElement as HTMLInputElement
    app.type(field, 'Bakes')
    const release = holdRoute(`PUT ${bookPath}/sections/${soupsId}`)
    await chooseFromMenu(findMenuButton(app.root, 'More for Soups')!, 'Rename')
    await letAnswersArrive(app)

    release()

    await vi.waitFor(() => expect(field.getAttribute('aria-invalid')).toBe('true'))
    expect(field.value).toBe('Bakes')
  })
})

describe('focus while a change is being saved', () => {
  it('stays where it was moved when New section was pressed again', async () => {
    const { app, held } = await openKept(loose(lentils))
    await typeNewSection(app, 'Sides')
    const release = holdRoute(`POST ${bookPath}/sections`)
    findNewButton(app).click()
    const search = await openAddPanel(app)

    release()
    await vi.waitFor(() => expect(held.sections).toHaveLength(1))
    await vi.waitFor(() => expect(findNewField(app)!.value).toBe(''))
    await letAnswersArrive(app)

    expect(document.activeElement).toBe(search)
  })

  it('stays in a panel opened while a recipe is taken out', async () => {
    const { app } = await openKept(loose(lentils, stew))
    await openPanel(app, 'Lentil soup')
    const release = holdRoute(`DELETE ${bookPath}/recipes/${lentils.id}`)
    find('remove').click()
    const search = await openAddPanel(app)

    release()
    await vi.waitFor(() => expect(showsTitles(app)).toEqual(['Bean stew']))
    await letAnswersArrive(app)

    expect(document.activeElement).toBe(search)
  })

  it('goes to the last add button pressed only, without scrolling', async () => {
    const { app } = await openKept(loose(lentils))
    await openAddPanel(app)
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-add-row]')).toHaveLength(3))
    const findButton = (title: string) => findDialog()!.querySelector<HTMLButtonElement>(`button[aria-label="Add ${title}"]`)!
    const releaseStew = holdRoute(`PUT ${bookPath}/recipes/${stew.id}`)
    const releaseBread = holdRoute(`PUT ${bookPath}/recipes/${bread.id}`)
    const first = findButton('Bean stew')
    const last = findButton('Soda bread')
    for (const button of [first, last]) {
      button.focus()
      button.click()
      await app.settle()
      button.blur()
    }
    const focus = vi.spyOn(HTMLElement.prototype, 'focus')

    releaseStew()
    await letAnswersArrive(app)
    releaseBread()
    await vi.waitFor(() => expect(document.activeElement).toBe(last))
    await letAnswersArrive(app)

    expect(focus.mock.calls).toEqual([[{ preventScroll: true }]])
  })

  it('goes to the name when its field, gone back into while saving, closes', async () => {
    const { app } = await openKept({ loose: [], sections: [{ id: soupsId, name: 'Soups', recipeIds: [] }] })
    app.root.querySelector<HTMLButtonElement>('[data-section-name-button]')!.click()
    await vi.waitFor(() => expect(document.activeElement?.tagName).toBe('INPUT'))
    const field = document.activeElement as HTMLInputElement
    app.type(field, 'Stews')
    const release = holdRoute(`PUT ${bookPath}/sections/${soupsId}`)
    findNewButton(app).focus()
    field.focus()

    release()

    await vi.waitFor(() => expect(app.root.querySelector('[data-section-name-field] input')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-section-name-button]')))
  })
})
