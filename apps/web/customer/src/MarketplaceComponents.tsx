import { Link } from 'react-router-dom'
import type { DiscoveryProduct, StoreSummary } from './discovery-api'

export function ProductGrid({ products }: { products: DiscoveryProduct[] }) {
  if (products.length === 0) return <p className="panel muted">No products are available in this section yet.</p>
  return <div className="product-grid">
    {products.map(product => <ProductCard key={product.id} product={product} />)}
  </div>
}

export function ProductCard({ product }: { product: DiscoveryProduct }) {
  return <Link className="product-card" to={`/products/${product.id}`}>
    {product.images[0]
      ? <img className="product-card-image" src={product.images[0].url} alt={product.name} loading="lazy" />
      : <div className="product-card-placeholder" aria-hidden="true">ShopZA</div>}
    <div className="product-card-content">
      <p className="product-card-category">{product.categoryName}</p>
      <h2>{product.name}</h2>
      <p className="product-card-store">{product.storeName} · {product.storeCity}</p>
      <div className="product-card-price">
        <strong>R {product.price.toFixed(2)}</strong>
        {product.compareAtPrice !== null && product.compareAtPrice > product.price &&
          <del>R {product.compareAtPrice.toFixed(2)}</del>}
      </div>
      <p className="product-card-stock">{product.availableQuantity > 0
        ? `${product.availableQuantity} available` : 'Currently out of stock'}</p>
      <p className="product-card-coverage">Delivery: {product.deliveryAvailability.toLowerCase()}</p>
      {(product.collectionOnly || !product.hasParcelDetails) &&
        <p className="product-card-coverage">{product.collectionOnly ? 'Collection only' : 'Parcel details needed'}</p>}
      {product.offerCount > 1 && <span className="product-card-offers">Compare {product.offerCount} stores</span>}
    </div>
  </Link>
}

export function StoreGrid({ stores }: { stores: StoreSummary[] }) {
  if (stores.length === 0) return <p className="panel muted">No approved stores match your search yet.</p>
  return <div className="store-grid">
    {stores.map(store => <Link className="store-card" to={`/stores/${encodeURIComponent(store.slug)}`} key={store.id}>
      <div className="store-card-mark" aria-hidden="true">S</div>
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
