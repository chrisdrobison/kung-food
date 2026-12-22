import { deleteAccountAsAdmin, deleteOwnAccount, getAccountDeletionPreview, getOwnAccountDeletionPreview } from '@/api'

/** The names of the households deleted with the account; the signed-in account's own when no id is given. */
export async function loadAccountDeletionPreview(accountId: string | null): Promise<string[]> {
  const { data } = accountId ? await getAccountDeletionPreview({ path: { id: accountId } }) : await getOwnAccountDeletionPreview()
  return data.households
}

export const deleteAccount = (accountId: string | null, email: string) =>
  accountId ? deleteAccountAsAdmin({ path: { id: accountId }, body: { email } }) : deleteOwnAccount({ body: { email } })
