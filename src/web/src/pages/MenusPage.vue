<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import type { NewMenu } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import MenuCard from '@/features/menus/MenuCard.vue'
import MenuFormPanel from '@/features/menus/MenuFormPanel.vue'
import { makeMenu, toFailure } from '@/features/menus/menuSource'
import { formatPastDay, needsConnection, splitMenus } from '@/features/menus/menus'
import { useMenuList } from '@/features/menus/useMenus'
import { getTodayDate } from '@/features/planning/weekDates'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { useMediaQuery } from '@/ui/useMediaQuery'

const router = useRouter()
const online = useOnline()
const wide = useMediaQuery('(min-width: 64rem)')
const beside = useMediaQuery('(min-width: 80rem)')
const { status, data: menus, failure, retry } = useMenuList()
const creating = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)
const today = getTodayDate()

const groups = computed(() => splitMenus(menus.value ?? [], today))

function openForm() {
  problem.value = null
  creating.value = true
}

async function create(menu: NewMenu) {
  problem.value = null
  try {
    const made = await makeMenu(menu)
    await router.push(`/menus/${made.id}`)
    return true
  } catch (error) {
    problem.value = toFailure(error).message
    return false
  }
}
</script>

<template>
  <div class="px-4 pt-2 pb-8 md:px-6 lg:px-10 lg:pt-9" data-menus-page>
    <div class="flex items-center gap-1 lg:gap-4">
      <RouterLink v-if="!wide" to="/plan" class="-ml-2 inline-flex min-h-(--kf-target) min-w-(--kf-target) items-center justify-center text-ink" aria-label="Back to the plan" data-menus-back>
        <AppIcon name="lucide:chevron-left" class="size-6" aria-hidden="true" />
      </RouterLink>
      <h1 class="mr-auto text-[2rem] leading-[1.12] font-extrabold tracking-[-0.025em] lg:text-[2.875rem]">Menus</h1>
      <AppButton v-if="wide" icon="lucide:plus" label="New menu" :disabled="!online" data-new-menu @click="openForm" />
      <AppIconButton v-else full variant="primary" icon="lucide:plus" label="New menu" :disabled="!online" data-new-menu @click="openForm" />
    </div>
    <p v-if="!online" class="mt-3 text-ink-muted" data-menus-offline>{{ needsConnection }}</p>

    <p v-if="status === 'loading'" class="mt-6 text-ink-muted">Loading menus…</p>
    <div v-else-if="status === 'failed'" class="mt-6 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your menus" data-menus-failed>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <p v-else-if="(menus ?? []).length === 0" class="mt-6 max-w-xl text-ink-muted" data-menus-empty>Plan a meal for a special day and see when to start each dish.</p>

    <div v-else class="mt-4 max-w-225 lg:mt-6.5">
      <section v-if="groups.comingUp.length > 0" aria-label="Coming up">
        <ul class="grid gap-4 lg:gap-6.5" :class="!(creating && beside) && 'lg:grid-cols-2'" data-menus-coming-up>
          <li v-for="menu in groups.comingUp" :key="menu.id" class="min-w-0">
            <MenuCard :menu="menu" :today="today" />
          </li>
        </ul>
      </section>
      <section v-if="groups.past.length > 0" class="mt-10" aria-labelledby="menus-past">
        <h2 id="menus-past" class="mb-2 text-[1.625rem] font-bold">Past</h2>
        <ul class="border-t border-line" data-menus-past>
          <li v-for="menu in groups.past" :key="menu.id" class="border-b border-line">
            <RouterLink :to="`/menus/${menu.id}`" class="block min-h-(--kf-target) py-3 no-underline" data-menu-past-row>
              <span class="block text-lg font-semibold [overflow-wrap:anywhere]">{{ menu.name }}</span>
              <span class="block text-[0.9375rem] text-ink-muted [overflow-wrap:anywhere]">{{ [formatPastDay(menu.date, today), menu.dishes.map((dish) => dish.title).join(', ')].filter(Boolean).join(' · ') }}</span>
            </RouterLink>
          </li>
        </ul>
      </section>
    </div>

    <MenuFormPanel v-model:open="creating" :online="online" :save="create" />
  </div>
</template>
