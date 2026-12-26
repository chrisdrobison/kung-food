<script setup lang="ts">
import { computed, ref } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppChoiceButtons from '@/ui/AppChoiceButtons.vue'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppChip from '@/ui/AppChip.vue'
import AppCombobox from '@/ui/AppCombobox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppSwatchGroup from '@/ui/AppSwatchGroup.vue'
import AppField from '@/ui/AppField.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppMenu from '@/ui/AppMenu.vue'
import AppMeter from '@/ui/AppMeter.vue'
import AppNavItem from '@/ui/AppNavItem.vue'
import AppPanels from '@/ui/AppPanels.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import AppSegmentedControl from '@/ui/AppSegmentedControl.vue'
import AppTextPopover from '@/ui/AppTextPopover.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import RecipeCover from '@/features/recipe/cover/RecipeCover.vue'
import AppStateButton from '@/ui/AppStateButton.vue'
import AppStepper from '@/ui/AppStepper.vue'
import AppTabs from '@/ui/AppTabs.vue'
import AppTagInput from '@/ui/AppTagInput.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { useAppToast } from '@/ui/useAppToast'

const toast = useAppToast()
const failInDialog = ref(false)
const name = ref('')
const email = ref('cook@example.com')
const scale = ref('one')
const scaleOptions = [
  { label: 'Half', value: 'half' },
  { label: 'One', value: 'one' },
  { label: 'Double', value: 'double' },
]
const fruit = ref('')
const fruitOpen = ref(false)
const fruitOptions = computed(() => ['Apple', 'Apricot', 'Banana', 'Fig'].filter((one) => fruit.value && one.toLowerCase().includes(fruit.value.toLowerCase())))
const tab = ref('ingredients')
const tabs = [
  { label: 'Ingredients', value: 'ingredients' },
  { label: 'Method', value: 'method' },
  { label: 'Notes', value: 'notes' },
]
const panelItems = tabs.map((t) => ({ ...t }))
const stickyPanels = [{ ...tabs[0]!, sticky: true }, tabs[1]!, { ...tabs[2]!, under: 'method' }]
const photo = ref<File | null>(null)
const unit = ref('cup')
const unitOptions = [
  { label: 'No unit', value: '' },
  { label: 'cup', value: 'cup' },
  { label: 'gram (g)', value: 'g' },
]
const step = ref('')
const search = ref('')
const panelOver = ref(false)
const panelBeside = ref(false)
const panelNote = ref('')
// One title for each drawing, then two that name nothing known and get the plate and the pot.
const coverTitles = [
  'Lemon cake', 'Mushroom barley', 'Fish on rice', 'Tomato soup', 'Rye bread', 'Apple cake', 'Chicken thighs',
  'Beef short plate', 'Spinach', 'Pasta', 'Egg rice', 'Roast vegetables', 'Coffee', 'Weeknight dinner', 'Grandma’s favourite',
]
const clicks = ref(0)
const picked = ref('')
const menuItems = [
  { label: 'Delete', icon: 'lucide:x' as const, danger: true, onSelect: () => (picked.value = 'Delete') },
  { label: 'Edit', onSelect: () => (picked.value = 'Edit') },
  { label: 'Move', onSelect: () => (picked.value = 'Move') },
  { label: 'Not now', disabled: true },
]
const stateItems = ['Have', 'Low', 'Out'].map((state) => ({ label: state, checked: state === 'Low', onSelect: () => (picked.value = state) }))
const linkItems = [
  { label: 'Download', icon: 'lucide:download' as const, to: '/ui', external: true, download: true, data: { 'data-gallery-download': '' } },
]
const servings = ref(8)
const chips = ref(['Dinner'])
const chipLabels = ['Dinner', 'Quick', 'Vegetarian', 'Soup']
const toggleChip = (label: string) => (chips.value = chips.value.includes(label) ? chips.value.filter((c) => c !== label) : [...chips.value, label])

