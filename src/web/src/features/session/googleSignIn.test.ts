import { describe, expect, it } from 'vitest'
import { buildContinueWithGoogleUrl, findGoogleProblem, googleProblems, linkGoogleUrl } from './googleSignIn'

const makeAt = (query: Record<string, string | string[]>) => ({ query })

describe('buildContinueWithGoogleUrl', () => {
  it('carries the page the guard was sending the person to', () => {
    expect(buildContinueWithGoogleUrl(makeAt({ redirect: '/pantry?aisle=2' }))).toBe(
      '/api/auth/google/sign-in?returnUrl=%2Fpantry%3Faisle%3D2',
    )
  })

  it('carries the start page when nobody was going anywhere', () => {
    expect(buildContinueWithGoogleUrl(makeAt({}))).toBe('/api/auth/google/sign-in?returnUrl=%2F')
  })

  it.each(['https://evil.example/x', '//evil.example', '/\\evil.example', 'javascript:alert(1)', '/sign-in'])(
    'never carries %s',
    (redirect) => {
      expect(buildContinueWithGoogleUrl(makeAt({ redirect }))).toBe('/api/auth/google/sign-in?returnUrl=%2F')
    },
  )
})

describe('findGoogleProblem', () => {
  it.each(Object.keys(googleProblems))('reads %s as its message', (slug) => {
    const found = findGoogleProblem(makeAt({ problem: slug }))
    expect(found?.title).toBeTruthy()
    expect(found?.message).toBeTruthy()
  })

  it('tells the person to sign in the way they did before and link Google when the email is in use', () => {
    expect(findGoogleProblem(makeAt({ problem: 'external-email-in-use' }))?.message).toMatch(
      /sign in the way you did before.*link Google from your account/i,
    )
  })

  it.each(['', 'something-else', '__proto__', 'constructor', 'toString', '<script>alert(1)</script>'])(
    'ignores the unknown slug %j',
    (problem) => {
      expect(findGoogleProblem(makeAt({ problem }))).toBeNull()
    },
  )

  it('ignores a missing or repeated problem', () => {
    expect(findGoogleProblem(makeAt({}))).toBeNull()
    expect(findGoogleProblem(makeAt({ problem: ['external-login-taken', 'external-login-taken'] }))).toBeNull()
  })
})

describe('linkGoogleUrl', () => {
  it('comes back to the account page and says what happened', () => {
    expect(linkGoogleUrl()).toBe('/api/auth/google/link?returnUrl=%2Faccount%3Flinked%3Dgoogle')
  })
})
