<script setup lang="ts">
import AppIconButton from '@/ui/AppIconButton.vue'
import SaveCopySwap from './SaveCopySwap.vue'

/** A card's +, which saves a copy of the recipe, and the tick that opens the copy once there is one. */
defineProps<{ title: string; copyId: string | null; saving: boolean; save: () => Promise<unknown> }>()
</script>

<template>
  <SaveCopySwap :copy-id="copyId" :saving="saving" :save="save">
    <template #default="{ press }">
      <AppIconButton
        v-if="copyId"
        variant="secondary"
        icon="lucide:check"
        class="rounded-full"
        :label="`Open your copy of ${title}`"
        :to="`/recipes/${copyId}`"
        data-recipe-saved
      />
      <AppIconButton
        v-else
        variant="secondary"
        icon="lucide:plus"
        class="rounded-full"
        :label="`Save ${title} to your recipes`"
        :loading="saving"
        data-recipe-save
        @click="press"
      />
    </template>
  </SaveCopySwap>
</template>
