<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'

// Asks before a meal that has leftovers goes, naming the days that go with it.
defineProps<{ title: string; days: string[]; confirmLabel: string; confirmHook: 'data-swap-confirm-yes' | 'data-plan-remove-confirm-yes' }>()
const emit = defineEmits<{ keep: []; confirm: [] }>()
</script>

<template>
  <AppDialog :open="true" :title="title" @update:open="(now) => !now && emit('keep')">
    <p :data-plan-remove-confirm="confirmHook === 'data-plan-remove-confirm-yes' ? '' : undefined">
      {{ days.length === 1 ? 'Its 1 leftover goes' : `Its ${days.length} leftovers go` }} with it: {{ days.join(', ') }}.
    </p>
    <template #actions>
      <AppButton variant="secondary" label="Keep it" @click="emit('keep')" />
      <AppButton :label="confirmLabel" v-bind="{ [confirmHook]: '' }" @click="emit('confirm')" />
    </template>
  </AppDialog>
</template>
