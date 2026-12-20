import { getAdminSettings, setAdminSettings } from '@/api'

export async function loadModelBudget(): Promise<number> {
  return Number((await getAdminSettings()).data.modelBudgetUsd)
}

export async function saveModelBudget(usd: number): Promise<void> {
  await setAdminSettings({ body: { modelBudgetUsd: usd } })
}
