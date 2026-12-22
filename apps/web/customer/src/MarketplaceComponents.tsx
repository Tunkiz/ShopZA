import { Link } from 'react-router-dom'
import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { addCartItem } from './cart-api'
import type { DiscoveryProduct, StoreSummary } from './discovery-api'

export function ProductArtwork({ src, name, imageClass, placeholderClass, decorative = false, lazy = false }: {
  src?: string
  name: string
  imageClass?: string
  placeholderClass: string
  decorative?: boolean
  lazy?: boolean
}) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null)
  if (!src || src === failedSrc) return <div className={placeholderClass}
    role={decorative ? undefined : 'img'}
    aria-label={decorative ? undefined : `Image unavailable for ${name}`}
    aria-hidden={decorative || undefined}>{src ? 'Image unavailable' : 'ShopZA'}</div>
  return <img className={imageClass} src={src} alt={decorative ? '' : name}
    loading={lazy ? 'lazy' : undefined} onError={() => setFailedSrc(src)} />
}

export function ProductGrid({ products }: { products: DiscoveryProduct[] }) {
  if (products.length === 0) return <p className="panel muted">No products are available in this section yet.</p>
  return <div className="product-grid">
    {products.map(product => <ProductCard key={product.id} product={product} />)}
  </div>
}

export function ProductCard({ product }: { product: DiscoveryProduct }) {
  const queryClient = useQueryClient()
  const addToCart = useMutation({
    mutationFn: () => addCartItem(product.id),
    onSuccess: cart => queryClient.setQueryData(['cart'], cart),
  })
  return <article className="product-card">
    <Link className="product-card-media" to={`/products/${product.id}`} aria-label={`View ${product.name}`}>
      <ProductArtwork src={product.images[0]?.url} name={product.name} imageClass="product-card-image"
        placeholderClass="product-card-placeholder" lazy />
      {product.offerCount > 1 && <span className="product-card-tag">{product.offerCount} stores</span>}
    </Link>
    <div className="product-card-content">
      <h2><Link to={`/products/${product.id}`}>{product.name}</Link></h2>
      <div className="product-card-price">
        <strong>R {product.price.toFixed(2)}</strong>
        {product.compareAtPrice !== null && product.compareAtPrice > product.price &&
          <del>R {product.compareAtPrice.toFixed(2)}</del>}
      </div>
      <p className="product-card-store">{product.storeName} · {product.storeCity}</p>
      <p className="product-card-stock">{product.availableQuantity > 0
        ? `${product.availableQuantity} available` : 'Currently out of stock'}</p>
      <p className="product-card-coverage">Delivery: {product.deliveryAvailability.toLowerCase()}</p>
      {(product.collectionOnly || !product.hasParcelDetails) &&
        <p className="product-card-coverage">{product.collectionOnly ? 'Collection only' : 'Parcel details needed'}</p>}
      {product.offerCount > 1 && <span className="product-card-offers">Compare {product.offerCount} stores</span>}
      <button className="button product-card-add" type="button" disabled={product.availableQuantity <= 0 || addToCart.isPending}
        onClick={() => addToCart.mutate()}>
        {addToCart.isPending ? 'Adding…' : 'Add to cart'}
      </button>
      {addToCart.isSuccess && <p className="product-card-message" role="status">Added to cart. <Link to="/cart">View cart</Link></p>}
      {addToCart.isError && <p className="form-error" role="alert">{addToCart.error.message}</p>}
    </div>
  </article>
}

export function StoreGrid({ stores }: { stores: StoreSummary[] }) {
  if (stores.length === 0) return <p className="panel muted">No approved stores match your search yet.</p>
  return <div className="store-grid">
    {stores.map(store => <Link className="store-card" to={`/stores/${encodeURIComponent(store.slug)}`} key={store.id}>
      <div className="store-card-mark" aria-hidden="true">{store.name.charAt(0).toUpperCase()}</div>
      <div>
        <h2>{store.name}</h2>
        <p>{store.mainCategory}</p>
        <p>{store.city}, {store.province}</p>
        <small>{store.productCount} approved {store.productCount === 1 ? 'product' : 'products'}
          {store.collectionEnabled ? ' · Collection available' : ''}</small>
      </div>
    </Link>)}
  </div>
}
