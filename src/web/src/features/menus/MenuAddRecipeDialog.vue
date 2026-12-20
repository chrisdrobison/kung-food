<script setup lang="ts">
import { ref } from 'vue'
import type { Fraction } from '@/api'
import { pickerSearchMaxLength, useRecipePicker } from '@/features/recipe/useRecipePicker'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSearchField from '@/ui/AppSearchField.vue'

const props = defineProps<{
  /** Whether the recipe was kept. */
  add: (recipeId: string, scale: Fraction) => Promise<boolean>
  /** Recipes already on the menu, which a menu holds once. */
  onMenu: string[]
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const { draft, text, rows, loading, loadFailure } = useRecipePicker(open)
const working = ref(false)

async function choose(recipeId: string) {
  if (working.value) return
  working.value = true
  try {
    if (await props.add(recipeId, { numerator: 1, denominator: 1 })) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" title="Add a recipe">
    <div class="space-y-3" data-menu-add-dialog>
      <AppSearchField v-model="draft" label="Search recipes" :maxlength="pickerSearchMaxLength" data-menu-add-search @clear="draft = ''" />
      <AppAlert v-if="problem" data-menu-problem>{{ problem }}</AppAlert>
      <AppAlert v-if="loadFailure">{{ loadFailure.message }}</AppAlert>
      <p v-else-if="loading" class="text-ink-muted">Loading recipes…</p>
      <p v-else-if="text && rows.length === 0" class="text-ink-muted">No recipes match that search.</p>
      <ul v-else class="grid gap-2">
        <li v-for="recipe in rows" :key="recipe.id">
          <AppButton
            variant="secondary"
            class="w-full justify-start!"
            :label="recipe.title"
            :disabled="working || onMenu.includes(recipe.id)"
            :data-recipe-id="recipe.id"
            data-menu-add-result
            @click="choose(recipe.id)"
          />
        </li>
      </ul>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
    </template>
  </AppDialog>
</template>
