import 'fake-indexeddb/auto'
import { enableAutoUnmount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import { useSessionStore } from '@/features/session/useSessionStore'
import { expectToast, readToasts } from '@/test/toasts'

// A page left mounted would go on listening to the window, and ask through the next test's API.
enableAutoUnmount(afterEach)

let browser: ReturnType<typeof stubPasskeyBrowser>

const ceremony = {
  'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/sign-in/finish': () => Response.json(cook),
}

type App = Awaited<ReturnType<typeof mountRoutedApp>>

const findHeading = (app: App) => app.root.querySelector('h1')!
const findLink = (app: App, label: string) => [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes(label))
const findButton = (app: App, label: string) => app.button(label) as HTMLButtonElement | undefined
const readControls = (app: App) => [...app.root.querySelectorAll('a, button')].map((control) => control.textContent?.trim())
const isFilled = (control: Element) => !control.className.includes('ring-edge')
const readKept = () => JSON.parse(localStorage.getItem('kf-last-sign-in') ?? 'null')
const keep = (way: string, name = 'Sam') =>
  localStorage.setItem('kf-last-sign-in', JSON.stringify({ accountId: cook.id, name, way }))
const offering = (google: boolean, passwordReset = false) => ({
  'GET /api/auth/providers': () => Response.json({ google, passwordReset }),
})
const offline = () => {
  throw new TypeError('Failed to fetch')
}

beforeEach(() => {
  localStorage.clear()
  sessionStorage.clear()
  pendingInvitation.forget()
  pendingSignUpInvite.forget()
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  browser.restore()
  vi.restoreAllMocks()
})

describe('sign-in page', () => {
  it('signs the visitor in with a passkey and returns them to where they were going', async () => {
    const app = await mountRoutedApp('/pantry', ceremony)
    expect(app.where().name).toBe('sign-in')
    expect(app.root.querySelector('h1')?.textContent).toBe('Sign in')

    app.button('Sign in with a passkey').click()
    await app.settle()

    expect(browser.get).toHaveBeenCalledOnce()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
    app.stop()
  })

  it('goes to the start page when nobody was going anywhere', async () => {
    const app = await mountRoutedApp('/sign-in', ceremony)
    app.button('Sign in with a passkey').click()
    await app.settle()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    app.stop()
  })

  it('shows the API detail when the passkey is rejected, in a toast', async () => {
    const app = await mountRoutedApp('/pantry', {
      ...ceremony,
      'POST /api/auth/sign-in/finish': () => makeProblemResponse(401, 'sign-in-failed', 'That passkey did not sign you in.'),
    })
    app.button('Sign in with a passkey').click()
    await app.settle()

    await expectToast('That passkey did not sign you in.')
    expect(app.where().name).toBe('sign-in')
    app.stop()
  })

  it('says so, in words, when the prompt is cancelled, and lets the visitor try again', async () => {
    const app = await mountRoutedApp('/sign-in', ceremony)
    browser.get.mockRejectedValueOnce(new DOMException('dismissed', 'NotAllowedError'))
    app.button('Sign in with a passkey').click()
    await app.settle()
    await expectToast(/closed or timed out/)
    expect(app.root.textContent).not.toContain('NotAllowedError')

    app.button('Sign in with a passkey').click()
    await app.settle()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    app.stop()
  })

  it('offers the passkey as the one filled button, then Google and a password, then creating an account', async () => {
    const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(true) })

    const passkey = app.button('Sign in with a passkey')
    const google = findLink(app, 'Continue with Google')!
    const password = app.button('Use a password')
    expect(isFilled(passkey)).toBe(true)
    expect(isFilled(google)).toBe(false)
    expect(isFilled(password)).toBe(false)
    expect(passkey.compareDocumentPosition(google) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(google.compareDocumentPosition(password) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(app.root.textContent).toContain('Your face, fingerprint or screen lock.')
    expect(app.root.querySelector('input')).toBeNull()
    expect(app.root.textContent).not.toContain('or continue')
    app.stop()
  })

  it('shows the passkey button at once and adds the other controls together when the server has answered', async () => {
    let answer!: (response: Response) => void
    const app = await mountRoutedApp('/sign-in', {
      ...ceremony,
      'GET /api/auth/providers': () => new Promise<Response>((resolve) => (answer = resolve)),
    })
    const passkey = app.button('Sign in with a passkey')
    expect(readControls(app)).toEqual(['Sign in with a passkey'])

    answer(Response.json({ google: true }))
    await vi.waitFor(() =>
      expect(readControls(app)).toEqual(['Sign in with a passkey', 'Continue with Google', 'Use a password', 'Create an account']),
    )
    expect(app.button('Sign in with a passkey')).toBe(passkey)
    app.stop()
  })

  describe('in a browser with no passkeys', () => {
    beforeEach(() => browser.restore())

    it('says why under the other ways and fills Google', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(true) })

      expect(findButton(app, 'Sign in with a passkey')).toBeUndefined()
      const google = findLink(app, 'Continue with Google')!
      const password = app.button('Use a password')
      expect(isFilled(google)).toBe(true)
      expect(isFilled(password)).toBe(false)
      const reason = [...app.root.querySelectorAll('p')].find((p) => p.textContent?.includes('This browser cannot use passkeys.'))!
      expect(password.compareDocumentPosition(reason) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
      app.stop()
    })

    it('fills the password button when Google is not offered', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(false) })

      expect(isFilled(app.button('Use a password'))).toBe(true)
      app.stop()
    })
  })

  describe('use a password', () => {
    it('shows the form with the email focused, keeps the return path, and Back returns to the ways', async () => {
      const app = await mountRoutedApp('/pantry', { ...ceremony, ...offering(true) })

      app.button('Use a password').click()
      await vi.waitFor(() => expect(app.where().query).toEqual({ redirect: '/pantry', way: 'password' }))
      await app.settle()
      await vi.waitFor(() => expect(document.activeElement).toBe(app.input('Email')))
      expect(findButton(app, 'Sign in with a passkey')).toBeUndefined()

      app.router.back()
      await vi.waitFor(() => expect(findButton(app, 'Sign in with a passkey')).toBeDefined())
      expect(app.where().query).toEqual({ redirect: '/pantry' })
      await vi.waitFor(() => expect(document.activeElement).toBe(findHeading(app)))
      app.stop()
    })

    it('offers every way again from "Sign in another way", keeping where the visitor was going', async () => {
      const app = await mountRoutedApp('/sign-in?redirect=/pantry&way=password', ceremony)

      expect(findLink(app, 'Sign in another way')?.getAttribute('href')).toBe('/sign-in?redirect=/pantry&way=any')
      findLink(app, 'Sign in another way')!.click()
      await vi.waitFor(() => expect(findButton(app, 'Sign in with a passkey')).toBeDefined())
      app.stop()
    })

    it('shows the ways for a way it does not know', async () => {
      const app = await mountRoutedApp('/sign-in?way=magic', ceremony)

      expect(findButton(app, 'Sign in with a passkey')).toBeDefined()
      app.stop()
    })
  })

  describe('offline', () => {
    it('says signing in needs a connection and switches the ways off, without a spinner', async () => {
      keep('google')
      const app = await mountRoutedApp('/pantry', { 'GET /api/auth/me': offline })

      expect(app.where().name).toBe('sign-in')
      expect(app.root.querySelector('[role="status"]')?.textContent).toContain('You are offline. Signing in needs a connection.')
      expect(findLink(app, 'Continue with Google')).toBeUndefined()
      expect(app.button('Continue with Google').disabled).toBe(true)
      app.stop()
    })

    it('keeps the passkey and password buttons off, and what was typed', async () => {
      const app = await mountRoutedApp('/sign-in', { 'GET /api/auth/me': offline })
      expect(app.button('Sign in with a passkey').disabled).toBe(true)
      expect(app.button('Use a password').disabled).toBe(true)
      app.stop()

      const form = await mountRoutedApp('/sign-in?way=password', { 'GET /api/auth/me': offline })
      form.type(form.input('Email'), 'cook@example.com')
      expect(form.button('Sign in').disabled).toBe(true)
      expect(form.input('Email').value).toBe('cook@example.com')
      form.stop()
    })

    const signedOut = () => makeProblemResponse(401, 'unauthorised', 'Sign in.')
    const isOffline = (app: App) => app.root.querySelector('[role="status"]')?.textContent?.includes('You are offline.') === true

    async function mountThenReconnect(providers: () => Response | Promise<Response>) {
      let reachable = false
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
        'GET /api/auth/providers': () => (reachable ? providers() : offline()),
      })
      reachable = true
      app.button('Try again').click()
      await app.settle()
      return app
    }

    it('keeps the ways off after reconnecting until the server has said what it offers', async () => {
      let answer!: (response: Response) => void
      const app = await mountThenReconnect(() => new Promise<Response>((resolve) => (answer = resolve)))
      await vi.waitFor(() => expect(answer).toBeDefined())

      expect(isOffline(app)).toBe(true)
      expect(app.button('Sign in with a passkey').disabled).toBe(true)
      expect(app.button('Use a password').disabled).toBe(true)

      answer(Response.json({ google: true }))
      await vi.waitFor(() => expect(findLink(app, 'Continue with Google')).toBeDefined())
      expect(isOffline(app)).toBe(false)
      expect(app.button('Use a password').disabled).toBe(false)
      app.stop()
    })

    it('switches the ways on without Google when what the server offers cannot be read after reconnecting', async () => {
      const app = await mountThenReconnect(() => new Response(null, { status: 500 }))

      await vi.waitFor(() => expect(app.button('Use a password').disabled).toBe(false))
      expect(isOffline(app)).toBe(false)
      expect(findLink(app, 'Continue with Google')).toBeUndefined()
      app.stop()
    })

    it('asks anew after reconnecting when an earlier question still hangs, and ignores its late answer', async () => {
      let reachable = false
      let answerEarlier!: (response: Response) => void
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
        'GET /api/auth/providers': () =>
          reachable ? Response.json({ google: true }) : new Promise<Response>((resolve) => (answerEarlier = resolve)),
      })

      reachable = true
      app.button('Try again').click()
      await vi.waitFor(() => expect(findLink(app, 'Continue with Google')).toBeDefined())
      answerEarlier(Response.json({ google: false }))
      await app.settle()

      expect(findLink(app, 'Continue with Google')).toBeDefined()
      app.stop()
    })

    it('notices the connection dropping while the page is open, and keeps what was typed', async () => {
      let reachable = true
      const app = await mountRoutedApp('/sign-in?way=password', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
      })
      app.type(app.input('Email'), 'cook@example.com')

      reachable = false
      window.dispatchEvent(new Event('offline'))

      await vi.waitFor(() => expect(isOffline(app)).toBe(true))
      expect(app.button('Sign in').disabled).toBe(true)
      expect(app.input('Email').value).toBe('cook@example.com')
      app.stop()
    })

    it('stays usable when the browser says it is offline but the server still answers', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, 'GET /api/auth/me': signedOut })

      window.dispatchEvent(new Event('offline'))
      await app.settle()

      expect(isOffline(app)).toBe(false)
      expect(app.button('Sign in with a passkey').disabled).toBe(false)
      app.stop()
    })

    it.each([
      ['its button was pressed', (app: App) => (app.button('Try again').click(), undefined)],
      ['focus is inside it', (app: App) => (app.button('Try again').focus(), window.dispatchEvent(new Event('online')), undefined)],
    ])('gives the heading the focus when the notice goes and %s', async (_case, reconnect) => {
      let reachable = false
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
      })
      reachable = true
      reconnect(app)

      await vi.waitFor(() => expect(isOffline(app)).toBe(false))
      await vi.waitFor(() => expect(document.activeElement).toBe(findHeading(app)))
      app.stop()
    })

    it('leaves the focus where the person moved it while the notice was still up', async () => {
      let reachable = false
      let answer!: (response: Response) => void
      const app = await mountRoutedApp('/sign-in?way=password', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
        'GET /api/auth/providers': () => (reachable ? new Promise<Response>((resolve) => (answer = resolve)) : offline()),
      })
      reachable = true
      app.button('Try again').click()
      await vi.waitFor(() => expect(answer).toBeDefined())
      app.input('Email').focus()

      answer(Response.json({ google: false }))
      await vi.waitFor(() => expect(isOffline(app)).toBe(false))
      await app.settle()
      expect(document.activeElement).toBe(app.input('Email'))
      app.stop()
    })

    const allWays = ['Sign in with a passkey', 'Continue with Google', 'Use a password', 'Create an account']
    const defer = () => {
      let resolve!: (response: Response) => void
      const promise = new Promise<Response>((done) => (resolve = done))
      return { promise, resolve }
    }
    const hangUntilAborted = (request: Request) =>
      new Promise<Response>((_, reject) => request.signal.addEventListener('abort', () => reject(new DOMException('aborted', 'AbortError'))))
    const follow = (app: App, label: string) => findLink(app, label)!.click()

    it('keeps the ways off on the next page while the providers are still asked after reconnecting', async () => {
      let reachable = false
      const providers = defer()
      const app = await mountRoutedApp('/register', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
        'GET /api/auth/providers': () => (reachable ? providers.promise : offline()),
      })
      reachable = true
      follow(app, 'Sign in')
      await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
      await vi.waitFor(() => expect(findButton(app, 'Use a password')).toBeDefined())
      expect(app.button('Sign in with a passkey').disabled).toBe(true)
      expect(app.button('Use a password').disabled).toBe(true)

      providers.resolve(Response.json({ google: true }))
      await vi.waitFor(() => expect(readControls(app)).toEqual(allWays))
      expect(app.button('Use a password').disabled).toBe(false)
      app.stop()
    })

    it('shows the next page’s other controls together when the providers could not be asked before', async () => {
      let asked = 0
      const providers = defer()
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/providers': () => (asked++ ? providers.promise : new Response(null, { status: 500 })),
      })
      follow(app, 'Create an account')
      await vi.waitFor(() => expect(app.where().name).toBe('register'))
      await vi.waitFor(() => expect(readControls(app)).toEqual(['Create it with a passkey', 'Use a password instead']))

      providers.resolve(Response.json({ google: true }))
      await vi.waitFor(() =>
        expect(readControls(app)).toEqual(['Create it with a passkey', 'Use a password instead', 'Continue with Google', 'Sign in']),
      )
      app.stop()
    })

    it('keeps Google where it is when asking again after reconnecting fails', async () => {
      let up = true
      let asked = 0
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': () => (up ? signedOut() : offline()),
        'GET /api/auth/providers': () => (asked++ ? new Response(null, { status: 500 }) : Response.json({ google: true })),
      })
      expect(readControls(app)).toEqual(allWays)
      up = false
      window.dispatchEvent(new Event('offline'))
      await vi.waitFor(() => expect(isOffline(app)).toBe(true))
      up = true
      window.dispatchEvent(new Event('online'))

      await vi.waitFor(() => expect(isOffline(app)).toBe(false))
      await app.settle()
      expect(asked).toBe(2)
      expect(readControls(app)).toEqual(allWays)
      app.stop()
    })

    it('asks what the server offers once for all the pages', async () => {
      let asked = 0
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/providers': () => (asked++, Response.json({ google: true })),
      })
      follow(app, 'Create an account')
      await vi.waitFor(() => expect(app.where().name).toBe('register'))
      await vi.waitFor(() => expect(findLink(app, 'Continue with Google')).toBeDefined())
      expect(asked).toBe(1)
      app.stop()
    })

    it('gives up on Google after five seconds and offers the password without it', async () => {
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
      try {
        const app = await mountRoutedApp('/sign-in', { ...ceremony, 'GET /api/auth/providers': hangUntilAborted })
        expect(findButton(app, 'Use a password')).toBeUndefined()

        await vi.advanceTimersByTimeAsync(5000)
        await app.settle()

        expect(findButton(app, 'Use a password')).toBeDefined()
        expect(findLink(app, 'Continue with Google')).toBeUndefined()
        app.stop()
      } finally {
        vi.useRealTimers()
      }
    })

    it('keeps the ways off through a second drop until the latest question is answered', async () => {
      let reachable = false
      const questions: ReturnType<typeof defer>[] = []
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': () => (reachable ? signedOut() : offline()),
        'GET /api/auth/providers': () => {
          if (!reachable) return offline()
          questions.push(defer())
          return questions.at(-1)!.promise
        },
      })
      for (const [up, event] of [
        [true, 'online'],
        [false, 'offline'],
        [true, 'online'],
      ] as const) {
        reachable = up
        window.dispatchEvent(new Event(event))
        await app.settle()
      }
      expect(questions).toHaveLength(2)
      questions[0]!.resolve(Response.json({ google: true }))
      await app.settle()
      expect(app.button('Sign in with a passkey').disabled).toBe(true)

      questions[1]!.resolve(Response.json({ google: true }))
      await vi.waitFor(() => expect(app.button('Sign in with a passkey').disabled).toBe(false))
      app.stop()
    })

    it('asks anew when the browser reports the connection back while Try again hangs', async () => {
      let state: 'down' | 'hanging' | 'up' = 'down'
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/me': (request) => (state === 'up' ? signedOut() : state === 'down' ? offline() : hangUntilAborted(request)),
      })
      state = 'hanging'
      app.button('Try again').click()
      await app.settle()

      state = 'up'
      window.dispatchEvent(new Event('online'))

      await vi.waitFor(() => expect(isOffline(app)).toBe(false))
      app.stop()
    })

    it('stays signed in when a question sent before the passkey sign-in answers 401 late', async () => {
      let asked = 0
      const late = defer()
      const app = await mountRoutedApp('/sign-in', { ...ceremony, 'GET /api/auth/me': () => (asked++ ? late.promise : signedOut()) })
      window.dispatchEvent(new Event('offline'))
      app.button('Sign in with a passkey').click()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))

      late.resolve(signedOut())
      await app.settle()

      expect(useSessionStore().status).toBe('signedIn')
      expect(app.where().fullPath).toBe('/')
      app.stop()
    })

    it('goes where the visitor was going when Try again finds them signed in', async () => {
      let reachable = false
      const app = await mountRoutedApp('/sign-in?redirect=/pantry', {
        'GET /api/auth/me': () => (reachable ? Response.json(cook) : offline()),
      })

      reachable = true
      app.button('Try again').click()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
      app.stop()
    })
  })

  describe('coming back', () => {
    it('welcomes the person who signed out, with their name and the passkey alone', async () => {
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        ...offering(true),
        'POST /api/auth/sign-out': () => new Response(null, { status: 204 }),
      })
      app.button('Sign in with a passkey').click()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))

      await useSessionStore().signOut()
      await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
      await vi.waitFor(() => expect(findHeading(app)?.textContent).toBe('Welcome back, Cook'))
      expect(findButton(app, 'Sign in with a passkey')).toBeDefined()
      expect(findButton(app, 'Use a password')).toBeUndefined()
      expect(findLink(app, 'Continue with Google')).toBeUndefined()
      expect(findLink(app, 'Create an account')).toBeUndefined()

      findLink(app, 'Sign in another way')!.click()
      await vi.waitFor(() => expect(findHeading(app).textContent).toBe('Sign in'))
      expect(findButton(app, 'Use a password')).toBeDefined()
      app.stop()
    })

    it('shows the one Google button, filled, when Google was used last', async () => {
      keep('google')
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(true) })

      expect(findHeading(app).textContent).toBe('Welcome back, Sam')
      expect(isFilled(findLink(app, 'Continue with Google')!)).toBe(true)
      expect(findButton(app, 'Sign in with a passkey')).toBeUndefined()
      app.stop()
    })

    it('shows the Google button when the server cannot be asked what it offers', async () => {
      keep('google')
      const app = await mountRoutedApp('/sign-in', ceremony)

      expect(findLink(app, 'Continue with Google')).toBeDefined()
      app.stop()
    })

    it('shows every way when Google was used last and the server no longer offers it', async () => {
      keep('google')
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(false) })

      expect(findHeading(app).textContent).toBe('Sign in')
      expect(findButton(app, 'Sign in with a passkey')).toBeDefined()
      app.stop()
    })

    it('shows the form when a password was used last', async () => {
      keep('password')
      const app = await mountRoutedApp('/sign-in', ceremony)

      expect(findHeading(app).textContent).toBe('Welcome back, Sam')
      expect(app.input('Email').value).toBe('')
      expect(findLink(app, 'Sign in another way')).toBeDefined()
      app.stop()
    })

    it.each(['password', 'any'])('is just "Sign in" when ?way=%s decides the view', async (way) => {
      keep('passkey')
      const app = await mountRoutedApp(`/sign-in?way=${way}`, ceremony)

      expect(findHeading(app).textContent).toBe('Sign in')
      app.stop()
    })

    it('shows every way when a passkey was used last and the browser has none', async () => {
      browser.restore()
      keep('passkey')
      const app = await mountRoutedApp('/sign-in', ceremony)

      expect(findHeading(app).textContent).toBe('Sign in')
      expect(findButton(app, 'Use a password')).toBeDefined()
      app.stop()
    })

    it('shows every way when Google has just refused', async () => {
      keep('google')
      const app = await mountRoutedApp('/sign-in?problem=external-sign-in-failed', { ...ceremony, ...offering(true) })

      expect(findHeading(app).textContent).toBe('Sign in')
      expect(findButton(app, 'Sign in with a passkey')).toBeDefined()
      app.stop()
    })

    it.each([
      ['broken JSON', '{'],
      ['the wrong shape', '[]'],
      ['a way that is not text', '{"accountId":"1","name":"Sam","way":["passkey"]}'],
      ['nothing in it', 'null'],
      ['an unknown way', JSON.stringify({ accountId: cook.id, name: 'Sam', way: 'magic' })],
      ['an empty name', JSON.stringify({ accountId: cook.id, name: ' ', way: 'passkey' })],
      ['no account', JSON.stringify({ name: 'Sam', way: 'passkey' })],
    ])('shows the ordinary sign in when what is kept is %s', async (_name, kept) => {
      localStorage.setItem('kf-last-sign-in', kept)
      const app = await mountRoutedApp('/sign-in', ceremony)

      expect(findHeading(app).textContent).toBe('Sign in')
      expect(findButton(app, 'Use a password')).toBeDefined()
      app.stop()
    })

    it('shows the ordinary sign in, and still signs in, when storage is refused', async () => {
      const refuse = () => {
        throw new DOMException('denied', 'SecurityError')
      }
      vi.spyOn(Storage.prototype, 'getItem').mockImplementation(refuse)
      vi.spyOn(Storage.prototype, 'setItem').mockImplementation(refuse)
      vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(refuse)
      const app = await mountRoutedApp('/sign-in', ceremony)

      expect(findHeading(app).textContent).toBe('Sign in')
      app.button('Sign in with a passkey').click()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
      app.stop()
    })
  })

  describe('noting Google as the way', () => {
    const signedIn = { 'GET /api/auth/me': () => Response.json(cook) }

    async function pressGoogle(path = '/sign-in?way=any') {
      const app = await mountRoutedApp(path, { ...ceremony, ...offering(true) })
      findLink(app, 'Continue with Google')!.click()
      await app.settle()
      app.stop()
    }

    async function comeBack(path: string, answers: Record<string, () => Response> = signedIn) {
      const app = await mountRoutedApp(path, answers)
      app.stop()
    }

    it('keeps Google once the browser comes back signed in', async () => {
      await pressGoogle()
      expect(readKept()).toBeNull()

      await comeBack('/')

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cook', way: 'google' })
    })

    it('notes it from the form that carries an invitation too', async () => {
      pendingInvitation.keep('dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4')
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offering(true) })
      const form = app.root.querySelector<HTMLFormElement>('form[action="/api/auth/google/sign-in"]')!
      form.addEventListener('submit', (event) => event.preventDefault())
      form.requestSubmit()
      await app.settle()
      app.stop()
      pendingInvitation.forget()

      await comeBack('/')

      expect(readKept()?.way).toBe('google')
    })

    it.each([
      ['refused', '/sign-in?problem=external-sign-in-failed'],
      ['left halfway', '/sign-in'],
    ])('keeps the way before it when Google was %s', async (_name, returnedTo) => {
      keep('passkey', 'Cook')
      await pressGoogle()

      await comeBack(returnedTo, {})
      await comeBack('/')

      expect(readKept()).toEqual({ accountId: cook.id, name: 'Cook', way: 'passkey' })
    })
  })

  describe('with Google', () => {
    const google = (available: boolean) => offering(available)
    const findContinueLink = (root: HTMLElement) =>
      [...root.querySelectorAll('a')].find((a) => a.textContent?.includes('Continue with Google'))

    it('offers Continue with Google when the server says it is set up, carrying where the visitor was going', async () => {
      const app = await mountRoutedApp('/pantry', { ...ceremony, ...google(true) })
      expect(findContinueLink(app.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2Fpantry')
      app.stop()
    })

    it('offers no button and no error when Google is not set up', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...google(false) })
      expect(findContinueLink(app.root)).toBeUndefined()
      expect(readToasts()).toEqual([])
      app.stop()
    })

    it('leaves the passkey path as it is when the providers cannot be asked', async () => {
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/providers': () => {
          throw new TypeError('Failed to fetch')
        },
      })
      expect(findContinueLink(app.root)).toBeUndefined()
      expect(readToasts()).toEqual([])
      app.button('Sign in with a passkey').click()
      await app.settle()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
      app.stop()
    })

    it('does not carry a return path that leaves the app', async () => {
      const app = await mountRoutedApp('/sign-in?redirect=//evil.example', { ...ceremony, ...google(true) })
      expect(findContinueLink(app.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2F')
      app.stop()
    })

    it.each([
      ['external-sign-in-failed', /did not finish/],
      ['external-email-unverified', /verified/],
      ['external-email-in-use', /sign in the way you did before.*link Google from your account/i],
      ['external-login-taken', /already linked to another/],
      ['external-sign-in-not-configured', /does not offer Google/],
      ['account-disabled', /This account is disabled by the server's admin\./],
      ['sign-ups-closed', /This server is invite only.*Ask someone who uses it for an invitation\./],
      ['invitation-not-usable', /This invitation can't be used\./],
      [
        'invitation-for-another-email',
        /This invitation is for another email address\..*Use the email address the invitation was sent to\./,
      ],
    ])('says what went wrong when Google was refused: %s', async (slug, message) => {
      const app = await mountRoutedApp(`/sign-in?problem=${slug}`, { ...ceremony, ...google(true) })
      await expectToast(message)
      app.stop()
    })

    it('forgets a waiting invitation that Google was told and the server refused', async () => {
      pendingInvitation.keep('dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4')
      const app = await mountRoutedApp('/sign-in?problem=invitation-not-usable', { ...ceremony, ...google(true) })
      expect(pendingInvitation.read()).toBeNull()
      app.stop()
    })

    it('forgets a waiting sign-up invite the server refused, and keeps one that is for another email', async () => {
      pendingSignUpInvite.keep('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      const refused = await mountRoutedApp('/sign-in?problem=invitation-not-usable', { ...ceremony, ...google(true) })
      expect(pendingSignUpInvite.read()).toBeNull()
      refused.stop()

      pendingSignUpInvite.keep('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      const another = await mountRoutedApp('/sign-in?problem=invitation-for-another-email', { ...ceremony, ...google(true) })
      expect(pendingSignUpInvite.read()).toBe('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      another.stop()
    })

    it('shows nothing for a problem it does not know, and never echoes the query', async () => {
      const app = await mountRoutedApp('/sign-in?problem=%3Cb%3Eoops%3C%2Fb%3E', { ...ceremony, ...google(true) })
      expect(readToasts()).toEqual([])
      expect(app.root.innerHTML).not.toContain('oops')
      app.stop()
    })

    it('keeps the passkey button working after a refusal', async () => {
      const app = await mountRoutedApp('/sign-in?problem=external-email-in-use', { ...ceremony, ...google(true) })
      app.button('Sign in with a passkey').click()
      await app.settle()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
      app.stop()
    })
  })

  describe('with a password', () => {
    const passwordSignIn = (answer: () => Response) => ({ ...ceremony, 'POST /api/auth/sign-in/password': answer })
    const sent = (app: App) => app.requests.filter((r) => r.url.endsWith('/sign-in/password'))

    async function signInWith(app: App, email = 'cook@example.com', password = 'correct horse battery') {
      app.type(app.input('Email'), email)
      app.type(app.input('Password'), password)
      app.button('Sign in').click()
      await app.settle()
    }

    const readError = (input: HTMLInputElement) =>
      (input.getAttribute('aria-describedby') ?? '')
        .split(' ')
        .map((id) => document.getElementById(id)?.textContent?.trim())
        .join(' ')

    it('signs in with the email and password and returns the visitor', async () => {
      const app = await mountRoutedApp('/sign-in?way=password&redirect=/pantry', passwordSignIn(() => Response.json(cook)))
      await signInWith(app, ' cook@example.com ')

      expect(await sent(app)[0]!.json()).toEqual({ email: 'cook@example.com', password: 'correct horse battery' })
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
      app.stop()
    })

    it('asks the browser to fill the email and password, and hides what is typed', async () => {
      const app = await mountRoutedApp('/sign-in?way=password', ceremony)
      expect(app.input('Email').getAttribute('autocomplete')).toBe('email')
      expect(app.input('Email').name).toBe('email')
      expect(app.input('Password').getAttribute('autocomplete')).toBe('current-password')
      expect(app.input('Password').name).toBe('password')
      expect(app.input('Password').type).toBe('password')
      app.stop()
    })

    it('says a wrong email or password at the password field, focuses it and keeps the email', async () => {
      const app = await mountRoutedApp(
        '/sign-in?way=password',
        passwordSignIn(() => makeProblemResponse(401, 'sign-in-failed', 'That email and password did not sign you in.')),
      )
      await signInWith(app)

      const field = app.input('Password')
      await vi.waitFor(() => expect(field.getAttribute('aria-invalid')).toBe('true'))
      expect(readError(field)).toContain('That email and password do not match.')
      await vi.waitFor(() => expect(document.activeElement).toBe(field))
      expect(app.input('Email').value).toBe('cook@example.com')
      expect(readToasts()).toEqual([])
      app.stop()
    })

    it('asks for what is empty and sends nothing', async () => {
      const app = await mountRoutedApp('/sign-in?way=password', passwordSignIn(() => Response.json(cook)))
      await signInWith(app, ' ', '')

      expect(readError(app.input('Email'))).toContain('Enter your email address.')
      expect(readError(app.input('Password'))).toContain('Enter your password.')
      expect(document.activeElement).toBe(app.input('Email'))
      expect(sent(app)).toHaveLength(0)
      app.stop()
    })

    it.each([
      ['the account is disabled', 403, 'account-disabled', "This account is disabled by the server's admin."],
      ['password sign-in is locked', 429, 'password-locked', 'Too many wrong passwords. Try again in 15 minutes, or sign in another way.'],
    ])('says what the server said in a toast when %s', async (_name, status, slug, message) => {
      const app = await mountRoutedApp('/sign-in?way=password', passwordSignIn(() => makeProblemResponse(status, slug, message)))
      await signInWith(app)

      await expectToast(`Could not sign you in ${message}`)
      app.stop()
    })

    it('links to the forgot password page only when the server can send email', async () => {
      const can = await mountRoutedApp('/sign-in?way=password', { ...ceremony, ...offering(false, true) })
      expect(findLink(can, 'Forgot password?')?.getAttribute('href')).toBe('/forgot-password')
      can.stop()

      const cannot = await mountRoutedApp('/sign-in?way=password', { ...ceremony, ...offering(false) })
      expect(findLink(cannot, 'Forgot password?')).toBeUndefined()
      cannot.stop()

      const unasked = await mountRoutedApp('/sign-in?way=password', ceremony)
      expect(findLink(unasked, 'Forgot password?')).toBeUndefined()
      unasked.stop()
    })

    it('opens at the password after a reset, and says it was changed', async () => {
      keep('passkey')
      const app = await mountRoutedApp('/sign-in?notice=password-changed', ceremony)
      const status = app.root.querySelector('[role="status"]')!
      expect(status.textContent).toContain('Password changed. Sign in with your new password.')
      expect(app.input('Password')).toBeDefined()
      expect(findHeading(app).textContent).toBe('Sign in')
      app.stop()
    })

    it('shows nothing for a notice it does not know, and never echoes the query', async () => {
      const app = await mountRoutedApp('/sign-in?notice=%3Cb%3Eoops%3C%2Fb%3E', ceremony)
      expect(app.root.querySelector('[role="status"]')).toBeNull()
      expect(app.root.innerHTML).not.toContain('oops')
      app.stop()
    })
  })

  it('links to registration and keeps where the visitor was going', async () => {
    const app = await mountRoutedApp('/pantry', ceremony)
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Create an account'))!
    expect(link.getAttribute('href')).toBe('/register?redirect=/pantry')
    app.stop()
  })
})
