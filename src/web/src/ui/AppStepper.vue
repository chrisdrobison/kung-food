<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import AppIconButton from './AppIconButton.vue'

const props = defineProps<{
  /** The field's name, such as "Servings". */
  label: string
  /** What is counted, shown after the number. */
  unit: string
  value: string
  name: string
  fewerDisabled?: boolean
}>()
const emit = defineEmits<{ fewer: []; more: []; typed: [text: string]; commit: [text: string] }>()

const text = ref(props.value)
watch(
  () => props.value,
  (value) => (text.value = value),
)

function type(event: Event) {
  text.value = (event.target as HTMLInputElement).value
  emit('typed', text.value)
}

// What was typed gives way to the value it led to, or to the one before when it was refused.
async function commit() {
  emit('commit', text.value)
  await nextTick()
  text.value = props.value
}
</script>

<template>
  <div class="flex items-center rounded-md bg-surface ring ring-line ring-inset">
    <AppIconButton icon="lucide:minus" :label="`Fewer ${label.toLowerCase()}`" full :disabled="fewerDisabled" data-stepper-fewer @click="emit('fewer')" />
    <label class="flex min-h-(--kf-control) min-w-0 flex-1 cursor-text items-center justify-center gap-1.5 text-(length:--kf-field-text) font-semibold">
      <input
        type="number"
        inputmode="decimal"
        autocomplete="off"
        min="1"
        step="1"
        :name="name"
        :aria-label="label"
        :value="text"
        class="min-w-[2ch] shrink-0 [appearance:textfield] bg-transparent text-end tabular-nums [&::-webkit-inner-spin-button]:appearance-none [&::-webkit-outer-spin-button]:appearance-none"
        :style="{ width: `${text.length + 0.5}ch` }"
        @input="type"
        @change="commit"
      />
      <span class="truncate @max-[20rem]:hidden" aria-hidden="true" data-stepper-unit>{{ unit }}</span>
    </label>
    <AppIconButton icon="lucide:plus" :label="`More ${label.toLowerCase()}`" full data-stepper-more @click="emit('more')" />
  </div>
</template>
