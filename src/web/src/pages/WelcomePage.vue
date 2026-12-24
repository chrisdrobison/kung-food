<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import EntryPage from '@/features/session/EntryPage.vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'

const session = useSessionStore()
const household = useHouseholdStore()
const router = useRouter()

const title = computed(() => (session.account ? `Welcome, ${session.account.displayName}` : 'Welcome'))
const householdName = computed(() => household.households.find((h) => h.id === household.householdId)?.name)

// Without the name the page still works; only the line about the household is left out.
onMounted(() => void household.refresh().catch(() => undefined))
</script>

<template>
  <EntryPage>
    <h1 class="text-title font-semibold">{{ title }}</h1>
    <p v-if="householdName" class="text-[1.0625rem]">{{ householdName }} is ready.</p>
    <div class="flex flex-col gap-3">
      <AppButton class="w-full" label="Add your first recipe" @click="router.replace('/recipes')" />
      <AppButton class="w-full" variant="secondary" label="Look around" @click="router.replace('/')" />
    </div>
  </EntryPage>
</template>
