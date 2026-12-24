import { describe, expect, it } from 'vitest'
import { describeSignInWays } from './signInWays'

const google = { provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }

describe('the ways to sign in, in one row', () => {
  it.each([
    [{ passkeys: 1, externalLogins: [google], password: false }, 'Passkey and Google'],
    [{ passkeys: 2, externalLogins: [google], password: true }, '2 passkeys, password and Google'],
    [{ passkeys: 1, externalLogins: [], password: false }, 'Passkey'],
    [{ passkeys: 0, externalLogins: [], password: true }, 'Password'],
    [{ passkeys: 0, externalLogins: [google, { ...google, subject: 'sub-2' }], password: false }, 'Google'],
    [{ passkeys: 0, externalLogins: [], password: false }, 'None'],
  ])('says %j as %s', (methods, words) => {
    expect(describeSignInWays(methods)).toBe(words)
  })
})
