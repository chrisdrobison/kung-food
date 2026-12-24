<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { notUsable, readTokenFromHash } from '@/features/cookbookSharing/sharingText'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import EntryPage from '@/features/session/EntryPage.vue'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppButton from '@/ui/AppButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { acceptToken } from './invitationsSource'
import { invitedHeading, invitedLine, joinPath } from './invitationText'
import { pendingInvitation } from './pendingInvitation'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const household = useHouseholdStore()

const fromAddress = readTokenFromHash(route.hash)
if (fromAddress) pendingInvitation.keep(fromAddress)

const refusal = ref(pendingInvitation.read() === null)
const problem = ref<string | null>(null)
useErrorToast(problem)
const working = ref(false)
const heading = ref<HTMLElement | null>(null)
const back = { redirect: joinPath }

onMounted(async () => {
  if (fromAddress) await router.replace({ path: route.path, query: route.query })
  await nextTick()
  heading.value?.focus()
})

async function join() {
  const token = pendingInvitation.read()
  if (!token || working.value) return
  working.value = true
  problem.value = null
  try {
    const joined = await acceptToken(token)
    await household.refresh()
    await household.choose(joined.id)
    await router.replace('/')
    pendingInvitation.forget()
  } catch (error) {
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:invitation-not-usable') {
      pendingInvitation.forget()
      refusal.value = true
    } else problem.value = getFailureMessage(toFailure(error))
    await nextTick()
    heading.value?.focus()
  } finally {
    working.value = false
  }
}
</script>

<template>
  <EntryPage>
    <div class="flex flex-col gap-5 lg:gap-6" data-invitation-page>
      <template v-if="refusal">
        <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none" data-invitation-refusal>{{ notUsable }}</h1>
        <AppButton v-if="session.status === 'signedIn'" class="w-full" variant="secondary" label="Go to recipes" to="/recipes" />
        <AppButton v-else class="w-full" variant="secondary" label="Sign in" :to="{ path: '/sign-in' }" />
      </template>
      <template v-else>
        <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none">{{ invitedHeading }}</h1>
        <p class="text-[1.0625rem]">{{ invitedLine }}</p>
        <AppButton v-if="session.status === 'signedIn'" class="w-full" label="Join" :loading="working" data-invitation-join @click="join" />
        <div v-else class="flex flex-col gap-3">
          <AppButton class="w-full" label="Create an account" :to="{ path: '/register', query: back }" />
          <AppButton class="w-full" variant="secondary" label="I have an account" :to="{ path: '/sign-in', query: back }" />
        </div>
      </template>
    </div>
  </EntryPage>
</template>
