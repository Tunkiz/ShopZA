import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { getDiscoveryHome } from './discovery-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'
import { ProductArtwork, ProductGrid, StoreGrid } from './MarketplaceComponents'

export function MarketplaceHome() {
  const { location } = useMarketplaceLocation()
  const home = useQuery({
    queryKey: ['discovery-home', location.city, location.province],
    queryFn: ({ signal }) => getDiscoveryHome(location.city, location.province, signal),
  })

  if (home.isPending) return <section className="marketplace-home" role="status">Loading the marketplace…</section>
  if (home.isError) return <section className="marketplace-home">
    <p className="form-error" role="alert">We could not load marketplace recommendations.</p>
    <button className="button ghost" type="button" onClick={() => { void home.refetch() }}>Try again</button>
  </section>

  const picturedProducts = [...home.data.popularProducts, ...home.data.recentProducts, ...home.data.deals]
    .filter(product => product.images.length > 0)
  const heroProducts = picturedProducts
    .filter((product, index) => picturedProducts.findIndex(other => other.id === product.id) === index)
    .slice(0, 5)
  return <div className="marketplace-home">
    <section className="marketplace-hero">
      <div>
        <h1>Every shop.<br /><span>One checkout.</span></h1>
        <p>Discover, compare and buy from real shops across South Africa — all in one place.</p>
        <div className="marketplace-hero-actions">
          <Link className="button" to="/products">Start shopping</Link>
          <Link className="button ghost" to="/stores">Browse stores</Link>
        </div>
      </div>
      {heroProducts.length > 0 && <div className="marketplace-hero-products">
        {heroProducts.map(product => <Link className="marketplace-hero-product" key={product.id} to={`/products/${product.id}`}>
          <ProductArtwork src={product.images[0].url} name={product.name} placeholderClass="marketplace-hero-placeholder" decorative />
          <strong>{product.name}</strong><small>R {product.price.toFixed(2)}</small>
        </Link>)}
      </div>}
    </section>

    <section className="marketplace-trust" aria-label="How shopping works">
      <div><strong>Many shops, one cart</strong><span>Shop from different stores</span></div>
      <div><strong>Compare prices</strong><span>See available store offers</span></div>
      <div><strong>Delivery or collect</strong><span>Options shown at checkout</span></div>
    </section>
    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <div><p className="eyebrow">Browse by department</p><h2>Explore categories</h2></div>
        <Link to="/products">All products</Link>
      </div>
      <div className="category-tiles">
        {home.data.categories.map(category => <Link to={`/products?categoryId=${encodeURIComponent(category.id)}`} key={category.id}>
          <span aria-hidden="true">✦</span>{category.name}
        </Link>)}
      </div>
    </section>

    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <h2>Popular near you</h2>
        <Link to="/products?sort=popular">See all →</Link>
      </div>
      <ProductGrid products={home.data.popularProducts} />
    </section>

    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <h2>Compare &amp; save</h2>
        <Link to="/products?dealsOnly=true">All deals →</Link>
      </div>
      <ProductGrid products={home.data.deals} />
    </section>

    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <div><p className="eyebrow">Recently added</p><h2>New to ShopZA</h2></div>
        <Link to="/products?sort=recent">See all</Link>
      </div>
      <ProductGrid products={home.data.recentProducts} />
    </section>

    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <div><p className="eyebrow">Shop local</p><h2>Stores to explore</h2></div>
        <Link to="/stores">All stores</Link>
      </div>
      <StoreGrid stores={home.data.stores} />
    </section>
  </div>
}
