<script setup lang="ts">
import PantryUseButtons from '@/features/pantry/PantryUseButtons.vue'
import PantryUseRows from '@/features/pantry/PantryUseRows.vue'
import type { PantryUseForm } from '@/features/pantry/usePantryUse'
import CookStage from './CookStage.vue'

defineProps<{ form: PantryUseForm; wide: boolean; animated: boolean }>()
const emit = defineEmits<{ close: [] }>()
</script>

<template>
  <CookStage content="left" :animated="animated">
    <h1 tabindex="-1" class="text-[2rem] outline-none lg:text-[3.25rem]" data-cook-heading>What is left?</h1>
    <p class="mt-1 mb-4 text-lg text-ink-muted">Changes your pantry.</p>
    <PantryUseRows :form="form" />
    <template #timers><slot name="timers" /></template>
    <template #foot>
      <div class="flex gap-3">
        <PantryUseButtons :form="form" :primary-first="wide" large @close="emit('close')" />
      </div>
    </template>
  </CookStage>
</template>
