import type { AdminActionKind } from '@/api'

const actionNames: Record<AdminActionKind, string> = {
  'admin-granted': 'Granted admin',
  'admin-revoked': 'Revoked admin',
  'account-disabled': 'Disabled account',
  'account-enabled': 'Enabled account',
  'sign-ups-closed': 'Made sign-ups invite only',
  'sign-ups-opened': 'Opened sign-ups',
  'sign-up-invite-made': 'Made a sign-up invite',
  'sign-up-invite-revoked': 'Revoked a sign-up invite',
  'model-budget-default-set': 'Set the model budget default',
  'model-ceiling-set': 'Set the model ceiling',
  'model-ceiling-cleared': 'Cleared the model ceiling',
  'household-budget-set': 'Set a household budget',
  'household-budget-cleared': 'Cleared a household budget',
  'storage-quota-default-set': 'Set the storage quota default',
  'household-storage-quota-set': 'Set a household storage quota',
  'household-storage-quota-cleared': 'Cleared a household storage quota',
  'household-suspended': 'Suspended household',
  'household-resumed': 'Resumed household',
  'household-deleted': 'Deleted household',
  'account-deleted': 'Deleted account',
}

export const describeAction = (action: AdminActionKind) => actionNames[action]

export const formatActionTime = (at: string) =>
  new Date(at).toLocaleString('en-GB', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })

export const formatNoActivity = (filtered: boolean) => (filtered ? 'No admin actions match.' : 'No admin actions yet.')

export const formatAdminChip = (email: string) => `Admin: ${email}`

export const formatTargetChip = (name: string) => `Target: ${name}`
