<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import type { NewMenu } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import MenuFormDialog from '@/features/menus/MenuFormDialog.vue'
import { makeMenu, toFailure } from '@/features/menus/menuSource'
import { formatDishCount, formatMenuTime, needsConnection, splitMenus } from '@/features/menus/menus'
import { useMenuList } from '@/features/menus/useMenus'
import { getTodayDate } from '@/features/planning/weekDates'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const router = useRouter()
const online = useOnline()
const { status, data: menus, failure, retry } = useMenuList()
const creating = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem)
const today = getTodayDate()

const groups = computed(() => splitMenus(menus.value ?? [], today))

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
  <div class="p-4 md:p-6" data-menus-page>
    <div class="flex items-center justify-between gap-3">
      <h1 class="text-title font-semibold">Menus</h1>
      <AppButton label="New menu" :disabled="!online" data-new-menu @click="((problem = null), (creating = true))" />
    </div>
    <p v-if="!online" class="mt-3 text-ink-muted" data-menus-offline>{{ needsConnection }}</p>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading menus…</p>
    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert title="Could not load your menus" data-menus-failed>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>
    <p v-else-if="(menus ?? []).length === 0" class="mt-4 max-w-xl text-ink-muted" data-menus-empty>Plan a meal for a special day and see when to start each dish.</p>

    <template v-else>
      <section v-if="groups.comingUp.length > 0" class="mt-4" aria-label="Coming up">
        <h2 v-if="groups.past.length > 0" class="text-lg font-semibold">Coming up</h2>
        <ul class="mt-2 max-w-2xl divide-y divide-line" data-menus-coming-up>
          <li v-for="menu in groups.comingUp" :key="menu.id">
            <RouterLink :to="`/menus/${menu.id}`" class="block py-3 no-underline" data-menu-row>
              <span class="block font-semibold [overflow-wrap:anywhere]">{{ menu.name }}</span>
              <span class="block text-sm text-ink-muted">{{ formatMenuTime(menu.date, menu.serveTime, today) }} · {{ formatDishCount(Number(menu.dishCount)) }}</span>
            </RouterLink>
          </li>
        </ul>
      </section>
      <section v-if="groups.past.length > 0" class="mt-6" aria-labelledby="menus-past">
        <h2 id="menus-past" class="text-lg font-semibold">Past</h2>
        <ul class="mt-2 max-w-2xl divide-y divide-line" data-menus-past>
          <li v-for="menu in groups.past" :key="menu.id">
            <RouterLink :to="`/menus/${menu.id}`" class="block py-3 no-underline" data-menu-row>
              <span class="block font-semibold [overflow-wrap:anywhere]">{{ menu.name }}</span>
              <span class="block text-sm text-ink-muted">{{ formatMenuTime(menu.date, menu.serveTime, today) }} · {{ formatDishCount(Number(menu.dishCount)) }}</span>
            </RouterLink>
          </li>
        </ul>
      </section>
    </template>

    <MenuFormDialog v-model:open="creating" :save="create" />
  </div>
</template>
