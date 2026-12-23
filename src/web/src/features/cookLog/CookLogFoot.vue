<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'

// With `skippable`, "Did not cook it" is in the place of Cancel.
defineProps<{ formId: string; working: boolean; loading: boolean; skippable?: boolean }>()
const emit = defineEmits<{ cancel: []; skip: [] }>()
</script>

<template>
  <AppButton type="submit" :form="formId" class="flex-1" label="Save" :loading="working" :disabled="loading" data-cook-log-save />
  <AppButton v-if="skippable" variant="secondary" label="Did not cook it" :disabled="working" data-cook-log-skip @click="emit('skip')" />
  <AppButton v-else variant="secondary" label="Cancel" :disabled="working" data-cook-log-cancel @click="emit('cancel')" />
</template>
