<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import type { RecipeCookbooksState } from './useRecipeCookbooks'

const cookbooks = defineModel<RecipeCookbooksState>({ required: true })
</script>

<template>
  <AppDialog v-model:open="cookbooks.open" title="Cookbooks">
    <div class="space-y-3" data-recipe-cookbooks-panel>
      <ul v-if="cookbooks.all.length > 0" class="grid">
        <li v-for="cookbook in cookbooks.all" :key="cookbook.id">
          <AppCheckbox :model-value="cookbooks.held.has(cookbook.id)" :label="cookbook.name" data-cookbook-tick @update:model-value="cookbooks.toggle(cookbook, $event)" />
        </li>
      </ul>
      <div class="flex items-end gap-2">
        <div class="min-w-0 flex-1">
          <AppField v-model="cookbooks.newName" label="New cookbook…" name="new-cookbook-name" autocomplete="off" :error="cookbooks.nameError" @keydown.enter.prevent="cookbooks.create" />
        </div>
        <AppButton variant="secondary" label="Create" :loading="cookbooks.busy === 'new'" data-cookbook-create @click="cookbooks.create" />
      </div>
      <p role="status" class="text-sm text-ink-muted" data-recipe-cookbooks-status>{{ cookbooks.status }}</p>
    </div>
    <template #actions>
      <AppButton label="Done" @click="cookbooks.open = false" />
    </template>
  </AppDialog>
</template>
