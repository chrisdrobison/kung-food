<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { formatDayInWords } from '@/shared/weekDates'

const maxLength = 100

const props = defineProps<{
  day: string
  /** What the field starts with. */
  initial: string
  /** Whether the meal was kept. */
  add: (title: string) => Promise<boolean>
  focusAfterClose?: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const formId = useId()
const title = ref('')
const error = ref<string | undefined>()
const working = ref(false)

watch(
  open,
  (now) => {
    if (!now) return
    title.value = props.initial
    error.value = undefined
  },
  { immediate: true },
)
watch(title, () => (error.value = undefined), { flush: 'sync' })

const findField = (content: HTMLElement) => content.querySelector<HTMLElement>('input')

async function submit() {
  if (working.value) return
  const typed = title.value.trim().replace(/\s+/g, ' ')
  if (!typed) error.value = 'Type what it is.'
  else if (typed.length > maxLength) error.value = `Keep it to ${maxLength} characters.`
  if (error.value) return
  working.value = true
  try {
    if (await props.add(typed)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" :title="`Something else on ${formatDayInWords(day)}`" :persistent="working" :focus-on-open="findField" :focus-after-close="focusAfterClose">
    <form :id="formId" data-plan-custom-form novalidate @submit.prevent="submit">
      <AppField v-model="title" label="What is it?" name="title" :error="error" autocomplete="off" />
    </form>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="open = false" />
      <AppButton type="submit" :form="formId" label="Plan it" :loading="working" data-plan-custom-confirm />
    </template>
  </AppDialog>
</template>
