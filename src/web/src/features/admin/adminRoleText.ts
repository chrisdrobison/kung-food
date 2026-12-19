export type AdminRoleMode = 'grant' | 'revoke'

export const confirmTitle = (mode: AdminRoleMode, email: string) =>
  mode === 'grant' ? `Make ${email} an admin?` : `Remove admin from ${email}?`

export const confirmBody = (mode: AdminRoleMode, own: boolean) => {
  if (mode === 'grant') return 'They can manage every account and household on this server.'
  return own ? 'You will lose access to the admin pages.' : ''
}

export const confirmLabel = (mode: AdminRoleMode) => (mode === 'grant' ? 'Make admin' : 'Remove admin')

export const signInAgainType = 'urn:kungfood:problem:sign-in-again'
