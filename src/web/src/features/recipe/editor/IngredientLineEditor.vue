<script setup lang="ts">
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppSelect from '@/ui/AppSelect.vue'
import type { LineDraft, RecipeEditor } from './recipeEditor'
import { unitOptions } from './unitOptions'

defineProps<{
  editor: RecipeEditor
  line: LineDraft
  path: string
  label: string
  groupLabel: string
  errors: Record<string, string>
}>()

defineEmits<{ enter: []; remove: [] }>()
</script>

<template>
  <li class="space-y-3 rounded-lg border border-line bg-surface p-3">
    <AppField
      :label="label"
      :model-value="line.text"
      :name="`${path}.text`"
      :error="errors[`${path}.text`]"
      autocomplete="off"
      @update:model-value="editor.setLineText(line, $event)"
      @keydown.enter.prevent="$emit('enter')"
    />
    <div v-if="line.readable" role="group" :aria-label="`Parts of ${label}`" class="grid grid-cols-2 gap-2 sm:grid-cols-4">
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Quantity"
          :model-value="line.chips.quantity"
          :name="`${path}.quantity`"
          :error="errors[`${path}.quantity`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'quantity', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppSelect
          label="Unit"
          :options="unitOptions"
          :model-value="line.chips.unit"
          :name="`${path}.unit`"
          :error="errors[`${path}.unit`]"
          @update:model-value="editor.setChip(line, 'unit', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Food"
          :model-value="line.chips.food"
          :name="`${path}.food`"
          :error="errors[`${path}.food`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'food', $event)"
        />
      </div>
      <div data-chip class="rounded-lg bg-sunken p-2">
        <AppField
          compact
          label="Note"
          :model-value="line.chips.note"
          :name="`${path}.note`"
          :error="errors[`${path}.note`]"
          autocomplete="off"
          @update:model-value="editor.setChip(line, 'note', $event)"
        />
      </div>
    </div>
    <p v-else-if="line.text.trim()" class="text-ink-muted">This line was not read as an ingredient. It is saved as typed.</p>
    <AppAlert v-if="line.replaced" tone="caution">
      You changed the text, so its parts were read again and your corrections were replaced.
    </AppAlert>
    <AppButton variant="quiet" label="Remove" :aria-label="`Remove ${label} of ${groupLabel}`" @click="$emit('remove')" />
  </li>
</template>
