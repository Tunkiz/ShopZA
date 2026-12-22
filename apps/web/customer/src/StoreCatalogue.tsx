import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { getFilterOptions, getStore, searchDiscoveryProducts, searchStores } from './discovery-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'
import { ProductGrid, StoreGrid } from './MarketplaceComponents'

export function StoreDirectory() {
  const [searchParams, setSearchParams] = useSearchParams()
  const [searchText, setSearchText] = useState(searchParams.get('search') ?? '')
  const search = searchParams.get('search') ?? ''
  const city = searchParams.get('city') ?? ''
  const province = searchParams.get('province') ?? ''
  const page = Number(searchParams.get('page') ?? '1')
  const filters = useQuery({
    queryKey: ['discovery-filter-options'],
    queryFn: ({ signal }) => getFilterOptions(signal),
  })
  const stores = useQuery({
    queryKey: ['discovery-stores', search, city, province, page],
    queryFn: ({ signal }) => searchStores({ search, city, province, page, pageSize: 24 }, signal),
  })

  function update(key: string, value: string) {
    setSearchParams(current => {
      if (value) current.set(key, value)
      else current.delete(key)
      if (key !== 'page') current.delete('page')
      return current
    })
  }

  return <section className="store-directory">
    <nav className="breadcrumbs" aria-label="Breadcrumb"><Link to="/">Home</Link> › Stores</nav>
    <div className="store-page-heading">
      <h1>Shops on ShopZA</h1>
      <p>Explore approved local shops and the products they have listed.</p>
    </div>
    <form className="store-filters" role="search" onSubmit={event => {
      event.preventDefault()
      update('search', searchText.trim())
    }}>
      <label className="sr-only" htmlFor="store-search">Search stores</label>
      <input id="store-search" value={searchText} placeholder="Search by store or category"
        onChange={event => setSearchText(event.target.value)} />
      <label className="sr-only" htmlFor="store-city">City</label>
      <select id="store-city" value={city} onChange={event => update('city', event.target.value)}>
        <option value="">All cities</option>
        {filters.data?.cities.map(value => <option key={value} value={value}>{value}</option>)}
      </select>
      <label className="sr-only" htmlFor="store-province">Province</label>
      <select id="store-province" value={province} onChange={event => update('province', event.target.value)}>
        <option value="">All provinces</option>
        {filters.data?.provinces.map(value => <option key={value} value={value}>{value}</option>)}
      </select>
      <button className="button" type="submit">Search</button>
    </form>
    {(filters.isError || stores.isError) && <p className="form-error" role="alert">We could not load stores. Please try again.</p>}
    {stores.isPending && <p role="status" className="muted">Loading stores…</p>}
    {stores.data && <>
      <p className="store-result-count">{stores.data.totalCount} {stores.data.totalCount === 1 ? 'store' : 'stores'}</p>
      <StoreGrid stores={stores.data.items} />
      <div className="pagination">
        <button className="button ghost" type="button" disabled={page <= 1}
          onClick={() => update('page', String(page - 1))}>Previous</button>
        <span>Page {stores.data.page}</span>
        <button className="button ghost" type="button"
          disabled={page * stores.data.pageSize >= stores.data.totalCount}
          onClick={() => update('page', String(page + 1))}>Next</button>
      </div>
    </>}
  </section>
}

export function StorePage() {
  const { slug = '' } = useParams()
  const { location } = useMarketplaceLocation()
  const store = useQuery({
    queryKey: ['discovery-store', slug],
    queryFn: ({ signal }) => getStore(slug, signal),
    enabled: Boolean(slug),
  })
  const products = useQuery({
    queryKey: ['discovery-store-products', store.data?.id, location.city, location.province],
    queryFn: ({ signal }) => searchDiscoveryProducts({
      storeId: store.data?.id,
      deliveryCity: location.city,
      deliveryProvince: location.province,
      pageSize: 48,
    }, signal),
    enabled: Boolean(store.data?.id),
  })

  if (store.isPending) return <p className="store-page-status" role="status">Loading store…</p>
  if (store.isError) return <p className="store-page-status form-error" role="alert">We could not load this store.</p>
  if (!store.data) return <section className="store-page-status panel">
    <h1>Store not found</h1><p>This store is not available.</p><Link className="button" to="/stores">Browse stores</Link>
  </section>

  return <section className="store-page">
    <Link className="product-back" to="/stores">← All stores</Link>
    <header className="store-detail-header">
      <div className="store-card-mark" aria-hidden="true">{store.data.name.charAt(0).toUpperCase()}</div>
      <div><p className="eyebrow">Store · {store.data.mainCategory}</p>
        <h1>{store.data.name}</h1>
        <p>{store.data.address}, {store.data.city}, {store.data.province}</p>
        {store.data.collectionEnabled && <span className="store-collection">Collection available</span>}
      </div>
    </header>
    <section className="store-service-areas">
      <h2>Configured service areas</h2>
      {store.data.serviceAreas.length
        ? <ul>{store.data.serviceAreas.map(area => <li key={area}>{area}</li>)}</ul>
        : <p className="muted">This store has not confirmed service areas.</p>}
      <p className="muted">Delivery is confirmed at checkout; this list is not a delivery quote.</p>
    </section>
    <section className="marketplace-section">
      <div className="marketplace-section-heading"><h2>Products from {store.data.name}</h2></div>
      {products.isPending && <p className="muted" role="status">Loading products…</p>}
      {products.isError && <p className="form-error" role="alert">We could not load this store's products.</p>}
      {products.data && <ProductGrid products={products.data.items} />}
    </section>
  </section>
}
