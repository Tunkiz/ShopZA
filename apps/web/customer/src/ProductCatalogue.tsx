import { useState } from 'react'
import type { FormEvent } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useParams, useSearchParams } from 'react-router-dom'

type Category = { id: string; name: string; isActive: boolean }
type Product = {
  id: string; storeId: string; storeName: string; categoryId: string; categoryName: string;
  productGroupId: string | null; name: string; slug: string; description: string; sku: string;
  gtin: string | null; brand: string | null; price: number; compareAtPrice: number | null;
  vatCategory: string; availableQuantity: number;
  images: { id: string; url: string; displayOrder: number; isPrimary: boolean }[]
}
type ProductOffer = {
  productId: string; storeId: string; storeName: string; price: number;
  availableQuantity: number; imageUrl: string | null; deliveryAvailability: string
}

export function ProductCatalogue() {
  const [searchParams, setSearchParams] = useSearchParams()
  const categoryId = searchParams.get('categoryId') ?? ''
  const search = searchParams.get('search') ?? ''
  const [searchText, setSearchText] = useState(search)
  const categories = useQuery({
    queryKey: ['catalogue-categories'],
    queryFn: async ({ signal }) => {
      const response = await fetch('/api/v1/categories', { cache: 'no-store', signal })
      if (!response.ok) throw new Error('Categories are unavailable')
      return await response.json() as Category[]
    },
  })
  const products = useQuery({
    queryKey: ['catalogue-products', categoryId, search],
    queryFn: async ({ signal }) => {
      const query = new URLSearchParams()
      if (categoryId) query.set('categoryId', categoryId)
      if (search.trim()) query.set('search', search.trim())
      const suffix = query.size ? `?${query.toString()}` : ''
      const response = await fetch(`/api/v1/products${suffix}`, { cache: 'no-store', signal })
      if (!response.ok) throw new Error('Products are unavailable')
      return await response.json() as Product[]
    },
  })

  function applySearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSearchParams(current => {
      if (searchText.trim()) current.set('search', searchText.trim())
      else current.delete('search')
      return current
    })
  }

  return <section className="product-catalogue">
    <div className="catalogue-heading">
      <div>
        <p className="eyebrow">ShopZA marketplace</p>
        <h1>Shop products</h1>
      </div>
      <form className="catalogue-filters" role="search" onSubmit={applySearch}>
        <label className="sr-only" htmlFor="catalogue-category">Category</label>
        <select id="catalogue-category" value={categoryId} onChange={event => {
          setSearchParams(current => {
            if (event.target.value) current.set('categoryId', event.target.value)
            else current.delete('categoryId')
            return current
          })
        }}>
          <option value="">All categories</option>
          {categories.data?.filter(category => category.isActive).map(category =>
            <option key={category.id} value={category.id}>{category.name}</option>)}
        </select>
        <label className="sr-only" htmlFor="catalogue-search">Search products</label>
        <input id="catalogue-search" value={searchText} maxLength={100}
          placeholder="Search products, brands or shops"
          onChange={event => setSearchText(event.target.value)} />
        <button className="button" type="submit">Search</button>
      </form>
    </div>
    {(categories.isError || products.isError) &&
      <p className="form-error" role="alert">We could not load catalogue data. Please try again.</p>}
    {products.isPending && <p className="muted" role="status">Loading products…</p>}
    {!products.isPending && !categories.isError && !products.isError && (products.data?.length ?? 0) === 0 &&
      <p className="panel muted">No approved products match your search yet.</p>}
    <div className="product-grid">
      {products.data?.map(product => <Link className="product-card" to={`/products/${product.id}`} key={product.id}>
        {product.images[0]
          ? <img className="product-card-image" src={product.images[0].url} alt={product.name} loading="lazy" />
          : <div className="product-card-placeholder" aria-hidden="true">ShopZA</div>}
        <div className="product-card-content">
          <p className="product-card-category">{product.categoryName}</p>
          <h2>{product.name}</h2>
          <p className="product-card-store">{product.storeName}</p>
          <div className="product-card-price">
            <strong>R {product.price.toFixed(2)}</strong>
            {product.compareAtPrice !== null && product.compareAtPrice > product.price &&
              <del>R {product.compareAtPrice.toFixed(2)}</del>}
          </div>
          <p className="product-card-stock">{product.availableQuantity > 0
            ? `${product.availableQuantity} available` : 'Currently out of stock'}</p>
        </div>
      </Link>)}
    </div>
  </section>
}

