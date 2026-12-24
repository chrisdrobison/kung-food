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
import { useAppToast } from '@/ui/useAppToast'
import { lastPlace } from './lastPlace'

const props = defineProps<{
  foods: PantryFood[]
  tooLong: number
  /** Empties the cart, and says whether it did. */
  emptyCart: () => Promise<boolean>
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const { pantry, status, problem, load, stockFoods } = usePantry()
const toast = useAppToast()

const entries = ref<PantryPlacement[]>([])
const working = ref(false)

const locations = computed(() => pantry.value?.locations ?? [])
const ready = computed(() => status.value === 'ready' && locations.value.length > 0)
const label = computed(() => {
  const count = entries.value.length
  if (count === 0) return 'Empty the cart'
  return count === 1 ? 'Put 1 thing away' : `Put ${count} things away`
})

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
    if (placed.length > 0 && !(await stockFoods(placed))) return
    if (!(await props.emptyCart())) return
    open.value = false
    if (placed.length > 0) toast.say(placed.length === 1 ? '1 thing is in the pantry.' : `${placed.length} things are in the pantry.`)
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" title="Put it away" beside :focus-after-close="focusAfterClose">
    <p v-if="status === 'loading' || status === 'idle'" class="text-ink-muted">Loading the pantry…</p>
    <AppAlert v-else-if="status === 'failed'" data-pantry-put-problem>{{ problem }}</AppAlert>
    <p v-else-if="locations.length === 0" class="space-y-2" data-pantry-put-no-location>
      The pantry has no location yet.
      <RouterLink to="/pantry" class="inline-flex min-h-(--kf-target) items-center underline" @click="open = false">Add one in the pantry</RouterLink>
    </p>
    <form v-else class="space-y-4" novalidate @submit.prevent="confirm">
      <PantryFoodChoices v-model:entries="entries" inline :foods="foods" :locations="locations" :fallback="lastPlace" @choose="lastPlace = $event" />
      <p v-if="tooLong > 0" class="text-ink-muted" data-pantry-put-too-long>
        {{ tooLong === 1 ? '1 checked item has too long a name and is not offered.' : `${tooLong} checked items have too long a name and are not offered.` }}
      </p>
      <p class="text-[0.9375rem] text-ink-muted">They go in as Have, and the cart is emptied.</p>
    </form>

    <template v-if="ready" #foot>
      <AppButton class="flex-1" :label="label" :loading="working" data-pantry-put-confirm @click="confirm" />
      <AppButton variant="secondary" label="Cancel" data-pantry-put-cancel @click="open = false" />
    </template>
  </AppSidePanel>
</template>
