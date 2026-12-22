import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { api, listHouseholds } from '@/api'
import { routes } from '@/router'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { installSessionGuard } from './sessionGuard'
import { useSessionStore } from './useSessionStore'

const fetchStub = vi.fn<typeof fetch>()
let browser: ReturnType<typeof stubPasskeyBrowser>
let signedInOnServer: boolean

beforeEach(() => {
  localStorage.clear()
  signedInOnServer = false
  setActivePinia(createPinia())
  fetchStub.mockReset()
  fetchStub.mockImplementation(async (input) => {
    const { method, url } = input as Request
    const path = new URL(url).pathname
    if (path === '/api/auth/me') return signedInOnServer ? Response.json(cook) : makeProblemResponse(401, 'unauthorised', 'Sign in.')
    if (path.endsWith('/finish')) return Response.json(cook)
    if (path.endsWith('/begin')) return Response.json({ challenge: 'BAUG' })
    if (path === '/api/auth/sign-out') return new Response(null, { status: 204 })
    if (method === 'GET' && path === '/api/households') return makeProblemResponse(401, 'unauthorised', 'Sign in.')
    throw new Error(`unexpected request ${method} ${path}`)
  })
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
  browser = stubPasskeyBrowser()
})

const stops: (() => void)[] = []

afterEach(() => {
  browser.restore()
  stops.splice(0).forEach((stop) => stop())
})

function createAppRouter() {
  const router = createRouter({ history: createMemoryHistory(), routes })
  stops.push(installSessionGuard(router))
  return router
}

const where = (router: ReturnType<typeof createAppRouter>) => router.currentRoute.value

describe('session guard', () => {
  it('sends a signed-out visitor from a protected route to sign-in, remembering where they were going', async () => {
    const router = createAppRouter()
    await router.push('/recipes/layout-preview?scale=2')
    expect(where(router).name).toBe('sign-in')
    expect(where(router).query.redirect).toBe('/recipes/layout-preview?scale=2')
  })

  it('lets a visitor open the sign-in and register pages', async () => {
    const router = createAppRouter()
    await router.push('/register')
    expect(where(router).name).toBe('register')
    await router.push('/sign-in')
    expect(where(router).name).toBe('sign-in')
  })

  it('lets a signed-in person through, and does not ask the API again for every page', async () => {
    signedInOnServer = true
    const router = createAppRouter()
    await router.push('/pantry')
    await router.push('/plan')
    expect(where(router).name).toBe('plan')
    expect(fetchStub).toHaveBeenCalledTimes(1)
  })

  it('does not strand someone who is already signed in on the sign-in page', async () => {
    signedInOnServer = true
    const router = createAppRouter()
    await router.push('/sign-in?redirect=/pantry')
    expect(where(router).fullPath).toBe('/pantry')
    await router.push('/register')
    expect(where(router).fullPath).toBe('/recipes')
  })

  it.each(['//evil.example', 'https://evil.example/x', '/\\evil.example', '/sign-in'])(
    'ignores a return address that leaves the app or loops: %s',
    async (target) => {
      signedInOnServer = true
      const router = createAppRouter()
      await router.push({ name: 'sign-in', query: { redirect: target } })
      expect(where(router).fullPath).toBe('/recipes')
    },
  )

  it('closes protected routes after sign-out and sends the person to a clean sign-in', async () => {
    const router = createAppRouter()
    const session = useSessionStore()
    await session.signIn()
    await router.push('/pantry')
    expect(where(router).name).toBe('pantry')

    await session.signOut()
    await flushPromises()
    expect(where(router).name).toBe('sign-in')
    expect(where(router).query.redirect).toBeUndefined()

    await router.push('/recipes')
    expect(where(router).name).toBe('sign-in')
    expect(where(router).query.redirect).toBe('/recipes')
  })

  it('sends a signed-in person to sign-in, returning here afterwards, when the API later says 401', async () => {
    const router = createAppRouter()
    await useSessionStore().signIn()
    await router.push('/pantry')

    await listHouseholds().catch(() => {})
    await flushPromises()
    expect(where(router).name).toBe('sign-in')
    expect(where(router).query.redirect).toBe('/pantry')
  })

  it('does not trap anyone offline on a spinner: with no way to tell, a stranger is sent to sign-in', async () => {
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    const router = createAppRouter()
    await router.push('/pantry')
    expect(where(router).name).toBe('sign-in')
    expect(where(router).query.redirect).toBe('/pantry')
  })

  it('lets someone who was signed in on this device keep using the app offline', async () => {
    localStorage.setItem('kf-signed-in', '1')
    setActivePinia(createPinia())
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    const router = createAppRouter()
    await router.push('/pantry')
    expect(where(router).name).toBe('pantry')
  })

  it('checks again when the connection returns, and sends a signed-out visitor to sign-in', async () => {
    localStorage.setItem('kf-signed-in', '1')
    setActivePinia(createPinia())
    fetchStub.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    const router = createAppRouter()
    await router.push('/pantry')
    expect(where(router).name).toBe('pantry')

    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(where(router).name).toBe('sign-in'))
    expect(where(router).query.redirect).toBe('/pantry')
  })
})
