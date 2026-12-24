<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { useVerdictTones } from '@/features/recipe/useVerdictTones'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { VERDICT_NOTE_MAX_LENGTH } from './cookLog'
import type { CookLogForm, VerdictRow } from './useCookLogForm'
import VerdictPicker from './VerdictPicker.vue'

// `brief` leaves out the date and the scale, for a cook recorded as it ends: both are known then.
const props = defineProps<{ recipeId: string; formId: string; brief?: boolean }>()
const form = defineModel<CookLogForm>({ required: true })
const emit = defineEmits<{ submit: [] }>()

const readTone = useVerdictTones(props.recipeId, () => [...form.value.rows, ...form.value.others].map((row) => row.id))
const root = ref<HTMLFormElement | null>(null)
const otherOptions = computed(() => [{ label: 'Choose who', value: '' }, ...form.value.others.map((row) => ({ label: row.name, value: row.id }))])

async function addNote(row: VerdictRow) {
  row.noted = true
  await nextTick()
  root.value?.querySelector<HTMLInputElement>(`input[name="verdict-note-${row.id}"]`)?.focus()
}
</script>

<template>
  <form :id="formId" ref="root" class="@container space-y-5" data-cook-log-form novalidate @submit.prevent="emit('submit')">
    <AppField v-if="!brief" v-model="form.date" label="Date cooked" type="date" :max="form.today" name="cooked-on" :error="form.dateError" required @update:model-value="form.dateError = undefined" />
    <p v-if="form.loadingEaters" class="text-ink-muted">Loading the household…</p>
    <div v-for="row in form.rows" :key="row.id" class="space-y-2 @min-[34rem]:grid @min-[34rem]:grid-cols-[minmax(0,9rem)_minmax(0,1fr)] @min-[34rem]:items-center @min-[34rem]:gap-x-4 @min-[34rem]:space-y-0" :data-verdict-eater="row.id">
      <p class="flex min-w-0 items-center gap-2.5 text-[1.0625rem] font-semibold [overflow-wrap:anywhere]"><AppAvatar small class="size-7.5!" :name="row.name" :tone="readTone(row.id)" />{{ row.name }}</p>
      <VerdictPicker v-model="row.verdict" :name="row.name" />
      <template v-if="row.verdict !== ''">
        <AppField v-if="row.noted" v-model="row.note" class="@min-[34rem]:col-start-2 @min-[34rem]:mt-2" :label="`Note on ${row.name}'s verdict`" :name="`verdict-note-${row.id}`" autocomplete="off" :hint="`At most ${VERDICT_NOTE_MAX_LENGTH} characters`" />
        <button v-else type="button" class="@min-[34rem]:col-start-2 @min-[34rem]:justify-self-start inline-flex min-h-(--kf-hit) [.kf-night_&]:min-h-(--kf-target) cursor-pointer items-center rounded-sm text-sm font-semibold text-primary underline" :aria-label="`Add a note on ${row.name}'s verdict`" data-verdict-add-note @click="addNote(row)">Add a note</button>
      </template>
    </div>
    <AppSelect v-if="form.others.length > 0" v-model="form.addedEater" label="Add a verdict for someone else" :options="otherOptions" name="verdict-add-eater" data-verdict-add />
    <AppTextarea v-model="form.note" label="Note for next time" placeholder="What would you change?" name="cook-note" :rows="2" :error="form.noteError" @update:model-value="form.noteError = undefined" />
    <AppField v-if="!brief" v-model="form.scaleInput" label="Scale" name="cook-scale" inputmode="decimal" autocomplete="off" :error="form.scaleError" @update:model-value="form.scaleError = undefined" />
  </form>
</template>
