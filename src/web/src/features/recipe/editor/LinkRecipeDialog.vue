<script setup lang="ts">
import AppDialog from '@/ui/AppDialog.vue'
import LinkRecipePicker from './LinkRecipePicker.vue'
import type { SubRecipe } from './recipeEditor'

defineProps<{ excludeId?: string }>()
const open = defineModel<boolean>('open', { default: false })
const emit = defineEmits<{ choose: [recipe: SubRecipe] }>()

function choose(recipe: SubRecipe) {
  emit('choose', recipe)
  open.value = false
}
</script>

<template>
  <AppDialog v-model:open="open" title="Link a recipe">
    <LinkRecipePicker :exclude-id="excludeId" @choose="choose" />
  </AppDialog>
</template>
