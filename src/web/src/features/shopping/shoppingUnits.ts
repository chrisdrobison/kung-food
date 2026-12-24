import type { UnitSystem } from '@/kitchen'

const key = 'kf-shopping-units'

export function readShoppingUnits(): UnitSystem {
  try {
    return localStorage.getItem(key) === 'metric' ? 'metric' : 'us'
  } catch {
    return 'us'
  }
}

export function keepShoppingUnits(system: UnitSystem) {
  try {
    localStorage.setItem(key, system)
  } catch {
    // The choice then lasts only until the page closes.
  }
}
