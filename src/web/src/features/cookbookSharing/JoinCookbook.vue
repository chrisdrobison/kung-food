<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { acceptLink } from './cookbookSharingSource'
import { notUsable, readTokenFromHash } from './sharingText'

const route = useRoute()
const router = useRouter()
const household = useHouseholdStore()

const token = readTokenFromHash(route.hash)
const refusal = ref<string | null>(token ? null : notUsable)
const problem = ref<string | null>(null)
useErrorToast(problem)
const working = ref(false)
const heading = ref<HTMLElement | null>(null)

const householdName = computed(() => household.households.find((h) => h.id === household.householdId)?.name ?? null)

/** Shows why joining failed; a refused link is discarded, an unreached one can be retried. */
function handleJoinFailure(error: unknown) {
  const failure = toFailure(error)
  if (failure.kind === 'unreachable') problem.value = getFailureMessage(failure)
  else refusal.value = getFailureMessage(failure)
}

onMounted(async () => {
  if (token) {
    try {
      await household.resolve()
    } catch (error) {
      handleJoinFailure(error)
    }
  }
  await nextTick()
  heading.value?.focus()
})

async function add() {
  if (!token || working.value) return
  working.value = true
  problem.value = null
  try {
    const added = await acceptLink(token)
    await router.replace(`/cookbooks/shared/${added.id}`)
  } catch (error) {
    handleJoinFailure(error)
    await nextTick()
    heading.value?.focus()
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div class="space-y-4 p-4 md:p-6 sm:max-w-xl" data-cookbook-join-page>
    <template v-if="refusal">
      <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none" data-cookbook-join-refusal>{{ refusal }}</h1>
      <AppButton variant="secondary" label="All cookbooks" to="/cookbooks" data-cookbook-join-back />
    </template>
    <template v-else>
      <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none">A cookbook was shared with you.</h1>
      <AppButton v-if="householdName" :label="`Add to ${householdName}`" :loading="working" data-cookbook-join @click="add" />
    </template>
  </div>
</template>
