import { grantAdmin, revokeAdmin } from '@/api'

export async function changeAdmin(mode: 'grant' | 'revoke', accountId: string): Promise<void> {
  await (mode === 'grant' ? grantAdmin : revokeAdmin)({ path: { id: accountId } })
}
