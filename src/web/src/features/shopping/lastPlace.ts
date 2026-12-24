import { ref } from 'vue'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { onOfflineCleared } from '@/features/offline/offlineStore'

/** The pantry location chosen or used last, where a food not held anywhere starts. */
export const lastPlace = ref<string | undefined>(undefined)

const forgetPlace = () => (lastPlace.value = undefined)
onOfflineCleared(forgetPlace)
onHouseholdChanged(forgetPlace)
