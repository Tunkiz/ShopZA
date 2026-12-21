import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { getDiscoveryHome } from './discovery-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'
import { ProductGrid, StoreGrid } from './MarketplaceComponents'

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

  return <div className="marketplace-home">
    <section className="marketplace-hero">
      <div>
        <p className="eyebrow">South African marketplace</p>
        <h1>Every shop.<br /><span>More ways to find it.</span></h1>
        <p>Discover products from approved stores across South Africa and compare offers in one place.</p>
        <div className="marketplace-hero-actions">
          <Link className="button" to="/products">Shop products</Link>
          <Link className="button ghost" to="/stores">Browse stores</Link>
        </div>
      </div>
      <div className="marketplace-hero-note">
        <strong>{location.city && location.province ? `Browsing ${location.city}, ${location.province}` : 'Browse nationwide'}</strong>
        <p>Delivery is confirmed only when a store's configured service area matches.</p>
      </div>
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
        <div><p className="eyebrow">Compare across shops</p><h2>More stores to compare</h2></div>
        <Link to="/products?sort=popular">See all</Link>
      </div>
      <ProductGrid products={home.data.popularProducts} />
    </section>

    <section className="marketplace-section">
      <div className="marketplace-section-heading">
        <div><p className="eyebrow">Worth a closer look</p><h2>Current deals</h2></div>
        <Link to="/products?dealsOnly=true">All deals</Link>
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
