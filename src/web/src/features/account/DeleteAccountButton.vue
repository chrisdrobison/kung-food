<script setup lang="ts">
import { ref } from 'vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import DeleteAccountDialog from './DeleteAccountDialog.vue'
import { deleteAccountLabel } from './accountDeletionText'

defineProps<{ offline?: boolean }>()

const session = useSessionStore()
const open = ref(false)
</script>

<template>
  <div data-delete-account>
    <AppButton variant="quiet" class="text-tone-bad-ink" :label="deleteAccountLabel" :disabled="offline" data-delete-account-open @click="open = true" />
    <DeleteAccountDialog v-if="open && session.account" v-model:open="open" :email="session.account.email" />
  </div>
</template>
