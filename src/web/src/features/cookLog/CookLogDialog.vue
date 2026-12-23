<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import type { CookLogEntryDetail, CookLogPlannedMeal, PantryUseRowDetail } from '@/api'
import PantryUseStep from '@/features/pantry/PantryUseStep.vue'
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
const useRows = ref<PantryUseRowDetail[]>([])
const skipping = ref(false)

watch(
  open,
  (now) => {
    if (!now) return
    useRows.value = []
    void form.prepare()
  },
  { immediate: true },
)

async function save() {
  const left = await form.save(() => emit('saved'))
  if (!left) return
  if (left.length > 0) useRows.value = left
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
  <AppSidePanel v-model:open="open" :title="useRows.length > 0 ? 'What is left?' : 'How was it?'" :description="useRows.length > 0 ? undefined : recipeTitle" :portal="portal" :focus-after-close="focusAfterClose">
    <PantryUseStep v-if="useRows.length > 0" :rows="useRows" :portal="portal" @close="open = false" />
    <CookLogFields v-else :model-value="form" :recipe-id="recipeId" :form-id="formId" @submit="save" />
    <template v-if="useRows.length === 0" #foot>
      <CookLogFoot :form-id="formId" :working="form.working || skipping" :loading="form.loadingEaters" :skippable="!!skip" @cancel="open = false" @skip="notCooked" />
    </template>
  </AppSidePanel>
</template>
