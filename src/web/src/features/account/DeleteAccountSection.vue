<script setup lang="ts">
import { ref } from 'vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import AccountSection from './AccountSection.vue'
import DeleteAccountDialog from './DeleteAccountDialog.vue'
import { deleteAccountLabel, sectionText, sectionTitle } from './accountDeletionText'

defineProps<{ offline?: boolean }>()

const session = useSessionStore()
const open = ref(false)
</script>

<template>
  <AccountSection id="delete-account" :title="sectionTitle" data-delete-account>
    <div class="flex min-h-(--kf-row) flex-wrap items-center justify-between gap-3">
      <p class="min-w-0 flex-1 basis-56 text-ink-muted">{{ sectionText }}</p>
      <AppButton variant="danger" :label="deleteAccountLabel" :disabled="offline" data-delete-account-open @click="open = true" />
    </div>
    <DeleteAccountDialog v-if="open && session.account" v-model:open="open" :email="session.account.email" />
  </AccountSection>
</template>
