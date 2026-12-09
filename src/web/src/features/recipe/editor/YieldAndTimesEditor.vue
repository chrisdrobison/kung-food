<script setup lang="ts">
import AppField from '@/ui/AppField.vue'
import type { RecipeEditor } from './recipeEditor'

defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()
</script>

<template>
  <section class="space-y-3" aria-labelledby="editor-yield" data-yield-and-times>
    <h2 id="editor-yield" class="text-lg font-semibold">Yield and times</h2>
    <div class="grid gap-3 sm:grid-cols-3">
      <AppField
        label="Amount"
        name="yield.amount"
        hint="Such as 6 or 1 1/2"
        autocomplete="off"
        :model-value="editor.draft.yield.amount"
        :error="errors['yield.amount']"
        @update:model-value="editor.set(editor.draft.yield, 'amount', $event)"
      />
      <AppField
        label="To (optional)"
        name="yield.amountTo"
        hint="For 4 to 6, enter 6"
        autocomplete="off"
        :model-value="editor.draft.yield.amountTo"
        :error="errors['yield.amountTo']"
        @update:model-value="editor.set(editor.draft.yield, 'amountTo', $event)"
      />
      <AppField
        label="What it makes"
        name="yield.unit"
        hint="Such as servings or cookies"
        autocomplete="off"
        :model-value="editor.draft.yield.unit"
        :error="errors['yield.unit']"
        @update:model-value="editor.set(editor.draft.yield, 'unit', $event)"
      />
    </div>
    <div class="grid gap-3 sm:grid-cols-3">
      <AppField
        label="Prep time (minutes)"
        name="prepMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.prepMinutes"
        :error="errors.prepMinutes"
        @update:model-value="editor.set(editor.draft, 'prepMinutes', String($event))"
      />
      <AppField
        label="Cook time (minutes)"
        name="cookMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.cookMinutes"
        :error="errors.cookMinutes"
        @update:model-value="editor.set(editor.draft, 'cookMinutes', String($event))"
      />
      <AppField
        label="Total time (minutes)"
        name="totalMinutes"
        type="number"
        autocomplete="off"
        :model-value="editor.draft.totalMinutes"
        :error="errors.totalMinutes"
        @update:model-value="editor.set(editor.draft, 'totalMinutes', String($event))"
      />
    </div>
  </section>
</template>
