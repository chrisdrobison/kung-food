import type { AdminActionEntry, AdminActionKind } from '@/api'
import { formatDollars } from './adminAmountText'

/** The words of one action around its target. */
export type ActionSentence = { before: string; target: string; after: string }

const readDollars = (details: string | null) => formatDollars(String(details).replace(/^\$/, ''))

const noLimit = 'No limit'

type Words = (entry: AdminActionEntry, target: string) => { before: string; after?: string }

const onServer = (before: string) => () => ({ before })

// A record over every kind, so a new one without its sentence does not compile.
const words: Record<AdminActionKind, Words> = {
  'admin-granted': () => ({ before: 'made', after: 'an admin' }),
  'admin-revoked': () => ({ before: 'removed admin from' }),
  'account-disabled': () => ({ before: 'disabled the account of' }),
  'account-enabled': () => ({ before: 'enabled the account of' }),
  'sign-ups-closed': onServer('made sign-ups invite only on'),
  'sign-ups-opened': onServer('opened sign-ups to anyone on'),
  'sign-up-invite-made': () => ({ before: 'made a sign-up invite for' }),
  'sign-up-invite-revoked': () => ({ before: 'cancelled the sign-up invite for' }),
  'model-budget-default-set': (entry) => ({ before: `set the AI limit per household to ${readDollars(entry.details)} on` }),
  'model-ceiling-set': (entry) => ({ before: `set the AI limit for everyone to ${readDollars(entry.details)} on` }),
  'model-ceiling-cleared': onServer('removed the AI limit for everyone on'),
  'household-budget-set': (entry) => ({ before: `set the AI limit to ${readDollars(entry.details)} for` }),
  'household-budget-cleared': () => ({ before: 'set the AI limit to the default for' }),
  'storage-quota-default-set': (entry) => ({
    before: entry.details === noLimit ? 'removed the storage limit per household on' : `set the storage per household to ${entry.details} on`,
  }),
  'household-storage-quota-set': (entry) => ({ before: entry.details === noLimit ? 'removed the storage limit for' : `set the storage to ${entry.details} for` }),
  'household-storage-quota-cleared': () => ({ before: 'set the storage to the default for' }),
  'household-suspended': () => ({ before: 'suspended' }),
  'household-resumed': () => ({ before: 'resumed' }),
  'household-deleted': () => ({ before: 'deleted the household' }),
  'account-deleted': (entry) => ({ before: entry.targetId === entry.adminAccountId ? 'deleted their own account' : 'deleted the account of' }),
}

function nameTarget(entry: AdminActionEntry) {
  if (entry.targetKind === 'server') return 'this server'
  if (entry.targetKind === 'sign-up-invite' && entry.targetName === 'Anyone') return 'anyone'
  return entry.targetName
}

export function buildSentence(entry: AdminActionEntry): ActionSentence {
  const target = nameTarget(entry)
  const { before, after = '' } = words[entry.action](entry, target)
  return { before, target, after }
}

/** How much a deletion removed, which stands after its sentence. */
export const readDeletionDetails = (entry: AdminActionEntry) =>
  entry.action === 'household-deleted' || entry.action === 'account-deleted' ? entry.details : null

/** Each admin of these entries by display name; by email when the account is gone or two of them share the name. */
export function nameAdmins(entries: AdminActionEntry[]) {
  const holders = new Map<string, Set<string>>()
  for (const { adminName, adminAccountId } of entries) {
    if (adminName) holders.set(adminName, (holders.get(adminName) ?? new Set()).add(adminAccountId))
  }
  return new Map(
    entries.map(({ adminName, adminEmail, adminAccountId }) => [
      adminAccountId,
      adminName && holders.get(adminName)!.size === 1 ? adminName : adminEmail,
    ]),
  )
}

export const subtitle = 'Everything an admin changed, newest first.'

export const loadFailedText = 'Could not load the activity. Check your connection and reload.'

export const formatNoActivity = (filtered: boolean) => (filtered ? 'No admin actions match.' : 'No admin actions yet.')

export const formatAdminChip = (name: string) => `Admin: ${name}`

export const formatTargetChip = (name: string) => `Target: ${name}`
