<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import { ApiProblem } from '@/api'
import BaoMark from '@/layout/BaoMark.vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSelect from '@/ui/AppSelect.vue'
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

const chosen = ref<string | null>(null)
/** The households the cookbook can be put on a shelf of; the one chosen stays, so a refusal does not move the choice. */
const open = computed(() => household.households.filter((h) => !h.suspended || h.id === chosen.value))
const choosable = computed(() => open.value.length > 1)
const already = ref<string | null>(null)
const unread = ref(false)
/** Refusals that are about the household chosen, not about the link. */
const aboutHousehold = ['urn:kungfood:problem:cookbook-already-yours', 'urn:kungfood:problem:household-suspended']

/** Shows why joining failed; a refused link is discarded, one that got no answer or a server error can be retried. */
function handleJoinFailure(error: unknown) {
  const failure = toFailure(error)
  // Another of the account's households can still take the cookbook, so the link is kept.
  if (choosable.value && error instanceof ApiProblem && aboutHousehold.includes(error.type ?? '')) already.value = failure.message
  else if (failure.kind === 'unreachable' || (error instanceof ApiProblem && error.status >= 500)) problem.value = getFailureMessage(failure)
  else refusal.value = getFailureMessage(failure)
}

/** Reads the account's households; nothing is offered until they are known. */
async function readHouseholds() {
  unread.value = false
  problem.value = null
  try {
    await household.resolve()
    // Started without reaching the server, only the household kept on the device is known.
    if (household.households.length === 0) await household.refresh()
    chosen.value = household.householdId
  } catch (error) {
    unread.value = true
    handleJoinFailure(error)
  }
}

onMounted(async () => {
  if (token) await readHouseholds()
  await nextTick()
  heading.value?.focus()
})

async function add() {
  const householdId = chosen.value
  if (!token || !householdId || working.value) return
  working.value = true
  problem.value = null
  already.value = null
  try {
    const added = await acceptLink(token, householdId)
    await household.choose(householdId)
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
  <div class="flex min-h-[86dvh] flex-col items-center justify-center gap-6 px-5 py-7 text-center" data-cookbook-join-page>
    <span aria-hidden="true" class="relative flex aspect-[3/4] w-40 items-center justify-center overflow-hidden rounded-[5px_12px_12px_5px] bg-bar shadow-xl sm:w-50" data-closed-book>
      <BaoMark class="size-24! sm:size-28!" />
      <span class="absolute inset-y-0 left-0 w-3 border-r border-white/20 bg-black/20" />
    </span>
    <template v-if="refusal">
      <h1 ref="heading" tabindex="-1" class="max-w-120 text-[1.75rem] leading-[1.15] font-extrabold outline-none [overflow-wrap:anywhere]" data-cookbook-join-refusal>{{ refusal }}</h1>
      <AppButton variant="secondary" label="All cookbooks" to="/cookbooks" data-cookbook-join-back />
    </template>
    <template v-else>
      <h1 ref="heading" tabindex="-1" class="max-w-120 text-[2rem] leading-[1.12] font-extrabold tracking-[-0.025em] outline-none sm:text-[2.625rem]">Someone shared a cookbook with you</h1>
      <AppAlert v-if="already" class="max-w-120" data-cookbook-join-already>{{ already }}</AppAlert>
      <AppSelect v-if="choosable && chosen" v-model="chosen" class="w-full max-w-80 text-left" label="Household" :options="open.map((h) => ({ label: h.name, value: h.id }))" :disabled="working" data-cookbook-join-household @update:model-value="already = null" />
      <AppButton v-if="chosen" label="Put it on your shelf" :loading="working" data-cookbook-join @click="add" />
      <AppButton v-else-if="unread" variant="secondary" label="Try again" data-cookbook-join-retry @click="readHouseholds" />
    </template>
  </div>
</template>
