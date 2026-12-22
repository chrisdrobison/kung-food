<script setup lang="ts">
import { useRouter } from 'vue-router'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { useDeleteRecipe, type DeleteTarget } from './useDeleteRecipe'

const props = defineProps<DeleteTarget & { title: string }>()

const router = useRouter()
const toast = useAppToast()
const { open, working, problem, warning, ask, cancel, confirm } = useDeleteRecipe({
  recipeId: props.recipeId,
  edits: props.edits,
  kept: props.kept,
})
useErrorToast(problem)

defineExpose({ ask })

async function remove() {
  if (!(await confirm())) return
  toast.say(`“${props.title}” was deleted.`)
  await router.replace({ name: 'recipes' })
}
</script>

<template>
  <AppDialog v-model:open="open" title="Delete this recipe?">
    <div class="space-y-3">
      <p data-delete-warning>{{ warning }}</p>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
      <AppButton variant="danger" label="Delete recipe" :loading="working" @click="remove" />
    </template>
  </AppDialog>
</template>
