import {
  ApiProblem,
  addPantryLocation,
  getPantry,
  getPantryStockRecipes,
  getRecipePantryFit,
  getRecipePantryFits,
  getRecipePantryUse,
  linkPantryStock,
  lookUpPantryBarcode,
  movePantryStock,
  proposePantryFoodsFromPhotos,
  proposePantryFoodsFromReceipt,
  removePantryLocation,
  removePantryStock,
  renamePantryLocation,
  reorderPantryLocations,
  searchFoods,
  setPantryStockAmount,
  setPantryStockState,
  setPantryStockUseBy,
  setPantryStocks,
  stockPantryFood,
  stockPantryFoods,
  suggestRecipeSubstitutes,
  type FoundFoodDetail,
  type Fraction,
  type PantryAmount,
  type PantryDetail,
  type PantryBarcodeLookupDetail,
  type PantryPhotoProposalDetail,
  type PantryPlacement,
  type PantryStockUpdate,
  type PantryStockRecipesDetail,
  type RecipePantryFitDetail,
  type RecipePantryFitsDetail,
  type RecipePantryUseDetail,
  type SubstituteSuggestionsDetail,
  type StockState,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { getTodayDate } from '@/features/planning/weekDates'
import { toFailure } from '@/features/recipe/recipeSource'

export const needsConnection = 'The pantry needs a connection.'

const resolveHouseholdId = () => useHouseholdStore().resolve()

export async function loadPantry(): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await getPantry({ path: { householdId } })).data
}

export async function addLocation(name: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await addPantryLocation({ path: { householdId }, body: { name } })).data
}

export async function reorderLocations(locationIds: string[]): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await reorderPantryLocations({ path: { householdId }, body: { locationIds } })).data
}

export async function renameLocation(locationId: string, name: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await renamePantryLocation({ path: { householdId, locationId }, body: { name } })).data
}

export async function removeLocation(locationId: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await removePantryLocation({ path: { householdId, locationId } })).data
}

export async function stockFood(locationId: string, item: { foodId?: string; name?: string }, state: StockState = 'Have'): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await stockPantryFood({ path: { householdId, locationId }, body: { ...item, state } })).data
}

export async function stockFoods(entries: PantryPlacement[]): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await stockPantryFoods({ path: { householdId }, body: { entries } })).data
}

/** Nothing is kept by the server: not the photos, not the answer. */
export async function proposeFromPhotos(files: File[]): Promise<PantryPhotoProposalDetail> {
  const householdId = await resolveHouseholdId()
  return (await proposePantryFoodsFromPhotos({ path: { householdId }, body: { files } })).data
}

/** Nothing is kept by the server: not the photos, not the answer. */
export async function proposeFromReceipt(files: File[]): Promise<PantryPhotoProposalDetail> {
  const householdId = await resolveHouseholdId()
  return (await proposePantryFoodsFromReceipt({ path: { householdId }, body: { files } })).data
}

/** What a scanned barcode is. Nothing is stored by asking: the server remembers it only when it comes with a stocked food. */
export async function lookUpBarcode(code: string): Promise<PantryBarcodeLookupDetail> {
  const householdId = await resolveHouseholdId()
  return (await lookUpPantryBarcode({ path: { householdId, code } })).data
}

export const photoLimit = 3
const photoBytes = 20 * 1024 * 1024

/** Why photos cannot be sent, judged before anything is uploaded; undefined when they can. */
export function getPhotosRefusal(files: File[]): string | undefined {
  if (files.length === 0 || files.length > photoLimit) return 'Choose one to three photos.'
  if (files.some((file) => !/\.(jpe?g|png|heic|heif)$/i.test(file.name))) return 'Choose JPEG, PNG or HEIC photos.'
  if (files.some((file) => file.size === 0)) return 'A photo is empty. Choose a different one.'
  if (files.some((file) => file.size > photoBytes)) return 'A photo is larger than 20 MB. Choose a smaller one.'
  return undefined
}

export async function setState(stockId: string, state: StockState): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await setPantryStockState({ path: { householdId, stockId }, body: { state } })).data
}

