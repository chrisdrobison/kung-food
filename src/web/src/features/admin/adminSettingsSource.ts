import { getAdminSettings, setAdminSettings } from '@/api'

export type AdminSettingsValues = { modelBudgetUsd: number; storageQuotaMb: number | null }

export async function loadAdminSettings(): Promise<AdminSettingsValues> {
  const { modelBudgetUsd, storageQuotaMb } = (await getAdminSettings()).data
  return { modelBudgetUsd: Number(modelBudgetUsd), storageQuotaMb: storageQuotaMb === null || storageQuotaMb === undefined ? null : Number(storageQuotaMb) }
}

export async function saveAdminSettings(settings: AdminSettingsValues): Promise<void> {
  await setAdminSettings({ body: settings })
}
