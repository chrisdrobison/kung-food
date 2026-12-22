import { ref } from 'vue'
import type { HouseholdDeletionNotice } from '@/api'
import { dismissDeletionNotice, loadDeletionNotices } from './householdDeletionSource'

/** The households an owner deleted that the signed-in account has not yet dismissed. */
export function useHouseholdDeletionNotices() {
  const notices = ref<HouseholdDeletionNotice[]>([])

  /** Loads the notices; offline or refused leaves none. */
  async function load() {
    try {
      notices.value = await loadDeletionNotices()
    } catch {
      notices.value = []
    }
  }

  async function dismiss(id: string) {
    try {
      await dismissDeletionNotice(id)
      notices.value = notices.value.filter((n) => n.id !== id)
    } catch {
      // The notice stays, and can be dismissed again.
    }
  }

  return { notices, load, dismiss }
}