export async function setAmount(stockId: string, amount: PantryAmount | null): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await setPantryStockAmount({ path: { householdId, stockId }, body: { amount } })).data
}

export async function setUseBy(stockId: string, useBy: string | null): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await setPantryStockUseBy({ path: { householdId, stockId }, body: { useBy } })).data
}

export async function setStocks(entries: PantryStockUpdate[]): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await setPantryStocks({ path: { householdId }, body: { entries } })).data
}

export async function moveStock(stockId: string, locationId: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await movePantryStock({ path: { householdId, stockId }, body: { locationId } })).data
}

export async function linkStock(stockId: string, foodId: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await linkPantryStock({ path: { householdId, stockId }, body: { foodId } })).data
}

export async function removeStock(stockId: string): Promise<PantryDetail> {
  const householdId = await resolveHouseholdId()
  return (await removePantryStock({ path: { householdId, stockId } })).data
}

export async function findFoods(text: string, signal?: AbortSignal): Promise<FoundFoodDetail[]> {
  const householdId = await resolveHouseholdId()
  return (await searchFoods({ path: { householdId }, query: { q: text }, signal })).data
}

const sentences: Record<string, string> = {
  'pantry-name-taken': 'A location with that name already exists.',
  'no-such-pantry-location': 'That location is no longer there.',
  'no-such-pantry-stock': 'That food is no longer there.',
  'pantry-food-unknown': 'Kung Food does not know that food.',
  'pantry-food-already-stocked': 'That food is already in the location.',
  'pantry-item-name-invalid': 'A name is 1 to 100 characters, with a letter or digit.',
  'pantry-amount-invalid': 'The amount must be above 0.',
  'pantry-use-by-invalid': 'The use-by date must be from 2000 to 2100.',
  'pantry-entries-invalid': 'Choose between 1 and 100 foods, each once per location.',
  'pantry-order-invalid': 'The locations changed. Try again.',
}

const getProblemType = (error: ApiProblem) => error.type?.replace('urn:kungfood:problem:', '')

export function getFailureMessage(error: unknown) {
  if (error instanceof ApiProblem) {
    const type = getProblemType(error)
    if (type === 'pantry-name-invalid') return error.body.reason === 'too-long' ? 'A location name is 40 characters at most.' : 'Give the location a name.'
    if (type && sentences[type]) return sentences[type]
  }
  const failure = toFailure(error)
  return failure.kind === 'unreachable' ? needsConnection : failure.message
}

/** The server says what was changed is no longer there: the pantry held is out of date. */
export const isGone = (error: unknown) => error instanceof ApiProblem && error.status === 404

/** What the pantry says of every recipe. Online only: nothing is kept on the device. */
export async function loadRecipeFits(): Promise<RecipePantryFitsDetail> {
  const householdId = await resolveHouseholdId()
  return (await getRecipePantryFits({ path: { householdId }, query: { today: getTodayDate() } })).data
}

export async function loadRecipeFit(recipeId: string): Promise<RecipePantryFitDetail> {
  const householdId = await resolveHouseholdId()
  return (await getRecipePantryFit({ path: { householdId, recipeId }, query: { today: getTodayDate() } })).data
}

/** What the pantry might hold after the recipe is cooked at a scale. Changes nothing. */
export async function loadRecipeUse(recipeId: string, scale: Fraction): Promise<RecipePantryUseDetail> {
  const householdId = await resolveHouseholdId()
  return (await getRecipePantryUse({ path: { householdId, recipeId }, query: { scaleNumerator: scale.numerator, scaleDenominator: scale.denominator } })).data
}

/** Asks a model, at the household's cost, what on hand could stand in for the recipe's foods to buy. The server keeps nothing. */
export async function loadSubstituteSuggestions(recipeId: string): Promise<SubstituteSuggestionsDetail> {
  const householdId = await resolveHouseholdId()
  return (await suggestRecipeSubstitutes({ path: { householdId, recipeId } })).data
}

/** The recipes that use one item of the pantry. */
export async function loadStockRecipes(stockId: string): Promise<PantryStockRecipesDetail> {
  const householdId = await resolveHouseholdId()
  return (await getPantryStockRecipes({ path: { householdId, stockId } })).data
}
