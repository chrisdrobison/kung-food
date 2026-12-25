import {
  addMenuDish,
  changeMenu,
  changeMenuDish,
  createMenu,
  deleteMenu,
  getMenu,
  listMenus,
  removeMenuDish,
  type Fraction,
  type MenuDetail,
  type MenuListItem,
  type NewMenu,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export { toFailure } from '@/features/recipe/recipeSource'

/** Loads the household's menus from the server; they are not kept offline. */

export async function loadMenus(signal?: AbortSignal): Promise<MenuListItem[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listMenus({ path: { householdId }, signal })).data
}

export async function loadMenu(menuId: string, signal?: AbortSignal): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getMenu({ path: { householdId, menuId }, signal })).data
}

export async function makeMenu(menu: NewMenu): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await createMenu({ path: { householdId }, body: menu })).data
}

export async function changeMenuOf(menuId: string, menu: NewMenu): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await changeMenu({ path: { householdId, menuId }, body: menu })).data
}

export async function deleteMenuOf(menuId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await deleteMenu({ path: { householdId, menuId } })
}

/** With no scale the server gives the one that serves the menu's people. */
export async function addDish(menuId: string, recipeId: string, scale?: Fraction, position?: number): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addMenuDish({ path: { householdId, menuId }, body: { recipeId, scale, position } })).data
}

export async function changeDishScale(menuId: string, dishId: string, scale: Fraction): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await changeMenuDish({ path: { householdId, menuId, dishId }, body: { scale } })).data
}

export async function removeDish(menuId: string, dishId: string): Promise<MenuDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await removeMenuDish({ path: { householdId, menuId, dishId } })).data
}
