import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { clearToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const apps: { unmount(): void }[] = []
let saved: unknown[]

const open = async (extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) => {
  const app = await mountRoutedApp(
    '/admin/settings',
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 1.5 }),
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

const text = (el: Element | null | undefined) => el?.textContent?.replace(/\s+/g, ' ').trim()

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  saved = []
  clearToasts()
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Settings page', () => {
  it('has one section with its one sentence, the budget it has in a dollar field and a Save button', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Settings')
    expect(text(app.root.querySelector('h2'))).toBe('Model budget per household')
    expect(text(app.root)).toContain('What each household may spend on AI a month, unless it has its own budget.')
    expect(app.input('Monthly budget').value).toBe('1.50')
    expect(app.button('Save')).toBeDefined()
    expect(app.root.querySelectorAll('h2')).toHaveLength(1)
  })

  it('explains in an info popover where the value starts and that a saved one wins', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(text(document.body.querySelector('[data-info-content]'))).toBe('Starts from Models:MonthlyCapUsd. Once saved, this value wins, with no restart.'),
    )
  })

  it('saves the amount typed and says so in a toast', async () => {
    const app = await open()

    app.type(app.input('Monthly budget'), '2')
    app.button('Save').click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 2 }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Saved.'))
  })

  it('shows the server’s refusal and no toast', async () => {
    const app = await open({ 'PUT /api/admin/settings': () => problem(400, 'budget-invalid', 'A budget is from $0 to $10,000, in whole cents.') })

    app.type(app.input('Monthly budget'), '-1')
    app.button('Save').click()
    await app.settle()

    expect(app.root.querySelector('[role="alert"]')?.textContent).toContain('A budget is from $0 to $10,000, in whole cents.')
    expect(document.body.textContent).not.toContain('Saved.')
  })

  it('says so when the settings cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/settings': () => problem(500, 'server-error', 'Something went wrong.') })

    expect(app.root.textContent).toContain('Could not load the settings.')
    expect(app.root.querySelector('input')).toBeNull()
  })
})
