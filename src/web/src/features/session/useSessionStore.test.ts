import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { api, listHouseholds } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { useSessionStore } from './useSessionStore'

const fetchStub = vi.fn<typeof fetch>()
let browser: ReturnType<typeof stubPasskeyBrowser>

function stubRoutes(...answers: Record<string, () => Response>[]) {
  const table = Object.assign({}, ...answers) as Record<string, () => Response>
  fetchStub.mockImplementation(async (input) => {
    const key = describeRequest(input as Request)
    const answer = table[key]
    if (!answer) throw new Error(`unexpected request ${key}`)
    return answer()
  })
}

const describeRequest = (request: Request) => `${request.method} ${new URL(request.url).pathname}`
const calls = () => fetchStub.mock.calls.map(([input]) => describeRequest(input as Request))

const me = (response: () => Response) => ({ 'GET /api/auth/me': response })
const ceremonies = {
  'POST /api/auth/register/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/register/finish': () => Response.json(cook),
  'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/sign-in/finish': () => Response.json(cook),
}

beforeEach(() => {
  localStorage.clear()
  setActivePinia(createPinia())
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
  browser = stubPasskeyBrowser()
})

afterEach(() => browser.restore())

describe('session store', () => {
  it('does not know who is signed in until it asks', () => {
    expect(useSessionStore().status).toBe('unknown')
  })

  it('learns who is signed in from the API', async () => {
    stubRoutes(me(() => Response.json(cook)))
    const session = useSessionStore()
    await session.load()
    expect(session.status).toBe('signedIn')
    expect(session.account).toEqual(cook)
  })

  describe('when a newer question or a sign-in replaces the one in flight', () => {
    const answerWhenToldOrAbort = () => {
      const questions: { answer: (response: Response) => void; aborted: () => boolean }[] = []
      const ask = (request: Request) =>
        new Promise<Response>((resolve, reject) => {
          questions.push({ answer: resolve, aborted: () => request.signal.aborted })
          request.signal.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError')))
        })
      fetchStub.mockImplementation(async (input) => {
        const request = input as Request
        if (describeRequest(request) === 'GET /api/auth/me') return ask(request)
        if (describeRequest(request) === 'POST /api/auth/sign-out') return new Response(null, { status: 204 })
        return (ceremonies as Record<string, () => Response>)[describeRequest(request)]!()
      })
      return questions
    }

    it('lets whoever waits for the first question wait for the newer answer', async () => {
      const questions = answerWhenToldOrAbort()
      const session = useSessionStore()
      let settled = false
      const first = session.load().then(() => (settled = true))
      await vi.waitFor(() => expect(questions).toHaveLength(1))
      void session.reload()
      await vi.waitFor(() => expect(questions).toHaveLength(2))
      await new Promise((resolve) => setTimeout(resolve))
      expect(settled).toBe(false)

      questions[1]!.answer(Response.json(cook))
      await first
      expect(session.status).toBe('signedIn')
    })

    it('stays signed out when a question sent before the sign-out finds the session late', async () => {
      const questions = answerWhenToldOrAbort()
      const session = useSessionStore()
      await session.signIn()
      const asked = session.reload()
      await vi.waitFor(() => expect(questions).toHaveLength(1))

      await session.signOut()
      questions[0]!.answer(Response.json(cook))
      await asked

      expect(session.status).toBe('signedOut')
    })

    it('keeps the account when a question sent before the sign-in would have timed out', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      try {
        answerWhenToldOrAbort()
        const session = useSessionStore()
        void session.load()
        await session.signIn()
        await vi.advanceTimersByTimeAsync(5000)

        expect(session.status).toBe('signedIn')
        expect(session.account).toEqual(cook)
      } finally {
        vi.useRealTimers()
      }
    })
  })

  it('learns that nobody is signed in from a 401', async () => {
    stubRoutes(me(() => makeProblemResponse(401, 'unauthorised', 'Sign in.')))
    const session = useSessionStore()
    await session.load()
    expect(session.status).toBe('signedOut')
    expect(session.account).toBeNull()
  })

  it('asks the API once when asked twice at the same time', async () => {
    stubRoutes(me(() => Response.json(cook)))
    const session = useSessionStore()
    await Promise.all([session.load(), session.load()])
    expect(calls()).toEqual(['GET /api/auth/me'])
  })

  it('cannot tell when the API is unreachable, and does not claim to', async () => {
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    const session = useSessionStore()
    await session.load()
    expect(session.status).toBe('unreachable')
    expect(session.account).toBeNull()
    expect(session.mayWorkOffline).toBe(false)
  })

  it('lets someone who was signed in on this device keep working while offline', async () => {
    stubRoutes(me(() => Response.json(cook)))
    await useSessionStore().load()

    setActivePinia(createPinia())
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    const reloaded = useSessionStore()
    await reloaded.load()
    expect(reloaded.status).toBe('unreachable')
    expect(reloaded.mayWorkOffline).toBe(true)
  })

  it('gives up waiting for an API that never answers', async () => {
    vi.useFakeTimers()
    try {
      fetchStub.mockImplementation(
        (input) =>
          new Promise((_, reject) => {
            ;(input as Request).signal.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError')))
          }),
      )
      const session = useSessionStore()
      const loaded = session.load()
      await vi.advanceTimersByTimeAsync(6000)
      await loaded
      expect(session.status).toBe('unreachable')
    } finally {
      vi.useRealTimers()
    }
  })

  it('treats a server error as unreachable, not as signed out', async () => {
    stubRoutes(me(() => makeProblemResponse(503, 'down', 'Unavailable.')))
    const session = useSessionStore()
    await session.load()
    expect(session.status).toBe('unreachable')
  })

  describe('register', () => {
    it('creates the passkey and signs the new account in', async () => {
      stubRoutes(ceremonies)
      const session = useSessionStore()
      const failure = await session.register('cook@example.com', 'Cook')
      expect(failure).toBeNull()
      expect(session.status).toBe('signedIn')
      expect(session.account).toEqual(cook)
      expect(calls()).toEqual(['POST /api/auth/register/begin', 'POST /api/auth/register/finish'])
      expect(browser.create).toHaveBeenCalledOnce()
    })

    it('sends what the person typed, and the passkey the browser made', async () => {
      stubRoutes(ceremonies)
      await useSessionStore().register('cook@example.com', 'Cook')
      const [begin, finish] = fetchStub.mock.calls.map(([input]) => input as Request)
      expect(await begin!.clone().json()).toEqual({ email: 'cook@example.com', displayName: 'Cook' })
      expect(await finish!.clone().json()).toEqual({ id: 'new-passkey', type: 'public-key', clientExtensionResults: {} })
    })

    it('points at the email field when the email is taken', async () => {
      stubRoutes(ceremonies, {
        'POST /api/auth/register/begin': () => makeProblemResponse(409, 'email-taken', 'An account already uses that email.'),
      })
      const session = useSessionStore()
      const failure = await session.register('cook@example.com', 'Cook')
      expect(failure).toEqual({ field: 'email', message: 'An account already uses that email.' })
      expect(session.status).toBe('unknown')
      expect(browser.create).not.toHaveBeenCalled()
    })

    it('points at the name field when the name is not usable', async () => {
      stubRoutes(ceremonies, {
        'POST /api/auth/register/begin': () =>
          makeProblemResponse(400, 'display-name-too-long', 'A display name can be at most 100 characters.'),
      })
      const failure = await useSessionStore().register('cook@example.com', 'x'.repeat(101))
      expect(failure).toMatchObject({ field: 'displayName' })
    })

    it('says the passkey was rejected, with the API detail, and stays signed out', async () => {
      stubRoutes(ceremonies, {
        'POST /api/auth/register/finish': () =>
          makeProblemResponse(400, 'passkey-rejected', 'That passkey could not be verified. Try again.'),
      })
      const session = useSessionStore()
      const failure = await session.register('cook@example.com', 'Cook')
      expect(failure).toEqual({ message: 'That passkey could not be verified. Try again.' })
      expect(session.status).toBe('unknown')
    })

    it('says so when the person closes the passkey prompt, and sends nothing more', async () => {
      stubRoutes(ceremonies)
      browser.create.mockRejectedValue(new DOMException('dismissed', 'NotAllowedError'))
      const failure = await useSessionStore().register('cook@example.com', 'Cook')
      expect(failure?.message).toMatch(/closed or timed out/)
      expect(calls()).toEqual(['POST /api/auth/register/begin'])
    })

    it('says so when the browser has no passkey support', async () => {
      browser.restore()
      stubRoutes(ceremonies)
      const failure = await useSessionStore().register('cook@example.com', 'Cook')
      expect(failure?.message).toMatch(/cannot use passkeys/)
    })

    it('says the API cannot be reached, without raw error text', async () => {
      fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
      const failure = await useSessionStore().register('cook@example.com', 'Cook')
      expect(failure?.message).toMatch(/reach Kung Food/)
      expect(failure?.message).not.toMatch(/Failed to fetch/)
    })
  })

  describe('signIn', () => {
    it('uses a passkey and signs the account in', async () => {
      stubRoutes(ceremonies)
      const session = useSessionStore()
      expect(await session.signIn()).toBeNull()
      expect(session.status).toBe('signedIn')
      expect(session.account).toEqual(cook)
      expect(calls()).toEqual(['POST /api/auth/sign-in/begin', 'POST /api/auth/sign-in/finish'])
    })

    it('shows the API detail when the passkey is refused', async () => {
      stubRoutes(ceremonies, {
        'POST /api/auth/sign-in/finish': () => makeProblemResponse(401, 'sign-in-failed', 'That passkey did not sign you in.'),
      })
      const session = useSessionStore()
      expect(await session.signIn()).toEqual({ message: 'That passkey did not sign you in.' })
      expect(session.status).toBe('unknown')
    })

    it('says so when the person closes the passkey prompt', async () => {
      stubRoutes(ceremonies)
      browser.get.mockRejectedValue(new DOMException('dismissed', 'NotAllowedError'))
      expect((await useSessionStore().signIn())?.message).toMatch(/closed or timed out/)
    })
  })

  describe('signOut', () => {
    async function buildSignedInRoutes() {
      stubRoutes(ceremonies, { 'POST /api/auth/sign-out': () => new Response(null, { status: 204 }) })
      const session = useSessionStore()
      await session.signIn()
      return session
    }

    it('ends the session and forgets the account', async () => {
      const session = await buildSignedInRoutes()
      expect(await session.signOut()).toBeNull()
      expect(session.status).toBe('signedOut')
      expect(session.account).toBeNull()
      expect(session.mayWorkOffline).toBe(false)
    })

    it('stays signed in, and says so, when the API cannot be reached', async () => {
      const session = await buildSignedInRoutes()
      fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
      expect((await session.signOut())?.message).toMatch(/reach Kung Food/)
      expect(session.status).toBe('signedIn')
    })
  })

  describe('with a password', () => {
    it('registers with a password, without a passkey prompt, and signs the account in', async () => {
      stubRoutes({ 'POST /api/auth/register/password': () => Response.json(cook) })
      const session = useSessionStore()
      expect(await session.registerWithPassword('cook@example.com', 'Cook', 'correct horse battery')).toBeNull()
      expect(session.status).toBe('signedIn')
      expect(session.account).toEqual(cook)
      expect(browser.create).not.toHaveBeenCalled()
    })

    it('ties a refused length to the password and a taken email to the email', async () => {
      const session = useSessionStore()
      stubRoutes({ 'POST /api/auth/register/password': () => makeProblemResponse(400, 'password-invalid', 'A password has 12 to 128 characters.') })
      expect(await session.registerWithPassword('cook@example.com', 'Cook', 'short')).toEqual({
        field: 'password',
        message: 'A password has 12 to 128 characters.',
      })
      stubRoutes({ 'POST /api/auth/register/password': () => makeProblemResponse(409, 'email-taken', 'An account already uses that email.') })
      expect(await session.registerWithPassword('cook@example.com', 'Cook', 'correct horse battery')).toMatchObject({ field: 'email' })
      expect(session.status).toBe('unknown')
    })

    it('signs in with an email and password and stays signed out on a refusal', async () => {
      const session = useSessionStore()
      stubRoutes({ 'POST /api/auth/sign-in/password': () => makeProblemResponse(401, 'sign-in-failed', 'That email and password did not sign you in.') })
      expect(await session.signInWithPassword('cook@example.com', 'wrong password!')).not.toBeNull()
      expect(session.status).toBe('unknown')
      stubRoutes({ 'POST /api/auth/sign-in/password': () => Response.json(cook) })
      expect(await session.signInWithPassword('cook@example.com', 'correct horse battery')).toBeNull()
      expect(session.status).toBe('signedIn')
    })

    it('says the API cannot be reached, without raw error text', async () => {
      fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
      expect((await useSessionStore().signInWithPassword('cook@example.com', 'x'))?.message).toMatch(/reach Kung Food/)
    })
  })

  it('becomes signed out when the API later answers 401 to a signed-in person', async () => {
    stubRoutes(ceremonies, { 'GET /api/households': () => makeProblemResponse(401, 'unauthorised', 'Sign in.') })
    const session = useSessionStore()
    await session.signIn()
    await listHouseholds().catch(() => {})
    expect(session.status).toBe('signedOut')
    expect(session.account).toBeNull()
    expect(session.mayWorkOffline).toBe(false)
  })

  describe('what the device keeps', () => {
    const readKept = () => JSON.parse(localStorage.getItem('kf-last-sign-in') ?? 'null')
    const keep = (accountId: string, name: string, way = 'passkey') =>
      localStorage.setItem('kf-last-sign-in', JSON.stringify({ accountId, name, way }))
    const other = '99999999-0000-4000-8000-000000000009'

    it.each([
      ['passkey', (session: ReturnType<typeof useSessionStore>) => session.signIn()],
      ['passkey', (session: ReturnType<typeof useSessionStore>) => session.register('cook@example.com', 'Cook')],
      ['password', (session: ReturnType<typeof useSessionStore>) => session.signInWithPassword('cook@example.com', 'correct horse battery')],
      ['password', (session: ReturnType<typeof useSessionStore>) => session.registerWithPassword('cook@example.com', 'Cook', 'correct horse battery')],
    ])('keeps the account, the name and the way, %s, and never the email', async (way, enter) => {
      stubRoutes(ceremonies, {
        'POST /api/auth/sign-in/password': () => Response.json(cook),
        'POST /api/auth/register/password': () => Response.json(cook),
      })
      await enter(useSessionStore())

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cook', way })
    })

    it('replaces another person’s name and way when someone signs in', async () => {
      keep(other, 'Robin', 'password')
      stubRoutes(ceremonies)
      await useSessionStore().signIn()

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cook', way: 'passkey' })
    })

    it('takes the account’s name anew when the same account is found signed in', async () => {
      keep(cook.id, 'Old name', 'password')
      stubRoutes(me(() => Response.json(cook)))
      await useSessionStore().load()

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cook', way: 'password' })
    })

    it('forgets what is kept when another account is found signed in', async () => {
      keep(other, 'Robin')
      stubRoutes(me(() => Response.json(cook)))
      await useSessionStore().load()

      expect(readKept()).toBeNull()
    })

    it('keeps nothing when nothing was kept and an account is found signed in', async () => {
      stubRoutes(me(() => Response.json(cook)))
      await useSessionStore().load()

      expect(readKept()).toBeNull()
    })

    it('keeps the name and the way after signing out, with the account’s name of then', async () => {
      stubRoutes(ceremonies, {
        'POST /api/auth/sign-out': () => new Response(null, { status: 204 }),
        'GET /api/auth/me': () => Response.json({ ...cook, displayName: 'Cookie' }),
      })
      const session = useSessionStore()
      await session.signIn()
      await session.load()
      await session.signOut()

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cookie', way: 'passkey' })
    })
  })
})