export function ProductDetail() {
  const { productId = '' } = useParams()
  const product = useQuery({
    queryKey: ['catalogue-product', productId],
    queryFn: async ({ signal }) => {
      const response = await fetch(`/api/v1/products/${encodeURIComponent(productId)}`, {
        cache: 'no-store', signal,
      })
      if (response.status === 404) return null
      if (!response.ok) throw new Error('Product is unavailable')
      return await response.json() as Product
    },
    enabled: Boolean(productId),
  })
  const offers = useQuery({
    queryKey: ['catalogue-product-offers', productId],
    queryFn: async ({ signal }) => {
      const response = await fetch(`/api/v1/products/${encodeURIComponent(productId)}/offers`, {
        cache: 'no-store', signal,
      })
      if (!response.ok) throw new Error('Product offers are unavailable')
      return await response.json() as ProductOffer[]
    },
    enabled: Boolean(product.data?.productGroupId),
  })

  if (product.isPending) return <p className="product-detail-status" role="status">Loading product…</p>
  if (product.isError) return <p className="product-detail-status form-error" role="alert">We could not load this product.</p>
  if (!product.data) return <section className="product-detail-status panel">
    <h1>Product not found</h1><p>This product is not available.</p><Link className="button" to="/products">Browse products</Link>
  </section>

  return <section className="product-detail-page">
    <Link className="product-back" to="/products">← Back to products</Link>
    <article className="product-detail-card">
      {product.data.images[0]
        ? <img className="product-detail-image" src={product.data.images[0].url} alt={product.data.name} />
        : <div className="product-detail-placeholder" aria-hidden="true">ShopZA</div>}
      <div className="product-detail-info">
        <p className="product-card-category">{product.data.categoryName}</p>
        <h1>{product.data.name}</h1>
        {product.data.brand && <p>{product.data.brand}</p>}
        <p>{product.data.description}</p>
        <div className="product-card-price"><strong>R {product.data.price.toFixed(2)}</strong>
          {product.data.compareAtPrice !== null && product.data.compareAtPrice > product.data.price &&
            <del>R {product.data.compareAtPrice.toFixed(2)}</del>}
        </div>
        <p className="product-card-store">Sold by {product.data.storeName}</p>
        <p className="product-card-stock">{product.data.availableQuantity > 0
          ? `${product.data.availableQuantity} available` : 'Currently out of stock'}</p>
        <p className="product-delivery-note">Delivery availability is confirmed at checkout.</p>
      </div>
    </article>
    {product.data.productGroupId && <section className="product-offers">
      <h2>Other stores selling this product</h2>
      {offers.isPending && <p className="muted" role="status">Checking other store offers…</p>}
      {offers.isError && <p className="form-error" role="alert">We could not load other store offers.</p>}
      {offers.data?.length === 0 && <p className="panel muted">No other approved store offers are available.</p>}
      {offers.data?.map(offer => <article className="product-offer" key={offer.productId}>
        {offer.imageUrl && <img src={offer.imageUrl} alt="" />}
        <div><h3>{offer.storeName}</h3>
          <p>{offer.availableQuantity > 0 ? `${offer.availableQuantity} available` : 'Currently out of stock'}</p>
          <small>Delivery {offer.deliveryAvailability.toLowerCase()}</small></div>
        <strong>R {offer.price.toFixed(2)}</strong>
        <Link className="button ghost" to={`/products/${offer.productId}`}>View offer</Link>
      </article>)}
    </section>}
  </section>
}
