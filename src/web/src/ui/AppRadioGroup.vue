<script setup lang="ts">
import URadioGroup from '@nuxt/ui/components/RadioGroup.vue'
import AppIcon from './AppIcon.vue'

const model = defineModel<string>()

const props = defineProps<{
  label: string
  options: { label: string; value: string; description?: string }[]
  /** Cards in a row from 48rem, the chosen one tinted with a check in place of the round mark. */
  sideBySide?: boolean
}>()

const card = 'kf-focus-host min-h-(--kf-target) items-center has-data-[state=checked]:border-(--kf-link)'
const tile = 'relative flex-1 py-2.5 md:basis-0 has-data-[state=checked]:bg-accent-soft'
</script>

<template>
  <URadioGroup
    v-model="model"
    :items="options"
    :aria-label="label"
    orientation="vertical"
    variant="card"
    size="md"
    :ui="{
      fieldset: props.sideBySide ? 'flex-col gap-2.5 md:flex-row' : '',
      item: props.sideBySide ? `${card} ${tile}` : card,
      container: props.sideBySide ? 'sr-only' : '',
      wrapper: props.sideBySide ? 'ms-0 pe-6' : '',
      indicator: 'bg-(--kf-link)',
      label: 'cursor-pointer text-ink break-words',
    }"
  >
    <template v-if="sideBySide" #label="{ item }">
      {{ (item as { label: string }).label }}
      <AppIcon v-if="(item as { value: string }).value === model" name="lucide:check" class="absolute top-3 right-3 size-4.5 text-primary" aria-hidden="true" />
    </template>
  </URadioGroup>
</template>
