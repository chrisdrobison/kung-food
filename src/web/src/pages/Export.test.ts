import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { closePanel, findPanel, openPanel } from '@/test/accountPage'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

import { expectToast } from '@/test/toasts'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(soup),
  [`GET /api/households/${householdId}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
  [`GET /api/households/${householdId}/cookbooks`]: () => Response.json([]),
}
const throwFetchFailure = () => {
  throw new TypeError('Failed to fetch')
}

async function openRecipe(answers: Record<string, () => Response> = online) {
  stubViewport(390)
  stubContainerWidth(360)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const setOnLine = (value: boolean) => vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(value)

let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  browser.restore()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('downloading a recipe', () => {
  const moreFor = (app: Awaited<ReturnType<typeof openRecipe>>) => findMenuButton(app.root, 'More for this recipe')!

  it('is an item in the recipe menu that links to the recipe export', async () => {
    const app = await openRecipe()
    await openMenu(moreFor(app))
    const item = findEntryNamed('Download')!

    expect(item.getAttribute('href')).toBe(`/api/households/${householdId}/recipes/${soupId}/export`)
    expect(item.hasAttribute('download')).toBe(true)
    expect(item.hasAttribute('data-disabled')).toBe(false)
    expect(app.root.querySelector('[data-recipe-download]')).toBeNull()
    expect(app.root.textContent).not.toContain('JSON-LD')
    app.stop()
    app.unmount()
  })

  it('is disabled and not a link while the recipe is shown from the copy on the device', async () => {
    const app = await openRecipe(online)
    app.stop()
    app.unmount()
    const second = await openRecipe({
      'GET /api/auth/me': throwFetchFailure,
      'GET /api/households': throwFetchFailure,
      [recipePath]: throwFetchFailure,
    })
    await openMenu(moreFor(second))
    const item = findEntryNamed('Download')!

    expect(item.hasAttribute('data-disabled')).toBe(true)
    expect(item.getAttribute('href')).toBeNull()
    expect(second.root.querySelector('[data-offline-needs]')!.textContent).toContain('download')
    second.stop()
    second.unmount()
  })

  it('is disabled and not a link when the browser reports no connection', async () => {
    setOnLine(false)
    const app = await openRecipe()
    await openMenu(moreFor(app))
    const item = findEntryNamed('Download')!

    expect(item.hasAttribute('data-disabled')).toBe(true)
    expect(item.getAttribute('href')).toBeNull()
    expect(app.root.querySelector('[data-offline-needs]')!.textContent).toContain('download')
    app.stop()
    app.unmount()
  })
})

describe('downloading everything', () => {
  const account = {
    ...online,
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
  }

  async function openAccount(answers: Record<string, () => Response> = account) {
    stubViewport(390)
    const app = await mountRoutedApp('/account', answers, true)
    mounted = app
    await openPanel(app, 'data')
    return app
  }

  const findData = () => findPanel()!.querySelector<HTMLElement>('[data-your-data]')!

  it('is in the Your data panel, a Download link in the Download everything row', async () => {
    await openAccount()
    await vi.waitFor(() => expect(findData().querySelector('a[data-download-everything]')).not.toBeNull())
    const link = findData().querySelector<HTMLAnchorElement>('a[data-download-everything]')!

    expect(link.textContent).toContain('Download')
    expect(link.getAttribute('aria-label')).toBe('Download everything')
    expect(findData().querySelector('li')!.textContent).toContain('Download everything')
    expect(link.getAttribute('href')).toBe(`/api/households/${householdId}/export`)
    expect(link.hasAttribute('download')).toBe(true)
  })

  it('is disabled with its reason when the browser reports no connection', async () => {
    setOnLine(false)
    await openAccount()
    const section = findData()

    expect(section.querySelector('a')).toBeNull()
    expect(section.querySelector('[data-download-everything]')!.hasAttribute('disabled')).toBe(true)
    expect(section.textContent).toContain('Downloading and bringing in an archive need a connection.')
  })

  it('still downloads when only the sign-in methods could not be read', async () => {
    await openAccount({ ...account, 'GET /api/auth/sign-in-methods': throwFetchFailure })

    await vi.waitFor(() => expect(findData().querySelector('a[data-download-everything]')).not.toBeNull())
    expect(findData().textContent).not.toContain('need a connection')
  })
})

describe('bringing an archive in', () => {
  const restoresPath = `/api/households/${householdId}/archive-restores`
  const account = {
    ...online,
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    [`GET ${restoresPath}`]: () => Response.json([]),
  }
  const done = {
    id: 'restore-1',
    state: 'Done',
    startedAt: '2026-12-10T10:00:00Z',
    recipesTotal: 3,
    recipesDone: 3,
    fileName: 'kung-food.zip',
    finishedAt: '2026-12-10T10:00:05Z',
    summary: {
      added: 2,
      alreadyHere: 1,
      photosAdded: 1,
      unreadable: [{ file: 'recipes/broken-0001.jsonld', reason: 'It is not JSON.' }],
      cookbooksMade: ['Weeknights'],
      cookbooksFilled: [],
    },
  }

  async function openAccount(answers: Record<string, () => Response> = account) {
    stubViewport(390)
    const app = await mountRoutedApp('/account', answers, true)
    mounted = app
    await openPanel(app, 'data')
    return app
  }

  const findData = () => findPanel()!.querySelector<HTMLElement>('[data-your-data]')!

  async function chooseZip(input: HTMLInputElement) {
    await vi.waitFor(() => expect(input.disabled).toBe(false))
    Object.defineProperty(input, 'files', { value: [new File([new Uint8Array(20)], 'kung-food.zip')], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
  }

  it('takes no zip until the household is known', async () => {
    let answerHouseholds: (response: Response) => void = () => {}
    await openAccount({
      ...account,
      'GET /api/households': () => new Promise<Response>((resolve) => (answerHouseholds = resolve)) as unknown as Response,
    })
    const input = findData().querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    expect(input.disabled).toBe(true)

    answerHouseholds(Response.json([household]))

    await vi.waitFor(() => expect(input.disabled).toBe(false))
  })

  it('sits in Your data with Choose a zip, and shows the file’s name and Bring in only once a zip is chosen', async () => {
    await openAccount()
    const section = findData()
    const input = section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!

    expect(section.textContent).toContain('Bring in an archive')
    expect(section.querySelector('[data-bring-in-archive] label')!.textContent).toBe('Choose a zip')
    expect(input.accept).toContain('.zip')
    expect(section.querySelector('[data-bring-in-archive-start]')).toBeNull()
    await chooseZip(input)
    await flushPromises()
    expect(section.querySelector('[data-archive-chosen]')!.textContent).toBe('kung-food.zip')
    expect(section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.disabled).toBe(false)
    expect(section.querySelector('[data-archive-progress]')).toBeNull()
    expect(section.querySelector('[data-archive-summary]')).toBeNull()
  })

  it('is disabled with its reason when the browser reports no connection', async () => {
    setOnLine(false)
    await openAccount()
    const section = findData()

    expect(section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!.disabled).toBe(true)
    expect(section.textContent).toContain('Downloading and bringing in an archive need a connection.')
  })

  it('uploads the chosen zip and shows the summary of what was added, was already here and could not be read', async () => {
    let started = false
    const app = await openAccount({
      ...account,
      [`POST ${restoresPath}`]: () => {
        started = true
        return Response.json({ ...done, state: 'Queued', summary: null, recipesTotal: 0, recipesDone: 0 }, { status: 202 })
      },
      [`GET ${restoresPath}/restore-1`]: () => Response.json(done),
    })
    const section = findData()
    const input = section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    await chooseZip(input)
    await app.settle()

    section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.click()

    await vi.waitFor(() => expect(section.querySelector('[data-archive-summary]')).not.toBeNull())
    const summary = section.querySelector<HTMLElement>('[data-archive-summary]')!
    expect(started).toBe(true)
    expect(summary.textContent).toContain('2 recipes added')
    expect(summary.textContent).toContain('1 already here')
    expect(summary.textContent).toContain('Cookbooks made: Weeknights')
    expect(summary.textContent).toContain('recipes/broken-0001.jsonld')
  })

  it('finds a running restore again when the panel is closed and opened', async () => {
    const running = { ...done, state: 'Running', summary: null, recipesDone: 1 }
    const app = await openAccount({
      ...account,
      [`GET ${restoresPath}`]: () => Response.json([running]),
      [`GET ${restoresPath}/restore-1`]: () => Response.json(running),
    })
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-progress]')).not.toBeNull())

    await closePanel()
    await openPanel(app, 'data')

    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-progress]')).not.toBeNull())
  })

  it('shows the progress of a restore still running when the member comes back', async () => {
    await openAccount({
      ...account,
      [`GET ${restoresPath}`]: () => Response.json([{ ...done, state: 'Running', summary: null, recipesDone: 1 }]),
      [`GET ${restoresPath}/restore-1`]: () => Response.json({ ...done, state: 'Running', summary: null, recipesDone: 1 }),
    })
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-progress]')).not.toBeNull())

    expect(findPanel()!.querySelector('[data-archive-progress]')!.textContent).toContain('1 of 3 recipes looked at')
    expect(findPanel()!.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!.disabled).toBe(true)
  })

  it('says nothing was brought in when the archive was refused while it ran', async () => {
    await openAccount({
      ...account,
      [`GET ${restoresPath}`]: () =>
        Response.json([
          {
            ...done,
            state: 'Failed',
            summary: null,
            failure: { code: 'NotAKungFoodArchive', message: 'This zip is not a Kung Food archive.' },
          },
        ]),
    })
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-archive-summary]')).not.toBeNull())

    expect(findPanel()!.querySelector('[data-archive-summary]')!.textContent).toContain('Nothing was brought in')
    expect(findPanel()!.querySelector('[data-archive-summary]')!.textContent).toContain('not a Kung Food archive')
  })

  const holdUpload = async () => {
    let answer: (response: Response) => void = () => {}
    let posts = 0
    const app = await openAccount({
      ...account,
      [`POST ${restoresPath}`]: () => {
        posts++
        return new Promise<Response>((resolve) => (answer = resolve)) as unknown as Response
      },
    })
    const input = findData().querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    await chooseZip(input)
    await app.settle()
    findData().querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.click()
    await app.settle()
    return { app, answer: (response: Response) => answer(response), countPosts: () => posts }
  }

  it('keeps an upload running while the panel is closed, and takes no second one', async () => {
    const { app, countPosts } = await holdUpload()

    await closePanel()
    await openPanel(app, 'data')
    await app.settle()

    expect(findData().querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!.disabled).toBe(true)
    expect(countPosts()).toBe(1)
  })

  it('says the archive was refused when the panel was closed before the answer', async () => {
    const { answer } = await holdUpload()

    await closePanel()
    answer(makeProblemResponse(400, 'archive-invalid', 'That zip is too big.'))

    await expectToast('That zip is too big.')
  })


  const running = { ...done, state: 'Running', summary: null, recipesDone: 1 }

  it('shows the file’s name and that it is being sent when opened again during the upload', async () => {
    const { app } = await holdUpload()

    await closePanel()
    await openPanel(app, 'data')

    const section = findData().querySelector('[data-bring-in-archive-section]')!
    expect(section.textContent).toContain('kung-food.zip')
    expect(section.querySelector('[role="status"]')?.textContent).toBe('Sending…')
    expect(section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.disabled).toBe(true)
  })

  it('is not left stuck when the connection drops and returns during the upload', async () => {
    const { app, answer, countPosts } = await holdUpload()
    setOnLine(false)
    window.dispatchEvent(new Event('offline'))
    await app.settle()
    setOnLine(true)
    window.dispatchEvent(new Event('online'))
    await app.settle()

    answer(Response.json(running, { status: 202 }))

    await vi.waitFor(() => expect(findData().querySelector('[data-archive-progress]')).not.toBeNull())
    expect(findData().textContent).not.toContain('Sending…')
    expect(countPosts()).toBe(1)
  })

  it('looks for a restore again each time Your data is opened', async () => {
    let restores: object[] = []
    const app = await openAccount({
      ...account,
      [`GET ${restoresPath}`]: () => Response.json(restores),
      [`GET ${restoresPath}/restore-1`]: () => Response.json(running),
    })
    await app.settle()
    await closePanel()
    restores = [running]

    await openPanel(app, 'data')

    await vi.waitFor(() => expect(findData().querySelector('[data-archive-progress]')).not.toBeNull())
  })

})
