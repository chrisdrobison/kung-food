<script setup lang="ts">
import { computed } from 'vue'
import type { Ratio } from '@/kitchen'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { readServings, servingsInputText, stepServings } from './servings'

const props = defineProps<{ label: string; servings: Ratio }>()
const emit = defineEmits<{ set: [servings: Ratio] }>()

const text = computed(() => servingsInputText(props.servings))
const fewer = computed(() => stepServings(props.servings, -1))
const more = computed(() => stepServings(props.servings, 1))

// A whole number applies as it is typed; anything else waits until the field is left.
function typed(value: string | number) {
  const typed = String(value)
  if (!/^\d+$/.test(typed.trim())) return
  const servings = readServings(typed)
  if (servings) emit('set', servings)
}

function committed(event: Event) {
  const field = event.target as HTMLInputElement
  const servings = readServings(field.value)
  if (servings) emit('set', servings)
  else field.value = text.value
}
</script>

<template>
  <div class="flex items-end gap-2" data-servings>
    <AppButton
      variant="secondary"
      label="−"
      :aria-label="`Fewer ${label.toLowerCase()}`"
      :disabled="fewer === null"
      data-servings-fewer
      @click="fewer && emit('set', fewer)"
    />
    <AppField
      class="min-w-0 flex-1"
      :label="label"
      type="number"
      name="servings"
      data-testid="servings"
      :min="1"
      :step="1"
      inputmode="decimal"
      autocomplete="off"
      compact
      :model-value="text"
      @update:model-value="typed"
      @change="committed"
    />
    <AppButton
      variant="secondary"
      label="+"
      :aria-label="`More ${label.toLowerCase()}`"
      data-servings-more
      @click="more && emit('set', more)"
    />
  </div>
</template>
