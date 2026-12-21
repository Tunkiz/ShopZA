import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { getFilterOptions, getPublicProduct, searchDiscoveryProducts, searchStores } from './discovery-api'
import type { Category, DiscoveryProduct, ProductSearch, PublicProduct } from './discovery-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'
import { ProductGrid } from './MarketplaceComponents'
import { addCartItem } from './cart-api'

function useCategories() {
  return useQuery({
    queryKey: ['catalogue-categories'],
    queryFn: async ({ signal }) => {
      const response = await fetch('/api/v1/categories', { cache: 'no-store', signal })
      if (!response.ok) throw new Error(`Categories request failed (${response.status})`)
      return await response.json() as Category[]
    },
  })
}

function CompareOffers({ products, name }: { products: DiscoveryProduct[]; name: string }) {
  const inStock = products.filter(product => product.availableQuantity > 0)
  const bestPriceId = inStock.sort((left, right) => left.price - right.price)[0]?.id
  const ordered = [...products].sort((left, right) => {
    if ((left.availableQuantity > 0) !== (right.availableQuantity > 0))
      return left.availableQuantity > 0 ? -1 : 1
    return left.price - right.price
  })

  return <section className="product-offers">
    <h2>Compare store offers</h2>
    <p className="muted">Prices and stock are set by each store. Delivery is not confirmed until checkout.</p>
    <div className="compare-table-wrap">
      <table className="compare-table">
        <caption className="sr-only">Offers for {name} across stores</caption>
        <thead><tr><th scope="col">Store</th><th scope="col">Location</th><th scope="col">Availability</th>
          <th scope="col">Delivery</th><th scope="col">Collection</th><th scope="col">Price</th><th scope="col">Product</th></tr></thead>
        <tbody>{ordered.map(offer => <tr key={offer.id}>
          <td><Link to={`/stores/${encodeURIComponent(offer.storeSlug)}`}>{offer.storeName}</Link></td>
          <td>{offer.storeCity}, {offer.storeProvince}</td>
          <td>{offer.availableQuantity > 0 ? `${offer.availableQuantity} in stock` : 'Out of stock'}</td>
          <td>{offer.deliveryAvailability}</td>
          <td>{offer.collectionEnabled ? 'Available' : 'Not available'}</td>
          <td><strong>R {offer.price.toFixed(2)}</strong>{offer.id === bestPriceId && <span className="best-price">Best available price</span>}</td>
          <td><Link className="button ghost" to={`/products/${offer.id}`}>View offer</Link></td>
        </tr>)}</tbody>
      </table>
    </div>
  </section>
}

