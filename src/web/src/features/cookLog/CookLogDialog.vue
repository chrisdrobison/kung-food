<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import type { CookLogEntryDetail, CookLogPlannedMeal } from '@/api'
import PantryUseButtons from '@/features/pantry/PantryUseButtons.vue'
import PantryUseRows from '@/features/pantry/PantryUseRows.vue'
import { usePantryUse } from '@/features/pantry/usePantryUse'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import CookLogFields from './CookLogFields.vue'
import CookLogFoot from './CookLogFoot.vue'
import { useCookLogForm } from './useCookLogForm'

// `cookedOn`, `eaterIds` and `plannedMeal` are for recording a planned meal: they fill in the date and the eaters shown, and name the meal the entry answers.
const props = defineProps<{
  recipeId: string
  recipeTitle: string
  scale: string
  entry?: CookLogEntryDetail
  portal?: string
  cookedOn?: string
  eaterIds?: string[]
  plannedMeal?: CookLogPlannedMeal
  /** Answers that the meal was not cooked, and says whether that was kept. */
  skip?: () => Promise<boolean>
  focusAfterClose?: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ saved: [] }>()

const form = useCookLogForm(() => props)
const formId = useId()
const left = usePantryUse()
const asksWhatIsLeft = computed(() => left.drafts.length > 0)
const skipping = ref(false)

watch(
  open,
  (now) => {
    if (!now) return
    left.begin([])
    void form.prepare()
  },
  { immediate: true },
)

async function save() {
  const rows = await form.save(() => emit('saved'))
  if (!rows) return
  if (rows.length > 0) left.begin(rows)
  else open.value = false
}

async function notCooked() {
  skipping.value = true
  try {
    if (await props.skip!()) open.value = false
  } finally {
    skipping.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" :title="asksWhatIsLeft ? 'What is left?' : 'How was it?'" :description="asksWhatIsLeft ? 'Changes your pantry.' : recipeTitle" :portal="portal" :focus-after-close="focusAfterClose">
    <PantryUseRows v-if="asksWhatIsLeft" :form="left" />
    <CookLogFields v-else :model-value="form" :recipe-id="recipeId" :form-id="formId" @submit="save" />
    <template #foot>
      <PantryUseButtons v-if="asksWhatIsLeft" :form="left" @close="open = false" />
      <CookLogFoot v-else :form-id="formId" :working="form.working || skipping" :loading="form.loadingEaters" :skippable="!!skip" @cancel="open = false" @skip="notCooked" />
    </template>
  </AppSidePanel>
</template>
