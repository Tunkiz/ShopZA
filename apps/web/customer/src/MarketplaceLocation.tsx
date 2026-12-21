import { useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { LocationContext } from './MarketplaceLocationContext'
import type { MarketplaceLocation } from './MarketplaceLocationContext'

const storageKey = 'shopza.marketplace-location'

function readLocation(): { location: MarketplaceLocation; storageError: boolean } {
  try {
    const stored = localStorage.getItem(storageKey)
    if (!stored) return { location: { city: '', province: '' }, storageError: false }
    const parsed: unknown = JSON.parse(stored)
    if (typeof parsed === 'object' && parsed !== null && 'city' in parsed && 'province' in parsed &&
      typeof parsed.city === 'string' && typeof parsed.province === 'string') {
      return { location: { city: parsed.city, province: parsed.province }, storageError: false }
    }
    return { location: { city: '', province: '' }, storageError: true }
  } catch {
    return { location: { city: '', province: '' }, storageError: true }
  }
}

export function MarketplaceLocationProvider({ children }: { children: ReactNode }) {
  const [stored, setStored] = useState(readLocation)

  function saveLocation(next: MarketplaceLocation) {
    setStored({ location: next, storageError: false })
    try {
      localStorage.setItem(storageKey, JSON.stringify(next))
    } catch {
      setStored({ location: next, storageError: true })
    }
  }

  const value = useMemo(() => ({
    location: stored.location,
    storageError: stored.storageError,
    saveLocation,
  }), [stored])
  return <LocationContext.Provider value={value}>{children}</LocationContext.Provider>
}