export function ProductCatalogue() {
  const [searchParams, setSearchParams] = useSearchParams()
  const { location } = useMarketplaceLocation()
  const categories = useCategories()
  const filterOptions = useQuery({
    queryKey: ['discovery-filter-options'],
    queryFn: ({ signal }) => getFilterOptions(signal),
  })
  const stores = useQuery({
    queryKey: ['discovery-store-options'],
    queryFn: ({ signal }) => searchStores({ pageSize: 48 }, signal),
  })
  const search = searchParams.get('search') ?? ''
  const categoryId = searchParams.get('categoryId') ?? ''
  const sort = searchParams.get('sort') ?? 'relevance'
  const page = Math.max(1, Number(searchParams.get('page') ?? '1'))
  const [priceError, setPriceError] = useState(false)

  const request: ProductSearch = {
    search: search || undefined,
    categoryId: categoryId || undefined,
    brand: searchParams.get('brand') || undefined,
    storeId: searchParams.get('storeId') || undefined,
    storeProvince: searchParams.get('storeProvince') || undefined,
    storeCity: searchParams.get('storeCity') || undefined,
    minPrice: searchParams.get('minPrice') || undefined,
    maxPrice: searchParams.get('maxPrice') || undefined,
    inStockOnly: searchParams.get('inStockOnly') === 'true',
    deliverableOnly: searchParams.get('deliverableOnly') === 'true',
    deliveryCity: location.city || undefined,
    deliveryProvince: location.province || undefined,
    dealsOnly: searchParams.get('dealsOnly') === 'true',
    sort,
    page,
    pageSize: 24,
  }
  const products = useQuery({
    queryKey: ['discovery-products', searchParams.toString(), location.city, location.province],
    queryFn: ({ signal }) => searchDiscoveryProducts(request, signal),
  })

  function applySearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const searchText = String(new FormData(event.currentTarget).get('search') ?? '').trim()
    setSearchParams(current => {
      if (searchText) current.set('search', searchText)
      else current.delete('search')
      current.delete('page')
      return current
    })
  }

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values = new FormData(event.currentTarget)
    const minPrice = String(values.get('minPrice') ?? '').trim()
    const maxPrice = String(values.get('maxPrice') ?? '').trim()
    if (minPrice && maxPrice && Number(minPrice) > Number(maxPrice)) {
      setPriceError(true)
      return
    }
    setPriceError(false)
    setSearchParams(current => {
      if (minPrice) current.set('minPrice', minPrice)
      else current.delete('minPrice')
      if (maxPrice) current.set('maxPrice', maxPrice)
      else current.delete('maxPrice')
      current.delete('page')
      return current
    })
  }

  function updateFilter(key: string, value: string) {
    setSearchParams(current => {
      if (value) current.set(key, value)
      else current.delete(key)
      if (key !== 'page') current.delete('page')
      return current
    })
  }

  return <section className="product-catalogue">
    <div className="catalogue-heading">
      <div>
        <p className="eyebrow">ShopZA marketplace</p>
        <h1>{search ? `Results for “${search}”` : 'Shop products'}</h1>
      </div>
      <form className="catalogue-filters" role="search" key={search} onSubmit={applySearch}>
        <label className="sr-only" htmlFor="catalogue-search">Search products, brands, categories or stores</label>
        <input id="catalogue-search" name="search" defaultValue={search} maxLength={100}
          placeholder="Search products, brands or shops"
        />
        <button className="button" type="submit">Search</button>
      </form>
    </div>

    <form className="discovery-filter-panel"
      key={`${searchParams.get('minPrice') ?? ''}:${searchParams.get('maxPrice') ?? ''}`}
      onSubmit={applyFilters}>
      <label>Category
        <select value={categoryId} onChange={event => updateFilter('categoryId', event.target.value)}>
          <option value="">All categories</option>
          {categories.data?.filter(category => category.isActive).map(category =>
            <option key={category.id} value={category.id}>{category.name}</option>)}
        </select>
      </label>
      <label>Brand
        <select value={searchParams.get('brand') ?? ''} onChange={event => updateFilter('brand', event.target.value)}>
          <option value="">All brands</option>
          {filterOptions.data?.brands.map(brand => <option key={brand} value={brand}>{brand}</option>)}
        </select>
      </label>
      <label>Store
        <select value={searchParams.get('storeId') ?? ''} onChange={event => updateFilter('storeId', event.target.value)}>
          <option value="">All stores</option>
          {stores.data?.items.map(store => <option key={store.id} value={store.id}>{store.name}</option>)}
        </select>
      </label>
      <label>Store city
        <select value={searchParams.get('storeCity') ?? ''} onChange={event => updateFilter('storeCity', event.target.value)}>
          <option value="">All cities</option>
          {filterOptions.data?.cities.map(city => <option key={city} value={city}>{city}</option>)}
        </select>
      </label>
      <label>Store province
        <select value={searchParams.get('storeProvince') ?? ''} onChange={event => updateFilter('storeProvince', event.target.value)}>
          <option value="">All provinces</option>
          {filterOptions.data?.provinces.map(province => <option key={province} value={province}>{province}</option>)}
        </select>
      </label>
      <label>Minimum price
        <input type="number" min="0" step="0.01" name="minPrice"
          defaultValue={searchParams.get('minPrice') ?? ''} onChange={() => setPriceError(false)} placeholder="R 0" />
      </label>
      <label>Maximum price
        <input type="number" min="0" step="0.01" name="maxPrice"
          defaultValue={searchParams.get('maxPrice') ?? ''} onChange={() => setPriceError(false)} placeholder="No limit" />
      </label>
      <label>Sort by
        <select value={sort} onChange={event => updateFilter('sort', event.target.value)}>
          <option value="relevance">Relevance</option>
          <option value="price-low-to-high">Lowest price</option>
          <option value="price-high-to-low">Highest price</option>
          <option value="popular">Most compared</option>
          <option value="recent">Recently added</option>
        </select>
      </label>
      <div className="discovery-filter-options">
        <label className="check-filter"><input type="checkbox" checked={searchParams.get('inStockOnly') === 'true'}
          onChange={event => updateFilter('inStockOnly', event.target.checked ? 'true' : '')} /> In stock</label>
        <label className="check-filter" title={location.city && location.province ? undefined : 'Choose a city and province first'}>
          <input type="checkbox" checked={searchParams.get('deliverableOnly') === 'true'}
            disabled={!location.city || !location.province}
            onChange={event => updateFilter('deliverableOnly', event.target.checked ? 'true' : '')} />
          Delivery coverage matches my location
        </label>
        <label className="check-filter"><input type="checkbox" checked={searchParams.get('dealsOnly') === 'true'}
          onChange={event => updateFilter('dealsOnly', event.target.checked ? 'true' : '')} /> On sale</label>
      </div>
      <button className="button" type="submit">Apply filters</button>
    </form>
    {priceError && <p className="form-error" role="alert">Minimum price must not exceed maximum price.</p>}
    {filterOptions.isError && <p className="form-error" role="alert">Some filter options could not be loaded.</p>}
    {products.isError && <p className="form-error" role="alert">We could not load catalogue results. Please try again.</p>}
    {products.isPending && <p className="muted" role="status">Loading products…</p>}
    {products.data && <>
      <p className="product-result-count">{products.data.totalCount} matching products</p>
      {products.data.items.length === 0 && <p className="panel muted">No approved products match these filters.</p>}
      <ProductGrid products={products.data.items} />
      <div className="pagination">
        <button className="button ghost" type="button" disabled={page <= 1}
          onClick={() => updateFilter('page', String(page - 1))}>Previous</button>
        <span>Page {products.data.page}</span>
        <button className="button ghost" type="button"
          disabled={page * products.data.pageSize >= products.data.totalCount}
          onClick={() => updateFilter('page', String(page + 1))}>Next</button>
      </div>
    </>}
  </section>
}

