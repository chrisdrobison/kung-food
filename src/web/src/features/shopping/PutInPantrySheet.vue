<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import type { PantryPlacement } from '@/api'
import PantryFoodChoices from '@/features/pantry/PantryFoodChoices.vue'
import type { PantryFood } from '@/features/pantry/pantryFoods'
import { usePantry } from '@/features/pantry/usePantry'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'

defineProps<{ foods: PantryFood[]; tooLong: number }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ done: [count: number] }>()

const { pantry, status, problem, load, stockFoods } = usePantry()
useErrorToast(() => (status.value === 'ready' ? problem.value : null))

// The location chosen last in the sheet outlives it, so a later food starts there.
const lastChosen = ref<string | undefined>(undefined)
const entries = ref<PantryPlacement[]>([])
const working = ref(false)

const locations = computed(() => pantry.value?.locations ?? [])

watch(
  open,
  async (now) => {
    if (!now) return
    problem.value = null
    await load()
  },
  { immediate: true },
)

async function confirm() {
  if (working.value) return
  const placed = entries.value
  working.value = true
  try {
    if (await stockFoods(placed)) {
      open.value = false
      emit('done', placed.length)
    }
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" title="Put in pantry">
    <p v-if="status === 'loading' || status === 'idle'" class="text-ink-muted">Loading the pantry…</p>
    <AppAlert v-else-if="status === 'failed'" data-pantry-put-problem>{{ problem }}</AppAlert>
    <p v-else-if="locations.length === 0" class="space-y-2" data-pantry-put-no-location>
      The pantry has no location yet.
      <RouterLink to="/pantry" class="inline-flex min-h-(--kf-target) items-center underline" @click="open = false">Add one in the pantry</RouterLink>
    </p>
    <form v-else class="space-y-3" novalidate @submit.prevent="confirm">
      <PantryFoodChoices v-model:entries="entries" :foods="foods" :locations="locations" :fallback="lastChosen" @choose="lastChosen = $event" />
      <p v-if="tooLong > 0" class="text-ink-muted" data-pantry-put-too-long>
        {{ tooLong === 1 ? '1 checked item has too long a name and is not offered.' : `${tooLong} checked items have too long a name and are not offered.` }}
      </p>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" data-pantry-put-cancel @click="open = false" />
        <AppButton type="submit" label="Put in pantry" :loading="working" :disabled="entries.length === 0" data-pantry-put-confirm />
      </div>
    </form>
  </AppSidePanel>
</template>
