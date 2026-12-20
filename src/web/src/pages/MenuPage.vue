<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useOnline } from '@/features/export/useOnline'
import MenuAddRecipeDialog from '@/features/menus/MenuAddRecipeDialog.vue'
import MenuDishRow from '@/features/menus/MenuDishRow.vue'
import MenuFormDialog from '@/features/menus/MenuFormDialog.vue'
import MenuTimeline from '@/features/menus/MenuTimeline.vue'
import { menuWhenInWords, needsConnection } from '@/features/menus/menus'
import { useMenu } from '@/features/menus/useMenu'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppMenu from '@/ui/AppMenu.vue'

const route = useRoute()
const router = useRouter()
const online = useOnline()
const { menu, status, problem, missing, working, load, edit, remove, addDish, setScale, removeDish } = useMenu(String(route.params.menuId))

const adding = ref(false)
const editing = ref(false)
const confirming = ref(false)

const onMenu = computed(() => (menu.value?.dishes ?? []).map((dish) => dish.recipeId))

async function take() {
  if (await remove()) await router.replace('/menus')
  else confirming.value = false
}
</script>

<template>
  <div class="p-4 md:p-6" data-menu-page>
    <p v-if="status === 'loading'" class="text-ink-muted">Loading the menu…</p>

    <div v-else-if="status === 'failed'" class="max-w-xl space-y-3">
      <AppAlert :title="missing ? 'No such menu' : 'Could not load the menu'" data-menu-failed>{{ problem }}</AppAlert>
      <RouterLink v-if="missing" to="/menus" class="inline-flex min-h-(--kf-target) items-center underline">Back to menus</RouterLink>
      <AppButton v-else variant="secondary" label="Try again" @click="load" />
    </div>

    <template v-else-if="menu">
      <div class="flex flex-wrap items-start justify-between gap-x-4 gap-y-2">
        <div class="min-w-0">
          <h1 class="text-2xl font-semibold [overflow-wrap:anywhere]" data-menu-title>{{ menu.name }}</h1>
          <p class="text-ink-muted" data-menu-when>{{ menuWhenInWords(menu.date, menu.serveTime) }}</p>
        </div>
        <div class="flex items-center gap-2">
          <AppButton label="Add recipe" :disabled="!online" data-menu-add @click="((problem = null), (adding = true))" />
          <AppMenu
            label="More for the menu"
            :items="[
              { label: 'Edit', icon: 'lucide:pencil', disabled: !online, data: { 'data-menu-edit': '' }, onSelect: () => ((problem = null), (editing = true)) },
              { label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: !online, data: { 'data-menu-delete': '' }, onSelect: () => ((problem = null), (confirming = true)) },
            ]"
          />
        </div>
      </div>
      <p v-if="!online" class="mt-3 text-ink-muted" data-menu-offline>{{ needsConnection }}</p>
      <AppAlert v-if="problem && !adding && !editing && !confirming" class="mt-3 max-w-xl" data-menu-problem>{{ problem }}</AppAlert>

      <div class="mt-4 grid gap-8 lg:grid-cols-2 lg:items-start">
        <section aria-labelledby="menu-dishes-title">
          <h2 id="menu-dishes-title" class="text-lg font-semibold">Dishes</h2>
          <ul v-if="menu.dishes.length > 0" class="mt-2 space-y-3" data-menu-dishes>
            <MenuDishRow
              v-for="dish in menu.dishes"
              :key="dish.id"
              :dish="dish"
              :online="online"
              :problem="problem"
              :set-scale="(scale) => setScale(dish.id, scale)"
              :remove="() => removeDish(dish.id)"
            />
          </ul>
          <p v-else class="mt-2 text-ink-muted" data-menu-no-dishes>No dishes yet.</p>
        </section>
        <MenuTimeline :menu="menu" />
      </div>

      <MenuAddRecipeDialog v-if="adding" v-model:open="adding" :add="addDish" :on-menu="onMenu" :problem="problem" />
      <MenuFormDialog
        v-model:open="editing"
        :menu="{ name: menu.name, date: menu.date, serveTime: menu.serveTime }"
        :save="edit"
        :problem="problem"
      />
      <AppDialog v-if="confirming" :open="true" :title="`Delete ${menu.name}?`" @update:open="(now) => !now && (confirming = false)">
        <p data-menu-delete-confirm>Its recipes stay.</p>
        <AppAlert v-if="problem" class="mt-3" data-menu-problem>{{ problem }}</AppAlert>
        <template #actions>
          <AppButton variant="secondary" label="Keep it" @click="confirming = false" />
          <AppButton label="Delete" :loading="working" data-menu-delete-yes @click="take" />
        </template>
      </AppDialog>
    </template>
  </div>
</template>
