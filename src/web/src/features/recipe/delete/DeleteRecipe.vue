<script setup lang="ts">
import { useRouter } from 'vue-router'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { leaveListNotice } from '../listNotice'
import { useDeleteRecipe, type DeleteTarget } from './useDeleteRecipe'

const props = defineProps<DeleteTarget & { title: string; offline?: boolean }>()

const router = useRouter()
const { open, working, problem, warning, ask, cancel, confirm } = useDeleteRecipe({
  recipeId: props.recipeId,
  edits: props.edits,
  kept: props.kept,
})

async function remove() {
  if (!(await confirm())) return
  leaveListNotice(`“${props.title}” was deleted.`)
  await router.replace({ name: 'recipes' })
}
</script>

<template>
  <span class="inline-flex flex-col items-end">
    <AppButton variant="quiet" label="Delete" :disabled="offline" :aria-describedby="offline ? 'delete-recipe-offline' : undefined" @click="ask" />
    <span v-if="offline" id="delete-recipe-offline" class="text-sm text-ink-muted">Deleting a recipe needs a connection.</span>
  </span>
  <AppDialog v-model:open="open" title="Delete this recipe?">
    <div class="space-y-3">
      <p data-delete-warning>{{ warning }}</p>
      <AppAlert v-if="problem">{{ problem }}</AppAlert>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
      <AppButton variant="danger" label="Delete recipe" :loading="working" @click="remove" />
    </template>
  </AppDialog>
</template>