const swatch = ref('Rust')
const swatches = ['Green', 'Rust', 'Saffron', 'Blue', 'Cream', 'Plum'].map((name) => ({
  value: name,
  label: name,
  fill: `var(--kf-book-${name.toLowerCase()})`,
  ink: `var(--kf-book-${name.toLowerCase()}-ink)`,
}))
const choice = ref('Have')
const choices = [
  { value: 'Have', label: 'Have' },
  { value: 'Low', label: 'Low' },
  { value: 'Out', label: 'Out' },
  { value: 'Cellar', label: 'The shelf by the cellar door', disabled: true },
]

const longRows = Array.from({ length: 1000 }, (_, at) => ({ id: String(at), name: `Row ${at + 1}` }))
</script>

<template>
  <div class="mx-auto max-w-2xl space-y-8 p-4 sm:p-6">
    <h1 class="text-title font-semibold">UI wrappers</h1>

    <section class="space-y-3" aria-labelledby="g-button">
      <h2 id="g-button" class="text-lg font-semibold">Button</h2>
      <div class="flex flex-wrap gap-3">
        <AppButton label="Primary" @click="clicks++" />
        <AppButton label="Secondary" variant="secondary" />
        <AppButton label="Quiet" variant="quiet" />
        <AppButton label="Cook" variant="cook" icon="lucide:flame" />
        <AppButton label="With icon" icon="lucide:check" />
        <AppButton label="Disabled" disabled />
        <AppButton label="Loading" loading />
      </div>
      <div class="flex flex-wrap items-center gap-3">
        <AppButton label="Small" small />
        <AppButton label="Small secondary" variant="secondary" small />
        <AppButton label="Small danger" variant="danger" small />
        <AppIconButton icon="lucide:house" label="Home" />
        <AppIconButton icon="lucide:search" label="Search" variant="secondary" />
        <AppIconButton icon="lucide:x" label="Remove" variant="danger" />
        <AppMenu label="More for Milk" :items="menuItems" />
        <AppMenu label="More for the file" :items="linkItems" />
        <AppMenu label="Peas: Low" :items="stateItems">
          <template #trigger><AppStateButton label="Low" name="Peas: Low" tone="caution" /></template>
        </AppMenu>
        <AppStateButton label="Have" name="Rice: Have" />
        <AppStateButton label="Out" name="Salt: Out" tone="bad" />
      </div>
      <div class="flex flex-wrap items-center gap-3">
        <AppIconButton icon="lucide:plus" label="Add a recipe" variant="primary" full />
        <AppIconButton icon="lucide:sliders-horizontal" label="Filter, 2 on" variant="secondary" full :badge="2" />
        <AppMenu label="Add a recipe" :items="menuItems">
          <template #trigger><AppButton label="Add" icon="lucide:plus" aria-label="Add a recipe" /></template>
        </AppMenu>
      </div>
      <p class="text-ink-muted">Primary clicked {{ clicks }} times. Menu chose: {{ picked || 'nothing' }}</p>
    </section>

    <section class="space-y-3" aria-labelledby="g-field">
      <h2 id="g-field" class="text-lg font-semibold">Field</h2>
      <AppField v-model="name" label="Name" hint="Optional" data-testid="gallery-name" />
      <AppField v-model="email" label="Email" type="email" required hint="We never share it" />
      <AppField model-value="" label="Password" type="password" error="Use at least 12 characters" />
      <AppField model-value="correct horse" label="New password" type="password" />
      <AppField model-value="Locked" label="Disabled" disabled />
      <AppStepper class="max-w-64" name="gallery-servings" label="Servings" unit="servings" :value="`${servings}`" :fewer-disabled="servings <= 1" @fewer="servings--" @more="servings++" @commit="(text) => Number(text) >= 1 && (servings = Number(text))" />
      <AppSelect v-model="unit" label="Unit" :options="unitOptions" />
      <AppSelect model-value="" label="Unit with an error" :options="unitOptions" error="Needs a quantity." />
      <AppTextarea v-model="step" label="Step" hint="Several lines are fine" />
      <AppField v-model="name" label="Group name" hide-label placeholder="Group name" input-class="font-semibold" />
      <AppTextarea v-model="step" label="Step, label hidden" hide-label />
      <AppFileInput v-model="photo" label="Add a photo" accept="image/*" compact />
      <AppFileInput v-model="photo" label="Choose a zip" accept=".zip" compact in-row />
      <AppFileInput v-model="photo" label="Take a photo" accept="image/*" icon="lucide:camera" compact in-row filled />
      <AppTextarea v-model="step" label="Paste a link" hide-label placeholder="The page's one big box" large />
      <AppSelect model-value="cup" label="Unit, label hidden" hide-label :options="unitOptions" />
      <AppField v-model="name" label="Underlined" underline />
      <AppTagInput label="Underlined tags" underline placeholder="Add a tag" :tags="['Soup']" :suggestions="[]" />
      <AppTextarea v-model="step" label="Title that grows" hide-label autoresize :rows="1" title-class="text-title" />
      <div class="flex flex-wrap items-center gap-3 rounded-lg bg-sunken p-4" data-gallery-on-picture>
        <AppFileInput v-model="photo" label="Change photo" accept="image/*" compact on-picture icon="lucide:camera" />
        <AppButton label="On a picture" variant="picture" />
        <AppIconButton icon="lucide:trash-2" label="Remove photo" variant="picture" full />
        <AppButton label="Looks right" variant="caution" small />
      </div>
    </section>

    <section class="space-y-3" aria-labelledby="g-search">
      <h2 id="g-search" class="text-lg font-semibold">Search field</h2>
      <AppSearchField v-model="search" label="Search recipes" />
      <AppSearchField v-model="search" label="Search recipes, label hidden" placeholder="Search recipes" hide-label />
    </section>

    <section class="space-y-3" aria-labelledby="g-combobox">
      <h2 id="g-combobox" class="text-lg font-semibold">Combobox</h2>
      <AppCombobox
        v-model="fruit"
        v-model:open="fruitOpen"
        label="Fruit"
        placeholder="Type a fruit"
        :options="fruitOptions"
        :option-key="(one: string) => one"
        :message="fruit && fruitOptions.length === 0 ? 'No fruit by that name.' : undefined"
        @pick="fruit = $event"
      >
        <template #option="{ option }">{{ option }}</template>
      </AppCombobox>
    </section>

    <section class="space-y-3" aria-labelledby="g-photo">
      <h2 id="g-photo" class="text-lg font-semibold">Photo</h2>
      <div class="aspect-4/3 w-48 overflow-hidden rounded-lg">
        <AppPhoto alt="" fill :width="400" :height="300" />
      </div>
    </section>

    <section class="space-y-3" aria-labelledby="g-alert">
      <h2 id="g-alert" class="text-lg font-semibold">Alert</h2>
      <AppAlert title="Could not sign you in">That passkey did not sign you in.</AppAlert>
      <AppAlert tone="caution" title="You are offline">Signing in needs a connection.</AppAlert>
    </section>

    <section class="space-y-3" aria-labelledby="g-toast">
      <h2 id="g-toast" class="text-lg font-semibold">Toast</h2>
      <div class="flex flex-wrap gap-2">
        <AppButton variant="secondary" label="Something worked" @click="toast.say('“Lentil soup” was deleted.')" />
        <AppButton variant="secondary" label="Something failed" @click="toast.fail('That passkey did not sign you in.', 'Could not sign you in')" />
        <AppButton variant="secondary" label="Fail in a dialog" @click="failInDialog = true" />
        <AppButton variant="secondary" label="Something to undo" @click="toast.offerUndo('Removed Peas from Freezer.', () => {})" />
        <AppButton variant="secondary" label="An undo that fails" @click="toast.offerUndo('Removed Rice from Cupboard.', async () => 'Could not reach Kung Food.')" />
      </div>
      <AppDialog v-model:open="failInDialog" title="Delete this recipe?">
        <p>The dialog stays open when it fails.</p>
        <template #actions>
          <AppButton variant="secondary" label="Cancel" @click="failInDialog = false" />
          <AppButton variant="danger" label="Delete recipe" @click="toast.fail('Could not reach Kung Food. Check your connection.')" />
        </template>
      </AppDialog>
    </section>

    <section class="space-y-3" aria-labelledby="g-info">
      <div class="flex items-center gap-1">
        <h2 id="g-info" class="text-lg font-semibold">Info</h2>
        <AppInfo label="About the info button" data-gallery-info>
          <p>One short sentence stays on screen. Anything longer goes here.</p>
          <p>It opens on a click, a tap, Enter or Space and closes with Escape.</p>
        </AppInfo>
      </div>
      <p class="text-ink-muted">One short sentence on screen.</p>
    </section>

    <section class="space-y-3" aria-labelledby="g-text-popover">
      <h2 id="g-text-popover" class="text-lg font-semibold">Words that open a popover</h2>
      <p>
        Warm the
        <AppTextPopover data-gallery-text-popover>
          <template #default>olive oil</template>
          <template #content><p><strong>2 tbsp</strong> olive oil</p></template>
        </AppTextPopover>
        in a wide pan.
      </p>
    </section>

    <section class="space-y-3" aria-labelledby="g-segmented">
      <h2 id="g-segmented" class="text-lg font-semibold">Segmented control</h2>
      <AppSegmentedControl v-model="scale" label="Scale" :options="scaleOptions" />
      <AppSegmentedControl v-model="scale" label="Large scale" :options="scaleOptions" large />
      <p class="text-ink-muted">Selected: {{ scale }}</p>
    </section>

    <section class="space-y-3" aria-labelledby="g-choices">
      <h2 id="g-choices" class="text-lg font-semibold">Choice buttons</h2>
      <AppChoiceButtons v-model="choice" label="How much is left" :options="choices" />
      <AppChoiceButtons v-model="choice" rows label="How much is left, as rows" :options="choices" />
      <AppSwatchGroup v-model="swatch" label="Colour" :options="swatches" />
    </section>

    <section class="space-y-3" aria-labelledby="g-meter">
      <h2 id="g-meter" class="text-lg font-semibold">Meter</h2>
      <AppMeter :used="2" :limit="10" use="fine" />
      <AppMeter :used="9.5" :limit="10" use="close" />
      <AppMeter :used="12" :limit="10" use="reached" />
    </section>

    <section class="space-y-3" aria-labelledby="g-chip">
      <h2 id="g-chip" class="text-lg font-semibold">Chip</h2>
      <div class="flex flex-wrap gap-2">
        <AppChip label="Have" tone="good" icon="lucide:check" />
        <AppChip label="Substitute" tone="caution" icon="lucide:triangle-alert" />
        <AppChip label="Buy" tone="bad" icon="lucide:shopping-cart" />
        <AppChip label="Unknown" />
        <AppChip label="Sesame" tone="bad" remove-label="Remove Sesame" />
        <AppChip label="Cilantro" tone="caution" remove-label="Remove Cilantro" />
      </div>
      <div class="flex items-center gap-2">
        <AppAvatar name="Sam Rivera" small :tone="0" />
        <AppAvatar name="Sam Rivera" :tone="1" />
        <AppAvatar name="Sam Rivera" large :tone="2" />
      </div>
    </section>

    <section class="space-y-3" aria-labelledby="g-toggle">
      <h2 id="g-toggle" class="text-lg font-semibold">Toggle chip</h2>
      <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
        <AppToggleChip v-for="label in chipLabels" :key="label" :label="label" :pressed="chips.includes(label)" @toggle="toggleChip(label)" />
        <AppToggleChip icon="lucide:book" label="Cookbook" :pressed="chips.includes('Cookbook')" @toggle="toggleChip('Cookbook')" />
        <AppToggleChip icon="lucide:hash" label="With a count" :count="8" :pressed="false" />
      </div>
    </section>

    <section class="space-y-3" aria-labelledby="g-tabs">
      <h2 id="g-tabs" class="text-lg font-semibold">Tabs</h2>
      <AppTabs v-model="tab" :items="tabs">
        <template #default="{ item }">
          <p class="py-3">{{ item.label }} panel</p>
        </template>
      </AppTabs>
    </section>

    <section class="space-y-3" aria-labelledby="g-panel">
      <h2 id="g-panel" class="text-lg font-semibold">Side panel</h2>
      <div class="flex flex-wrap gap-2">
        <AppButton label="Panel over the page" variant="secondary" @click="panelOver = true" />
        <AppButton label="Panel beside the page" variant="secondary" @click="panelBeside = true" />
      </div>
      <AppSidePanel v-model:open="panelOver" title="Scale this recipe" description="For this cook only.">
        <template #actions>
          <AppButton variant="secondary" label="Reset" small @click="scale = scaleOptions[0]!.value" />
        </template>
        <AppSegmentedControl v-model="scale" label="Panel scale" :options="scaleOptions" />
        <template #foot>
          <AppButton label="Done" @click="panelOver = false" />
        </template>
      </AppSidePanel>
      <AppSidePanel v-model:open="panelBeside" title="Activity" description="The page stays in use." beside>
        <template #actions>
          <AppButton variant="secondary" label="Refresh" small @click="toast.say('Refreshed.')" />
        </template>
        <AppField v-model="panelNote" label="Note" />
        <template #foot>
          <AppButton label="Done" @click="panelBeside = false" />
        </template>
        <template #strip>
          <p>A strip under the foot.</p>
        </template>
      </AppSidePanel>
    </section>

    <section class="space-y-3" aria-labelledby="g-covers">
      <h2 id="g-covers" class="text-lg font-semibold">Covers</h2>
      <p class="text-ink-muted">For a recipe with no photo.</p>
      <ul class="grid grid-cols-[repeat(auto-fill,minmax(9rem,1fr))] gap-3">
        <li v-for="title in coverTitles" :key="title">
          <span class="block aspect-4/3 overflow-hidden rounded-lg"><RecipeCover :title="title" /></span>
          <span class="text-sm">{{ title }}</span>
        </li>
      </ul>
    </section>
    <section class="space-y-3" aria-labelledby="g-long">
      <h2 id="g-long" class="text-lg font-semibold">Long list</h2>
      <p class="text-ink-muted">Draws only the rows near the view.</p>
      <ul class="max-h-60 max-w-md divide-y divide-line overflow-y-auto border-y border-line">
        <AppLongRows v-slot="{ item }" :items="longRows" :label="(item) => item.name">
          <li class="flex items-center justify-between py-2">{{ item.name }}<AppButton small variant="quiet" label="Open" /></li>
        </AppLongRows>
      </ul>
    </section>
    <section class="space-y-3" aria-labelledby="g-nav">
      <h2 id="g-nav" class="text-lg font-semibold">Nav item</h2>
      <div class="kf-on-bar flex max-w-md gap-2 bg-bar p-2">
        <AppNavItem class="flex-1" label="Plan" to="/ui" icon="lucide:calendar-days" layout="stacked" />
        <AppNavItem class="flex-1" label="Pantry" to="/pantry" icon="lucide:refrigerator" layout="stacked" :badge="3" accessible-name="Pantry, 3 new" />
      </div>
      <div class="kf-on-bar max-w-xs space-y-1 bg-bar p-2">
        <AppNavItem label="Recipes" to="/recipes" icon="lucide:book-open" :badge="120" accessible-name="Recipes, 120 new" />
        <AppNavItem label="Gallery (current)" to="/ui" icon="lucide:list-checks" />
        <AppNavItem label="Shopping" to="/shopping" icon="lucide:list-checks" :count="11" accessible-name="Shopping, 11 to buy" />
      </div>
    </section>

    <section class="space-y-3" aria-labelledby="g-panels">
      <h2 id="g-panels" class="text-lg font-semibold">Panels</h2>
      <p class="text-ink-muted">Columns when this container is at least 36 rem wide, tabs below.</p>
      <AppPanels :panels="panelItems" :min-width="576">
        <template #ingredients><p class="text-ink-muted">Ingredients body</p></template>
        <template #method><p class="text-ink-muted">Method body</p></template>
        <template #notes><p class="text-ink-muted">Notes body</p></template>
      </AppPanels>
      <p class="text-ink-muted">Set column widths, keep one panel in view while the page scrolls, and put one under another.</p>
      <AppPanels :panels="stickyPanels" columns="12rem minmax(0, 1fr)" :min-width="576">
        <template #ingredients><p class="text-ink-muted">Sticky ingredients body</p></template>
        <template #method><p class="text-ink-muted">Method body</p></template>
        <template #notes><p class="text-ink-muted">Notes under the method</p></template>
      </AppPanels>
    </section>
  </div>
</template>
