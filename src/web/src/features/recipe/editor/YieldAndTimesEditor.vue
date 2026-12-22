<script setup lang="ts">
import AppField from '@/ui/AppField.vue'
import type { RecipeEditor } from './recipeEditor'

defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()
</script>

<template>
  <div class="@container" data-yield-and-times>
    <div class="grid grid-cols-3 items-start gap-3 @3xl:grid-cols-6">
      <AppField
        label="Servings"
        name="yield.amount"
        autocomplete="off"
        :model-value="editor.draft.yield.amount"
        :error="errors['yield.amount']"
        @update:model-value="editor.set(editor.draft.yield, 'amount', $event)"
      />
      <AppField
        label="Up to (optional)"
        name="yield.amountTo"
        autocomplete="off"
        :model-value="editor.draft.yield.amountTo"
        :error="errors['yield.amountTo']"
        @update:model-value="editor.set(editor.draft.yield, 'amountTo', $event)"
      />
      <AppField
        label="Unit (optional)"
        placeholder="servings"
        name="yield.unit"
        autocomplete="off"
        :model-value="editor.draft.yield.unit"
        :error="errors['yield.unit']"
        @update:model-value="editor.set(editor.draft.yield, 'unit', $event)"
      />
      <AppField
        label="Prep, minutes"
        name="prepMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.prepMinutes"
        :error="errors.prepMinutes"
        @update:model-value="editor.set(editor.draft, 'prepMinutes', String($event))"
      />
      <AppField
        label="Cook, minutes"
        name="cookMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.cookMinutes"
        :error="errors.cookMinutes"
        @update:model-value="editor.set(editor.draft, 'cookMinutes', String($event))"
      />
      <AppField
        label="Total, minutes"
        name="totalMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.totalMinutes"
        :error="errors.totalMinutes"
        @update:model-value="editor.set(editor.draft, 'totalMinutes', String($event))"
      />
    </div>
  </div>
</template>
