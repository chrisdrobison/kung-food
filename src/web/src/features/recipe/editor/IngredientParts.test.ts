import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipe = `/api/households/${householdId}/recipes/${soupId}`
const mounted: { stop: () => void; unmount: () => void }[] = []

async function openSoup(extra: Record<string, () => Response> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}/edit`, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${recipe}`]: () => Response.json(soup),
    ...extra,
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('form')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof openSoup>>
const lineMenu = (app: App, line: number) => findMenuButton(app.root, `More for Ingredient ${line} of ingredient group 1`)!
const partsOf = (app: App) => app.root.querySelectorAll('[data-parts]')
const menuNames = () => [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.unmount()
  })
  vi.restoreAllMocks()
})

describe('an ingredient line in the editor', () => {
  it('is one line, with its parts hidden until they are asked for', async () => {
    const app = await openSoup()

    expect(partsOf(app)).toHaveLength(0)
    expect(app.root.querySelector('input[name$=".quantity"]')).toBeNull()
    await openMenu(lineMenu(app, 1))
    expect(menuNames()).toEqual(['Show the parts', 'Link a recipe', 'Remove'])
  })

  it('shows the parts of one line only, and hides them again', async () => {
    const app = await openSoup()

    await chooseFromMenu(lineMenu(app, 1), 'Show the parts')
    expect(partsOf(app)).toHaveLength(1)
    expect((app.root.querySelector('input[name$=".food"]') as HTMLInputElement).value).toBe('flour')

    await openMenu(lineMenu(app, 1))
    expect(menuNames()).toEqual(['Hide the parts', 'Link a recipe', 'Remove'])
    findEntryNamed('Hide the parts')!.click()
    await vi.waitFor(() => expect(partsOf(app)).toHaveLength(0))
  })

  it('says Saved as typed for a line that could not be read, and offers no parts', async () => {
    const app = await openSoup()

    expect(app.root.querySelectorAll('[data-saved-as-typed]')).toHaveLength(1)
    await openMenu(lineMenu(app, 5))
    expect(menuNames()).toEqual(['Link a recipe', 'Remove'])
  })

  it('opens the parts and focuses the field when the server refuses a part', async () => {
    const app = await openSoup({
      [`PUT ${recipe}`]: () =>
        Response.json(
          {
            type: 'urn:kungfood:problem:recipe-invalid',
            title: 'recipe-invalid',
            status: 400,
            detail: 'The unit needs a quantity.',
            field: 'ingredientGroups[0].lines[1].unit',
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
    })
    expect(partsOf(app)).toHaveLength(0)

    app.button('Save recipe').click()

    await vi.waitFor(() => expect(partsOf(app)).toHaveLength(1))
    const unit = app.root.querySelector<HTMLSelectElement>('select[name="ingredientGroups[0].lines[1].unit"]')!
    await vi.waitFor(() => expect(document.activeElement).toBe(unit))
    expect(unit.getAttribute('aria-invalid')).toBe('true')
  })
})

describe('the editor bar', () => {
  it('holds the title, Cancel and the one Save recipe button that submits the form', async () => {
    const app = await openSoup()

    const bar = app.root.querySelector<HTMLElement>('[data-editor-bar]')!
    expect(bar.className).toContain('sticky')
    expect(bar.className).toContain('bg-ground')
    expect(bar.closest('form')).not.toBeNull()
    expect(bar.querySelector('h1')!.textContent).toBe('Edit recipe')
    expect([...bar.querySelectorAll('button, a')].map((e) => e.getAttribute('aria-label') ?? e.textContent?.trim())).toEqual(['Cancel', 'Save recipe'])
    expect(bar.querySelector<HTMLButtonElement>('button[type="submit"]')).not.toBeNull()
  })

  it('has no ancestor that clips or scrolls, so it can stay in view', async () => {
    const app = await openSoup()

    for (let el = app.root.querySelector<HTMLElement>('[data-editor-bar]')!.parentElement; el && el !== document.body; el = el.parentElement) {
      expect(el.className, el.tagName).not.toMatch(/overflow-(hidden|auto|scroll|clip)/)
    }
  })

  it('tells how to link an ingredient in a popover beside Steps, not in the page', async () => {
    const app = await openSoup()

    expect(app.root.textContent).not.toContain('Type @ to link an ingredient')
    app.root.querySelector<HTMLElement>('button[aria-label="About linking ingredients"]')!.click()
    await vi.waitFor(() => expect(document.body.textContent).toContain('Type @ to link an ingredient'))
  })
})
