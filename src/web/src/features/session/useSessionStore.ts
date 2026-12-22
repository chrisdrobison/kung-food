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

  function leave() {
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

  async function ask() {
    const controller = new AbortController()
    const giveUp = setTimeout(() => controller.abort(), offlineTimeout)
    try {
      enter((await getSignedInAccount({ signal: controller.signal })).data)
    } catch (error) {
      if (error instanceof ApiProblem && error.status === 401) void leave()
      else {
        account.value = null
        status.value = 'unreachable'
      }
    } finally {
      clearTimeout(giveUp)
      loading = null
    }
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
      enter(data)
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
      enter(data)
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
      enter(data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signInWithPassword(email: string, password: string): Promise<SignInFailure | null> {
    try {
      const { data } = await signInWithPasswordApi({ body: { email, password } })
      enter(data)
      return null
    } catch (error) {
      return toFailure(error)
    }
  }

  async function signOut(): Promise<SignInFailure | null> {
    try {
      await endSession()
    } catch (error) {
      if (!(error instanceof ApiProblem && error.status === 401)) return toFailure(error)
    }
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
    register,
    registerWithPassword,
    signIn,
    signInWithPassword,
    signOut,
  }
})
