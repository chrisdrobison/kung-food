import type { RouteLocationNormalized } from 'vue-router'

export type PasswordResetNotice = { title: string; message: string }

// The notices the reset page names in `?notice=`. The page shows only what is listed here, never the query's own text.
export const passwordResetNotices = {
  'password-changed': { title: 'Password changed', message: 'Sign in with your new password.' },
} as const satisfies Record<string, PasswordResetNotice>

export function findPasswordResetNotice(route: Pick<RouteLocationNormalized, 'query'>): PasswordResetNotice | null {
  const slug = route.query.notice
  return typeof slug === 'string' && Object.hasOwn(passwordResetNotices, slug)
    ? passwordResetNotices[slug as keyof typeof passwordResetNotices]
    : null
}
