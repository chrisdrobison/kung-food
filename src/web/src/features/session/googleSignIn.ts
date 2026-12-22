import type { RouteLocationNormalized } from 'vue-router'
import { getReturnTarget } from './sessionGuard'

export type GoogleProblem = { title: string; message: string }

// The refusals the API names in `?problem=`. The page shows only what is listed here, never the query's own text.
export const googleProblems = {
  'external-sign-in-failed': {
    title: 'Google did not sign you in',
    message: 'The sign-in with Google did not finish. Try again, or use your passkey.',
  },
  'external-email-unverified': {
    title: 'Google has not verified that email',
    message:
      'Verify the email address in your Google account, then try again. You can also create an account with a passkey.',
  },
  'external-email-in-use': {
    title: 'An account already uses that email',
    message: 'Sign in the way you did before, then link Google from your account.',
  },
  'external-login-taken': {
    title: 'That Google account is linked elsewhere',
    message: 'That Google account is already linked to another Kung Food account.',
  },
  'account-disabled': {
    title: "This account is disabled by the server's admin.",
    message: "Ask the server's admin to enable it.",
  },
  'sign-ups-closed': {
    title: 'This server is invite only.',
    message: 'Ask someone on this server for an invitation.',
  },
  'invitation-not-usable': {
    title: "This invitation can't be used.",
    message: 'Ask the person who invited you for a new one.',
  },
  'invitation-for-another-email': {
    title: 'This invitation is for another email address.',
    message: 'Use the email address the invitation was sent to.',
  },
  'external-sign-in-not-configured': {
    title: 'Google sign-in is not set up',
    message: 'This Kung Food server does not offer Google sign-in. Use your passkey.',
  },
} as const satisfies Record<string, GoogleProblem>

export function findGoogleProblem(route: Pick<RouteLocationNormalized, 'query'>): GoogleProblem | null {
  const slug = route.query.problem
  return typeof slug === 'string' && Object.hasOwn(googleProblems, slug)
    ? googleProblems[slug as keyof typeof googleProblems]
    : null
}

export function buildContinueWithGoogleUrl(route: Pick<RouteLocationNormalized, 'query'>) {
  return `/api/auth/google/sign-in?returnUrl=${encodeURIComponent(getReturnTarget(route))}`
}

export const linkedGoogleReturn = '/account?linked=google'

export function linkGoogleUrl() {
  return `/api/auth/google/link?returnUrl=${encodeURIComponent(linkedGoogleReturn)}`
}
