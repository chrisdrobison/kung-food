import type { SignInMethods } from '@/api'
import { joinWithAnd } from '@/features/text/joinWithAnd'

export const formatPasskeyCount = (count: number) => (count === 1 ? '1 passkey' : `${count} passkeys`)

/** The ways an account signs in, as "2 passkeys, password and Google", or "None". */
export function describeSignInWays(methods: Pick<SignInMethods, 'passkeys' | 'password' | 'externalLogins'>): string {
  const passkeys = Number(methods.passkeys)
  const ways = [
    ...(passkeys > 0 ? [passkeys === 1 ? 'passkey' : formatPasskeyCount(passkeys)] : []),
    ...(methods.password ? ['password'] : []),
    ...(methods.externalLogins.some((login) => login.provider === 'google') ? ['Google'] : []),
  ]
  const words = joinWithAnd(ways)
  return words ? words[0]!.toUpperCase() + words.slice(1) : 'None'
}
