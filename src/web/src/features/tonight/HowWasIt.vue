<script setup lang="ts">
import { nextTick, onMounted, ref, watch } from 'vue'
import type { PantryUseRowDetail, PlannedMealDetail } from '@/api'
import { useCookLogForm } from '@/features/cookLog/useCookLogForm'
import VerdictPicker from '@/features/cookLog/VerdictPicker.vue'
import { formatScaleText } from '@/features/cookLog/cookLog'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppTextarea from '@/ui/AppTextarea.vue'

// Keyed by the meal, so a form is filled for one meal only.
const props = defineProps<{
  meal: PlannedMealDetail
  week: string
  /** The dish and the day, under the heading. */
  subtitle: string
  offline: boolean
  working: boolean
  readTone: (eaterId: string) => number
}>()
const emit = defineEmits<{ answered: [left: PantryUseRowDetail[]]; skip: [] }>()

const form = useCookLogForm(() => ({
  recipeId: props.meal.recipeId!,
  scale: formatScaleText(props.meal.scale),
  cookedOn: props.meal.day,
  eaterIds: props.meal.eaterIds,
  plannedMeal: { week: props.week, mealId: props.meal.id },
}))
const noting = ref(false)
const root = ref<HTMLElement | null>(null)

const readEaters = () => !props.offline && void form.prepare()
onMounted(readEaters)
watch(() => props.offline, readEaters)

async function addNote() {
  noting.value = true
  await nextTick()
  root.value?.querySelector<HTMLTextAreaElement>('textarea[name="how-note"]')?.focus()
}

async function save() {
  const left = await form.save(() => {})
  if (left) emit('answered', left)
}
</script>

<template>
  <section ref="root" aria-labelledby="tonight-how" data-how>
    <h2 id="tonight-how" tabindex="-1" class="text-[1.375rem] leading-tight font-bold outline-none" data-how-heading>How was it?</h2>
    <p class="mt-1 mb-3 text-[0.9375rem] break-words text-ink-muted">{{ subtitle }}</p>
    <ul>
      <li v-for="row in form.rows" :key="row.id" class="flex flex-wrap items-center justify-between gap-x-2 gap-y-1 border-t border-line py-1" data-how-eater>
        <span class="flex min-w-0 flex-1 basis-24 items-center gap-2">
          <AppAvatar small class="size-7!" :name="row.name" :tone="readTone(row.id)" />
          <span class="min-w-0">
            <span class="block truncate text-sm leading-tight font-semibold">{{ row.name }}</span>
            <span class="block text-[0.8125rem] leading-tight text-ink-muted">{{ row.verdict || 'No verdict' }}</span>
          </span>
        </span>
        <VerdictPicker v-model="row.verdict" compact :name="row.name" />
      </li>
    </ul>
    <div class="border-t border-line pt-3">
      <AppTextarea v-if="noting" v-model="form.note" class="mb-3" label="Note for next time" placeholder="What would you change?" name="how-note" :rows="2" :error="form.noteError" @update:model-value="form.noteError = undefined" />
      <div class="flex flex-wrap gap-2">
        <AppButton label="Save" :loading="form.working" :disabled="offline || working || form.loadingEaters" data-how-save @click="save" />
        <AppButton variant="secondary" label="Did not cook it" :disabled="offline || working || form.working" data-how-skip @click="emit('skip')" />
      </div>
      <button v-if="!noting" type="button" class="mt-1 inline-flex min-h-(--kf-hit) cursor-pointer items-center rounded-sm text-sm font-semibold text-primary underline" data-how-add-note @click="addNote">Add a note</button>
    </div>
  </section>
</template>
