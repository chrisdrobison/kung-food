import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import {
  ApiProblem,
  beginRegistration,
  beginSignIn,
  finishRegistration,
  finishSignIn,
  getSignedInAccount,
  onUnauthorized,
  registerWithPassword as registerWithPasswordApi,
  signInWithPassword as signInWithPasswordApi,
  signOut as endSession,
  type AccountSummary,
  type JsonElement,
} from '@/api'
import { pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import { bindOfflineAccount, clearOffline } from '@/features/offline/offlineStore'
import {
  forgetGooglePress,
  forgetLastSignIn,
  hasPressedGoogle,
  keepLastSignIn,
  readLastSignIn,
  renameLastSignIn,
  type SignInWay,
} from './lastSignIn'
import { createPasskey, getPasskey, PasskeyError, requirePasskeys } from './passkeys'

export type SessionStatus = 'unknown' | 'signedIn' | 'signedOut' | 'unreachable'

export type SignInFailure = {
  message: string
  field?: 'email' | 'displayName' | 'password'
  /** The server refused to create an account at all: it is invite only, or the invitation cannot be used. */
  refusal?: 'sign-ups-closed' | 'invitation-not-usable' | 'invitation-for-another-email'
}

const offlineTimeout = 5000
const signedInHint = 'kf-signed-in'

const unreachable: SignInFailure = { message: 'Could not reach Kung Food. Check your connection and try again.' }

export function toFailure(error: unknown): SignInFailure {
  if (error instanceof PasskeyError) return { message: error.message }
  if (!(error instanceof ApiProblem)) return unreachable
  const message = error.detail ?? 'Something went wrong. Try again.'
  if (error.type === 'urn:kungfood:problem:email-taken' || error.type === 'urn:kungfood:problem:email-invalid')
    return { field: 'email', message }
  if (error.type?.startsWith('urn:kungfood:problem:display-name-')) return { field: 'displayName', message }
  if (error.type === 'urn:kungfood:problem:password-invalid') return { field: 'password', message }
  if (error.type === 'urn:kungfood:problem:sign-ups-closed') return { refusal: 'sign-ups-closed', message }
  if (error.type === 'urn:kungfood:problem:invitation-not-usable') return { refusal: 'invitation-not-usable', message }
  if (error.type === 'urn:kungfood:problem:invitation-for-another-email')
    return { refusal: 'invitation-for-another-email', message }
  return { message }
}

function remember(signedIn: boolean) {
  try {
    if (signedIn) localStorage.setItem(signedInHint, '1')
    else localStorage.removeItem(signedInHint)
  } catch {
    // Storage can be unavailable; the hint only helps offline.
  }
}

function readSignedInHint() {
  try {
    return localStorage.getItem(signedInHint) === '1'
  } catch {
    return false
  }
}

export const useSessionStore = defineStore('session', () => {
  const status = ref<SessionStatus>('unknown')
  const account = ref<AccountSummary | null>(null)
  const hinted = ref(readSignedInHint())
  const choseToLeave = ref(false)
  let loading: Promise<void> | null = null
  let latest: AbortController | null = null

  const isInstanceAdmin = computed(() => account.value?.isInstanceAdmin === true)
  const mayWorkOffline = computed(() => status.value === 'unreachable' && hinted.value)

  function enter(next: AccountSummary) {
    account.value = next
    status.value = 'signedIn'
    hinted.value = true
    choseToLeave.value = false
    pendingSignUpInvite.forget()
    remember(true)
    void bindOfflineAccount(next.id)
  }

  function enterBy(way: SignInWay, next: AccountSummary) {
    forgetGooglePress()
    keepLastSignIn(next, way)
    enter(next)
  }

  function dropQuestion() {
    latest?.abort()
    latest = null
    loading = null
  }

  function enterFromThisPage(way: SignInWay, next: AccountSummary) {
    dropQuestion()
    enterBy(way, next)
  }

  function recordFoundSession(found: AccountSummary) {
    if (hasPressedGoogle()) return enterBy('google', found)
    const kept = readLastSignIn()
    if (kept && kept.accountId !== found.id) forgetLastSignIn()
    else renameLastSignIn(found)
    enter(found)
  }

  function leave() {
    if (account.value) renameLastSignIn(account.value)
    account.value = null
    status.value = 'signedOut'
    hinted.value = false
    remember(false)
    return clearOffline()
  }

  onUnauthorized(() => {
    if (status.value === 'signedIn') void leave()
  })

  function load() {
    loading ??= ask()
    return loading
  }

  /** Asks anew, replacing the question in flight. */
  function reload() {
    latest?.abort()
    loading = ask()
    return loading
  }

  /** A question that has been replaced writes nothing, and ends when the newer one does. */
  async function ask(): Promise<void> {
    const controller = new AbortController()
    latest = controller
    const giveUp = setTimeout(() => controller.abort(), offlineTimeout)
    try {
      const { data } = await getSignedInAccount({ signal: controller.signal })
      if (controller === latest) recordFoundSession(data)
    } catch (error) {
      if (controller !== latest) {
        // Superseded: the newer question or the sign-in says what is so.
      } else if (error instanceof ApiProblem && error.status === 401) {
        forgetGooglePress()
        void leave()
      } else {
        account.value = null
        status.value = 'unreachable'
      }
    } finally {
      clearTimeout(giveUp)
    }
    if (controller !== latest) return loading ?? undefined
    loading = null
  }

  async function register(email: string, displayName: string, invitation?: string): Promise<SignInFailure | null> {
    try {
      requirePasskeys()
      const { data: options } = await beginRegistration({ body: { email, displayName, invitation } })
      const credential = await createPasskey(options)
      const { data } = await finishRegistration({
        body: credential as JsonElement,
        headers: invitation ? { 'X-KF-Invitation': invitation } : undefined,
      })
      enterFromThisPage('passkey', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signIn(): Promise<SignInFailure | null> {
    try {
      requirePasskeys()
      const { data: options } = await beginSignIn()
      const credential = await getPasskey(options)
      const { data } = await finishSignIn({ body: credential as JsonElement })
      enterFromThisPage('passkey', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function registerWithPassword(
    email: string,
    displayName: string,
    password: string,
    invitation?: string,
  ): Promise<SignInFailure | null> {
    try {
      const { data } = await registerWithPasswordApi({ body: { email, displayName, password, invitation } })
      enterFromThisPage('password', data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signInWithPassword(email: string, password: string): Promise<SignInFailure | null> {
    try {
      const { data } = await signInWithPasswordApi({ body: { email, password } })
      enterFromThisPage('password', data)
      return null
    } catch (error) {
      if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:sign-in-failed')
        return { field: 'password', message: 'That email and password do not match.' }
      return toFailure(error)
    }
  }

  async function signOut(): Promise<SignInFailure | null> {
    try {
      await endSession()
    } catch (error) {
      if (!(error instanceof ApiProblem && error.status === 401)) return toFailure(error)
    }
    dropQuestion()
    const cleared = leave()
    choseToLeave.value = true
    await cleared
    return null
  }

  return {
    status,
    account,
    isInstanceAdmin,
    choseToLeave,
    mayWorkOffline,
    load,
    reload,
    register,
    registerWithPassword,
    signIn,
    signInWithPassword,
    signOut,
  }
})
