import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const apps: { unmount(): void }[] = []
let saved: unknown[]

const open = async (extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) => {
  const app = await mountRoutedApp(
    '/admin/settings',
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 1.5, storageQuotaMb: 1024, modelCeilingUsd: null }),
      'PUT /api/admin/settings': async (request) => {
        saved.push(await request.json())
        return new Response(null, { status: 204 })
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  saved = []
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Settings page', () => {
  it('has a section for the budget, the storage quota and the model ceiling, each with its one sentence and one Save', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Settings')
    expect([...app.root.querySelectorAll('h2')].map(readText)).toEqual(['Model budget per household', 'Storage quota per household', 'Model ceiling for the server'])
    expect(readText(app.root)).toContain('What each household may spend on AI a month, unless it has its own budget.')
    expect(readText(app.root)).toContain('What each household may store, unless it has its own quota.')
    expect(readText(app.root)).toContain('The most every household together may spend on AI a month.')
    expect(app.input('Monthly budget').value).toBe('1.50')
    expect(app.input('Monthly ceiling').value).toBe('')
    expect(app.input('Storage quota').value).toBe('1024')
    expect(app.root.querySelectorAll('button[type="submit"]')).toHaveLength(1)
    expect(app.button('Save')).toBeDefined()
  })

  it('explains in an info popover where the value starts and that a saved one wins', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe('Keeps one household from running up your AI bill. At the budget its AI features stop until the 1st (UTC); everything else keeps working. The value saved here replaces Models:MonthlyCapUsd from the server configuration.'),
    )
  })

  it('explains in an info popover which setting a saved storage quota replaces', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[aria-label="About the storage quota"]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        "Keeps one household from filling the server's storage. Photos, imported files and uploaded archives count. At the quota new photo, file and archive uploads are refused; other imports still work and nothing stored is removed. The value saved here replaces Storage:HouseholdQuotaMb from the server configuration.",
      ),
    )
  })

  it('explains in an info popover what the ceiling does and that empty means none', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[aria-label="About the model ceiling"]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe("Limits your total AI bill, however many households there are. At the ceiling AI features stop for everyone until the 1st (UTC). Leave it empty for no ceiling."),
    )
  })

  it('saves the ceiling typed, and null when the field is emptied', async () => {
    const app = await open({ 'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 1.5, storageQuotaMb: 1024, modelCeilingUsd: 20 }) })
    expect(app.input('Monthly ceiling').value).toBe('20.00')

    app.type(app.input('Monthly ceiling'), '25')
    app.button('Save').click()
    await app.settle()
    app.type(app.input('Monthly ceiling'), '')
    app.button('Save').click()
    await app.settle()

    expect(saved).toEqual([
      { modelBudgetUsd: 1.5, storageQuotaMb: 1024, modelCeilingUsd: 25 },
      { modelBudgetUsd: 1.5, storageQuotaMb: 1024, modelCeilingUsd: null },
    ])
  })

  it('cannot save a ceiling that is not an amount', async () => {
    const app = await open()

    app.type(app.input('Monthly ceiling'), 'lots')
    await app.settle()

    expect(app.button('Save').disabled).toBe(true)
  })

  it('saves both amounts typed with the one button and says so in a toast', async () => {
    const app = await open()

    app.type(app.input('Monthly budget'), '2')
    app.type(app.input('Storage quota'), '2048')
    app.button('Save').click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 2, storageQuotaMb: 2048, modelCeilingUsd: null }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Saved.'))
  })

  it('turns the quota field off with No limit and saves null', async () => {
    const app = await open()

    app.root.querySelector<HTMLElement>('[role="checkbox"], input[type="checkbox"]')!.click()
    await app.settle()
    expect(app.input('Storage quota').disabled).toBe(true)
    app.button('Save').click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 1.5, storageQuotaMb: null, modelCeilingUsd: null }])
  })

  it('opens with No limit ticked and the field off when the server has no limit', async () => {
    const app = await open({ 'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 1.5, storageQuotaMb: null, modelCeilingUsd: null }) })

    expect(app.input('Storage quota').disabled).toBe(true)
    expect(app.input('Storage quota').value).toBe('')
  })

  it('cannot save a quota that is not whole megabytes from 1 to 1,048,576', async () => {
    const app = await open()

    for (const bad of ['', '0', '1.5', '1048577']) {
      app.type(app.input('Storage quota'), bad)
      await app.settle()
      expect(app.button('Save').disabled).toBe(true)
    }
    expect(saved).toEqual([])
  })

  it('shows the server’s refusal and no toast', async () => {
    const app = await open({ 'PUT /api/admin/settings': () => makeProblemResponse(400, 'budget-invalid', 'A budget is from $0 to $10,000, in whole cents.') })

    app.type(app.input('Monthly budget'), '-1')
    app.button('Save').click()
    await app.settle()

    await expectToast('A budget is from $0 to $10,000, in whole cents.')
    expect(document.body.textContent).not.toContain('Saved.')
  })

  it('says so when the settings cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/settings': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    expect(app.root.textContent).toContain('Could not load the settings.')
    expect(app.root.querySelector('input')).toBeNull()
  })
})
