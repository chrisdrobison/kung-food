<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'

defineProps<{ formId: string; working: boolean; loading: boolean }>()
const emit = defineEmits<{ cancel: [] }>()
</script>

<template>
  <AppButton type="submit" :form="formId" class="flex-1" label="Save" :loading="working" :disabled="loading" data-cook-log-save />
  <AppButton variant="secondary" label="Cancel" :disabled="working" data-cook-log-cancel @click="emit('cancel')" />
</template>
