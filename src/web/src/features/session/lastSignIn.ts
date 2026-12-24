export type SignInWay = 'passkey' | 'google' | 'password'

export type LastSignIn = { accountId: string; name: string; way: SignInWay }

type Account = { id: string; displayName: string }

const key = 'kf-last-sign-in'
const googlePressedKey = 'kf-google-pressed'
const ways: readonly string[] = ['passkey', 'google', 'password'] satisfies SignInWay[]

const isLastSignIn = (value: unknown): value is LastSignIn => {
  const kept = value as Partial<LastSignIn> | null
  return (
    typeof kept?.accountId === 'string' &&
    kept.accountId !== '' &&
    typeof kept.name === 'string' &&
    kept.name.trim() !== '' &&
    typeof kept.way === 'string' &&
    ways.includes(kept.way)
  )
}

function ignoreRefusedStorage<T>(use: () => T): T | null {
  try {
    return use()
  } catch {
    return null
  }
}

/** Reads who signed in last on this device and how; nothing when it is damaged or storage is refused. */
export function readLastSignIn(): LastSignIn | null {
  return ignoreRefusedStorage(() => {
    const value: unknown = JSON.parse(localStorage.getItem(key) ?? 'null')
    return isLastSignIn(value) ? value : null
  })
}

export function keepLastSignIn(account: Account, way: SignInWay) {
  const kept: LastSignIn = { accountId: account.id, name: account.displayName, way }
  ignoreRefusedStorage(() => localStorage.setItem(key, JSON.stringify(kept)))
}

export function forgetLastSignIn() {
  ignoreRefusedStorage(() => localStorage.removeItem(key))
}

/** Takes the account's name anew, only when it is the account that is kept. */
export function renameLastSignIn(account: Account) {
  const kept = readLastSignIn()
  if (kept?.accountId === account.id) keepLastSignIn(account, kept.way)
}

/** Notes that the browser is leaving for Google, so that coming back signed in counts as Google. */
export function noteGooglePressed() {
  ignoreRefusedStorage(() => sessionStorage.setItem(googlePressedKey, '1'))
}

export function hasPressedGoogle() {
  return ignoreRefusedStorage(() => sessionStorage.getItem(googlePressedKey)) === '1'
}

export function forgetGooglePress() {
  ignoreRefusedStorage(() => sessionStorage.removeItem(googlePressedKey))
}
