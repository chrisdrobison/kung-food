import 'fake-indexeddb/auto'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'

const signedIn = { 'GET /api/auth/me': () => Response.json(cook) }
const withHousehold = { ...signedIn, 'GET /api/households': () => Response.json([{ ...household, name: 'Sam’s household' }]) }

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

describe('welcome page', () => {
  it('greets the person by name and says their household is ready', async () => {
    const app = await mountRoutedApp('/welcome', withHousehold)

    expect(app.root.querySelector('h1')?.textContent).toBe('Welcome, Cook')
    await vi.waitFor(() => expect(app.root.textContent).toContain('Sam’s household is ready.'))
    app.stop()
  })

  it('leaves the household line out when it cannot be read', async () => {
    const app = await mountRoutedApp('/welcome', signedIn)
    await app.settle()

    expect(app.root.textContent).not.toContain('is ready.')
    expect(app.button('Add your first recipe')).toBeDefined()
    app.stop()
  })

  it.each([
    ['Add your first recipe', '/recipes'],
    ['Look around', '/'],
  ])('goes from "%s" to %s, in place of itself in the history', async (label, path) => {
    const app = await mountRoutedApp('/about', withHousehold)
    await app.router.push('/welcome')
    await app.settle()

    app.button(label).click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe(path))
    app.router.back()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/about'))
    app.stop()
  })

  it('needs a session, and is never where sign in returns to', async () => {
    const app = await mountRoutedApp('/welcome')
    expect(app.where().name).toBe('sign-in')
    app.stop()

    const back = await mountRoutedApp('/sign-in?redirect=/welcome', signedIn)
    expect(back.where().fullPath).toBe('/')
    back.stop()
  })
})
