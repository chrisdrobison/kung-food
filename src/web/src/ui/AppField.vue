<script setup lang="ts">
import UFormField from '@nuxt/ui/components/FormField.vue'
import UInput from '@nuxt/ui/components/Input.vue'
import { computed, ref } from 'vue'
import AppIcon from './AppIcon.vue'
import type { AppIconName } from './icons'

const model = defineModel<string>({ default: '' })

const props = withDefaults(
  defineProps<{
    label: string
    /** Keeps the label as the field's name but draws no text; for a field in a row whose place says what it is. */
    hideLabel?: boolean
    /** An icon inside the input at its start. */
    icon?: AppIconName
    placeholder?: string
    /** Classes for the input itself, such as `font-semibold`. */
    inputClass?: string
    hint?: string
    error?: string
    required?: boolean
    type?: 'text' | 'email' | 'password' | 'number' | 'search' | 'tel' | 'url' | 'date' | 'time'
    disabled?: boolean
    readonly?: boolean
    autocomplete?: string
    name?: string
    dataTestid?: string
    min?: number | string
    max?: number | string
    step?: number
    inputmode?: 'numeric' | 'decimal'
    inputAttrs?: Record<string, string>
    /** A unit shown inside the input at its end, such as `g`. */
    suffix?: string
    /** A unit shown inside the input at its start, such as `$`; not with `icon`. */
    prefix?: string
    /** Only a line under the value, with a small label: for a field written on a page. */
    underline?: boolean
  }>(),
  { type: 'text' },
)

const revealed = ref(false)
const inputType = computed(() => (props.type === 'password' && revealed.value ? 'text' : props.type))
</script>

<template>
  <UFormField :label="label" :hint="hint" :error="error" :required="required" :ui="{ label: hideLabel ? 'sr-only' : underline ? 'block flex-1 text-sm font-normal text-ink-muted' : 'block flex-1 pb-1', container: 'mt-0' }">
    <UInput
      v-model="model"
      :type="inputType"
      :required="required"
      :disabled="disabled"
      :readonly="readonly"
      :autocomplete="autocomplete"
      :name="name"
      :placeholder="placeholder"
      :data-testid="dataTestid"
      :min="min"
      :max="max"
      :step="step"
      :inputmode="inputmode"
      v-bind="inputAttrs"
      :icon="icon"
      :variant="underline ? 'none' : 'outline'"
      size="md"
      class="w-full"
      :ui="{ trailing: type === 'password' ? 'pe-1' : '', base: [type === 'password' ? 'pe-13' : '', hideLabel ? 'min-h-[max(var(--kf-control),var(--kf-hit))]' : 'min-h-(--kf-control)', underline ? 'min-h-11 rounded-none border-b border-line-strong px-0 text-lg font-semibold md:text-lg' : 'px-(--kf-px) text-(length:--kf-field-text) md:text-(length:--kf-field-text)', icon ? 'ps-11' : '', prefix ? 'ps-8' : '', inputClass], leadingIcon: 'size-(--kf-icon)' }"
    >
      <template v-if="prefix" #leading
        ><span class="text-ink-muted" aria-hidden="true" data-field-prefix>{{ prefix }}</span></template
      >
      <template v-if="type === 'password'" #trailing>
        <button
          type="button"
          class="flex size-[max(2.25rem,var(--kf-hit))] cursor-pointer items-center justify-center rounded-md text-ink-muted"
          :aria-label="revealed ? 'Hide password' : 'Show password'"
          @mousedown.prevent
          @click="revealed = !revealed"
        >
          <AppIcon :name="revealed ? 'lucide:eye-off' : 'lucide:eye'" class="size-5" aria-hidden="true" />
        </button>
      </template>
      <template v-else-if="suffix" #trailing
        ><span class="text-ink-muted" aria-hidden="true" data-field-suffix>{{ suffix }}</span></template
      >
    </UInput>
  </UFormField>
</template>