export function ProductDetail() {
  const { productId = '' } = useParams()
  const { location } = useMarketplaceLocation()
  const product = useQuery({
    queryKey: ['catalogue-product', productId],
    queryFn: ({ signal }) => getPublicProduct(productId, signal),
    enabled: Boolean(productId),
  })
  const offers = useQuery({
    queryKey: ['discovery-product-offers', product.data?.productGroupId, location.city, location.province],
    queryFn: ({ signal }) => searchDiscoveryProducts({
      productGroupId: product.data?.productGroupId ?? undefined,
      deliveryCity: location.city || undefined,
      deliveryProvince: location.province || undefined,
      sort: 'price-low-to-high',
      pageSize: 48,
    }, signal),
    enabled: Boolean(product.data?.productGroupId),
  })

  if (product.isPending) return <p className="product-detail-status" role="status">Loading product…</p>
  if (product.isError) return <p className="product-detail-status form-error" role="alert">We could not load this product.</p>
  if (!product.data) return <section className="product-detail-status panel">
    <h1>Product not found</h1><p>This product is not available.</p><Link className="button" to="/products">Browse products</Link>
  </section>

  return <ProductDetailContent product={product.data} offers={offers.data?.items ?? []}
    offersPending={offers.isPending} offersError={offers.isError} />
}

