import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(soup),
  [`GET /api/households/${householdId}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
  [`GET /api/households/${householdId}/cookbooks`]: () => Response.json([]),
}
const unreachable = () => {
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

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  browser.restore()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('downloading a recipe', () => {
  it('is a quiet link at the foot of the recipe to the recipe export, saying what the file is', async () => {
    const app = await openRecipe()
    const section = app.root.querySelector<HTMLElement>('[data-recipe-download]')!
    const link = section.querySelector<HTMLAnchorElement>('a[data-download-recipe]')!

    expect(link.textContent).toContain('Download recipe')
    expect(link.getAttribute('href')).toBe(`/api/households/${householdId}/recipes/${soupId}/export`)
    expect(link.hasAttribute('download')).toBe(true)
    expect(section.textContent).toContain('A JSON-LD file that other recipe apps can read.')
    expect(section.parentElement!.lastElementChild).toBe(section)
    app.stop()
  })

  it('is disabled with its reason while the recipe is shown from the copy on the device', async () => {
    const app = await openRecipe(online)
    app.stop()
    const second = await openRecipe({
      'GET /api/auth/me': unreachable,
      'GET /api/households': unreachable,
      [recipePath]: unreachable,
    })
    const section = second.root.querySelector<HTMLElement>('[data-recipe-download]')!
    const control = section.querySelector<HTMLElement>('[data-download-recipe]')!

    expect(section.querySelector('a')).toBeNull()
    expect(control.hasAttribute('disabled')).toBe(true)
    expect(section.textContent).toContain('Downloading needs a connection.')
    second.stop()
  })

  it('is disabled with its reason when the browser reports no connection', async () => {
    setOnLine(false)
    const app = await openRecipe()
    const section = app.root.querySelector<HTMLElement>('[data-recipe-download]')!

    expect(section.querySelector('a')).toBeNull()
    expect(section.querySelector('[data-download-recipe]')!.hasAttribute('disabled')).toBe(true)
    expect(section.textContent).toContain('Downloading needs a connection.')
    app.stop()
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
    await vi.waitFor(() => expect(app.root.querySelector('[data-your-data] [data-download-everything]')).not.toBeNull())
    return app
  }

  it('is a section called Your data between Connect Claude and Sign out with a link to the archive', async () => {
    const app = await openAccount()
    await vi.waitFor(() => expect(app.root.querySelector('a[data-download-everything]')).not.toBeNull())
    const section = app.root.querySelector<HTMLElement>('[data-your-data]')!
    const link = section.querySelector<HTMLAnchorElement>('a[data-download-everything]')!
    const headings = [...app.root.querySelectorAll('main h2')].map((h) => h.textContent)

    expect(link.textContent).toContain('Download everything')
    expect(link.getAttribute('href')).toBe(`/api/households/${householdId}/export`)
    expect(link.hasAttribute('download')).toBe(true)
    expect(section.textContent).toContain('A zip of every recipe, saved version, photo and cookbook.')
    expect(headings.indexOf('Your data')).toBe(headings.indexOf('Connect Claude') + 1)
    expect(headings.indexOf('Sign out')).toBe(headings.indexOf('Your data') + 1)
    app.stop()
  })

  it('is disabled with its reason when the browser reports no connection', async () => {
    setOnLine(false)
    const app = await openAccount()
    const section = app.root.querySelector<HTMLElement>('[data-your-data]')!

    expect(section.querySelector('a')).toBeNull()
    expect(section.querySelector('[data-download-everything]')!.hasAttribute('disabled')).toBe(true)
    expect(section.textContent).toContain('Downloading needs a connection.')
    app.stop()
  })

  it('is disabled with its reason when the account page cannot reach the server', async () => {
    const app = await openAccount({ ...account, 'GET /api/auth/sign-in-methods': unreachable })
    await vi.waitFor(() => expect(app.root.querySelector('[data-your-data]')!.textContent).toContain('Downloading needs a connection.'))

    expect(app.root.querySelector('[data-your-data] a')).toBeNull()
    app.stop()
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
    await vi.waitFor(() => expect(app.root.querySelector('[data-your-data] [data-bring-in-archive]')).not.toBeNull())
    return app
  }

  it('sits in Your data with a file field and a button that waits for a chosen file', async () => {
    const app = await openAccount()
    const section = app.root.querySelector<HTMLElement>('[data-your-data]')!
    const input = section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    const start = section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!

    expect(section.textContent).toContain('Bring in an archive')
    expect(input.accept).toContain('.zip')
    expect(start.disabled).toBe(true)
    expect(section.querySelector('[data-archive-progress]')).toBeNull()
    expect(section.querySelector('[data-archive-summary]')).toBeNull()
    app.stop()
  })

  it('is disabled with its reason when the browser reports no connection', async () => {
    setOnLine(false)
    const app = await openAccount()
    const section = app.root.querySelector<HTMLElement>('[data-your-data]')!

    expect(section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!.disabled).toBe(true)
    expect(section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.disabled).toBe(true)
    expect(section.textContent).toContain('Bringing in an archive needs a connection.')
    app.stop()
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
    const section = app.root.querySelector<HTMLElement>('[data-your-data]')!
    const input = section.querySelector<HTMLInputElement>('[data-bring-in-archive] input[type=file]')!
    Object.defineProperty(input, 'files', { value: [new File([new Uint8Array(20)], 'kung-food.zip')], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    section.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.click()

    await vi.waitFor(() => expect(section.querySelector('[data-archive-summary]')).not.toBeNull())
    const summary = section.querySelector<HTMLElement>('[data-archive-summary]')!
    expect(started).toBe(true)
    expect(summary.textContent).toContain('2 recipes added')
    expect(summary.textContent).toContain('1 already here')
    expect(summary.textContent).toContain('Cookbooks made: Weeknights')
    expect(summary.textContent).toContain('recipes/broken-0001.jsonld')
    app.stop()
  })

  it('shows the progress of a restore still running when the member comes back', async () => {
    const app = await openAccount({
      ...account,
      [`GET ${restoresPath}`]: () => Response.json([{ ...done, state: 'Running', summary: null, recipesDone: 1 }]),
      [`GET ${restoresPath}/restore-1`]: () => Response.json({ ...done, state: 'Running', summary: null, recipesDone: 1 }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-archive-progress]')).not.toBeNull())

    expect(app.root.querySelector('[data-archive-progress]')!.textContent).toContain('1 of 3 recipes looked at')
    expect(app.root.querySelector<HTMLButtonElement>('[data-bring-in-archive-start]')!.disabled).toBe(true)
    app.stop()
  })

  it('says nothing was brought in when the archive was refused while it ran', async () => {
    const app = await openAccount({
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
    await vi.waitFor(() => expect(app.root.querySelector('[data-archive-summary]')).not.toBeNull())

    expect(app.root.querySelector('[data-archive-summary]')!.textContent).toContain('Nothing was brought in')
    expect(app.root.querySelector('[data-archive-summary]')!.textContent).toContain('not a Kung Food archive')
    app.stop()
  })
})
