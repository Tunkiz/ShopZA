import { createContext, useContext } from 'react'

export type MarketplaceLocation = {
  city: string
  province: string
}

export type LocationContextValue = {
  location: MarketplaceLocation
  storageError: boolean
  saveLocation: (next: MarketplaceLocation) => void
}

export const LocationContext = createContext<LocationContextValue | null>(null)

export function useMarketplaceLocation() {
  const context = useContext(LocationContext)
  if (!context) throw new Error('MarketplaceLocationProvider is missing.')
  return context
}