function ProductDetailContent({
  product, offers, offersPending, offersError,
}: {
  product: PublicProduct
  offers: DiscoveryProduct[]
  offersPending: boolean
  offersError: boolean
}) {
  const queryClient = useQueryClient()
  const addToCart = useMutation({
    mutationFn: () => addCartItem(product.id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['cart'] }),
  })

  return <section className="product-detail-page">
    <Link className="product-back" to="/products">← Back to products</Link>
    <article className="product-detail-card">
      {product.images[0]
        ? <img className="product-detail-image" src={product.images[0].url} alt={product.name} />
        : <div className="product-detail-placeholder" aria-hidden="true">ShopZA</div>}
      <div className="product-detail-info">
        <p className="product-card-category">{product.categoryName}</p>
        <h1>{product.name}</h1>
        {product.brand && <p className="product-detail-brand">{product.brand}</p>}
        <p>{product.description}</p>
        <div className="product-card-price"><strong>R {product.price.toFixed(2)}</strong>
          {product.compareAtPrice !== null && product.compareAtPrice > product.price &&
            <del>R {product.compareAtPrice.toFixed(2)}</del>}
        </div>
        <p className="product-card-store">Sold by {product.storeName}</p>
        <p className="product-card-stock">{product.availableQuantity > 0
          ? `${product.availableQuantity} available` : 'Currently out of stock'}</p>
        <p className="product-delivery-note">Delivery availability is confirmed at checkout.</p>
        {(product.collectionOnly || !product.hasParcelDetails) && <p className="product-delivery-note">
          {product.collectionOnly ? 'Collection only.' :
            'Parcel details needed — delivery is unavailable; check whether store collection is available.'}
        </p>}
        <button className="button" type="button" disabled={product.availableQuantity <= 0 || addToCart.isPending}
          onClick={() => addToCart.mutate()}>
          {addToCart.isPending ? 'Adding…' : 'Add to cart'}
        </button>
        {addToCart.isSuccess && <p role="status">Added to cart. <Link to="/cart">View cart</Link></p>}
        {addToCart.isError && <p className="form-error" role="alert">{addToCart.error.message}</p>}
        {product.productGroupId && <Link className="button ghost" to={`/compare/${product.productGroupId}`}>
          Compare stores
        </Link>}
      </div>
    </article>
    {product.productGroupId && <>
      {offersPending && <p className="muted" role="status">Checking store offers…</p>}
      {offersError && <p className="form-error" role="alert">We could not load store offers.</p>}
      {!offersPending && !offersError && offers.length === 0 &&
        <p className="panel muted">No other approved store offers are available.</p>}
      {offers.length > 0 && <CompareOffers products={offers} name={product.name} />}
    </>}
  </section>
}

export function ProductComparePage() {
  const { productGroupId = '' } = useParams()
  const { location } = useMarketplaceLocation()
  const offers = useQuery({
    queryKey: ['discovery-compare', productGroupId, location.city, location.province],
    queryFn: ({ signal }) => searchDiscoveryProducts({
      productGroupId,
      deliveryCity: location.city || undefined,
      deliveryProvince: location.province || undefined,
      sort: 'price-low-to-high',
      pageSize: 48,
    }, signal),
    enabled: Boolean(productGroupId),
  })

  if (offers.isPending) return <p className="product-detail-status" role="status">Loading store comparisons…</p>
  if (offers.isError) return <p className="product-detail-status form-error" role="alert">We could not load store comparisons.</p>
  if (!offers.data?.items.length) return <section className="product-detail-status panel">
    <h1>Comparison not available</h1><p>There are no approved store offers for this product.</p>
    <Link className="button" to="/products">Browse products</Link>
  </section>
  return <section className="product-detail-page">
    <Link className="product-back" to={`/products/${offers.data.items[0].id}`}>← Back to product</Link>
    <p className="eyebrow">Compare across shops</p>
    <h1 className="compare-page-title">{offers.data.items[0].name}</h1>
    <CompareOffers products={offers.data.items} name={offers.data.items[0].name} />
  </section>
}
