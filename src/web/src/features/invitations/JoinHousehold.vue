<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { notUsable, tokenInHash } from '@/features/cookbookSharing/sharingWords'
import { failureMessage } from '@/features/cookbook/cookbookSource'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { failureOf } from '@/features/recipe/recipeSource'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { acceptToken } from './invitationsSource'
import { invitedHeading, invitedLine, joinPath } from './invitationWords'
import { pendingInvitation } from './pendingInvitation'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const household = useHouseholdStore()

const fromAddress = tokenInHash(route.hash)
if (fromAddress) pendingInvitation.keep(fromAddress)

const refusal = ref(pendingInvitation.read() === null)
const problem = ref<string | null>(null)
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
    await router.replace('/recipes')
    pendingInvitation.forget()
  } catch (error) {
    if (error instanceof ApiProblem && error.type === 'urn:kungfood:problem:invitation-not-usable') {
      pendingInvitation.forget()
      refusal.value = true
    } else problem.value = failureMessage(failureOf(error))
    await nextTick()
    heading.value?.focus()
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div class="space-y-4 p-4 md:p-6 sm:max-w-xl" data-invitation-page>
    <template v-if="refusal">
      <h1 ref="heading" tabindex="-1" class="text-2xl font-semibold outline-none" data-invitation-refusal>{{ notUsable }}</h1>
      <AppButton v-if="session.status === 'signedIn'" variant="secondary" label="Go to recipes" to="/recipes" />
      <AppButton v-else variant="secondary" label="Sign in" :to="{ path: '/sign-in' }" />
    </template>
    <template v-else>
      <h1 ref="heading" tabindex="-1" class="text-2xl font-semibold outline-none">{{ invitedHeading }}</h1>
      <AppAlert v-if="problem" data-invitation-problem>{{ problem }}</AppAlert>
      <AppButton v-if="session.status === 'signedIn'" label="Join" :loading="working" data-invitation-join @click="join" />
      <template v-else>
        <p>{{ invitedLine }}</p>
        <div class="flex flex-wrap gap-3">
          <AppButton label="Sign in" :to="{ path: '/sign-in', query: back }" />
          <AppButton variant="secondary" label="Create an account" :to="{ path: '/register', query: back }" />
        </div>
      </template>
    </template>
  </div>
</template>
