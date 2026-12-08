import { allUnits } from '@/kitchen'

const names: Record<string, string> = {
  tsp: 'teaspoon (tsp)',
  tbsp: 'tablespoon (tbsp)',
  floz: 'fluid ounce (fl oz)',
  cup: 'cup',
  pt: 'pint (pt)',
  qt: 'quart (qt)',
  gal: 'gallon (gal)',
  'cup-us-legal': 'US legal cup',
  ml: 'millilitre (ml)',
  l: 'litre (l)',
  'cup-metric': 'metric cup',
  g: 'gram (g)',
  kg: 'kilogram (kg)',
  oz: 'ounce (oz)',
  lb: 'pound (lb)',
}

export const unitOptions = [
  { label: 'No unit', value: '' },
  ...allUnits.map((unit) => ({ label: names[unit.code] ?? unit.code, value: unit.code })),
]
