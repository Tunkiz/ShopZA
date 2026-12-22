import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { EmailVerifiedPage, RegisterPage, RegistrationPendingPage, ResendVerificationPage, ResendVerificationSentPage, VerifyEmailPage } from './Registration'
import { Page } from './AuthForm'
import { customerDevicesQueryKey, customerProfileQueryKey, customerSessionQueryKey, getCustomerSession, logoutCustomer, logoutCustomerEverywhere } from './identity-api'
import { CustomerProfile } from './CustomerProfile'
import { CustomerSecurity } from './CustomerSecurity'
import { LoginPage } from './Login'
import { ForgotPasswordPage, PasswordResetDonePage, PasswordResetExpiredPage, PasswordResetPage, PasswordResetSentPage } from './PasswordReset'
import { ProductCatalogue, ProductDetail, ProductComparePage } from './ProductCatalogue'
import { MarketplaceHome } from './MarketplaceHome'
import { StoreDirectory, StorePage } from './StoreCatalogue'
import { getFilterOptions } from './discovery-api'
import type { Category } from './discovery-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'
import { CartPage } from './Cart'
import { CheckoutPage } from './Checkout'
import { getCart, mergeGuestCart } from './cart-api'
import { Icon } from './Icons'

function SignedOutPage() {
  const state: unknown = useLocation().state
  if (!state || typeof state !== 'object' || !('signedOut' in state) || state.signedOut !== true) {
    return <Navigate to="/login" replace />
  }
  return (
    <Page title="Account" pageTitle="Signed out">
      <div className="panel">
        <div className="confirmation">
          <h1 tabIndex={-1} autoFocus>Signed out</h1>
          <p className="muted confirmation-copy">You have signed out of your account.</p>
          <Link className="button confirmation-action" to="/login">Sign in</Link>
        </div>
      </div>
    </Page>
  )
}

function App() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const location = useLocation()
  const marketplaceActive = location.pathname === '/' || /^\/(products|stores|compare)(\/|$)/.test(location.pathname)
  const [searchText, setSearchText] = useState('')
  const [searchCategoryId, setSearchCategoryId] = useState('')
  const { location: deliveryLocation, storageError, saveLocation } = useMarketplaceLocation()
  const session = useQuery({
    queryKey: customerSessionQueryKey,
    queryFn: ({ signal }) => getCustomerSession(signal),
    retry: false,
  })
  const cartMerge = useQuery({
    queryKey: ['cart-merge'],
    queryFn: ({ signal }) => mergeGuestCart(signal),
    enabled: session.data === true,
    retry: false,
  })
  const cart = useQuery({
    queryKey: ['cart'],
    queryFn: getCart,
    enabled: marketplaceActive && session.isSuccess && (!session.data || cartMerge.isSuccess),
    retry: false,
  })
  useEffect(() => {
    if (cartMerge.data) void queryClient.invalidateQueries({ queryKey: ['cart'] })
  }, [cartMerge.data, queryClient])
  const categories = useQuery({
    queryKey: ['catalogue-categories'],
    queryFn: async ({ signal }) => {
      const response = await fetch('/api/v1/categories', { cache: 'no-store', signal })
      if (!response.ok) throw new Error('Categories are unavailable')
      return await response.json() as Category[]
    },
    enabled: marketplaceActive,
  })
  const filterOptions = useQuery({
    queryKey: ['discovery-filter-options'],
    queryFn: ({ signal }) => getFilterOptions(signal),
    enabled: marketplaceActive,
  })
  async function finishSignOut() {
    await queryClient.cancelQueries({ queryKey: customerSessionQueryKey })
    await queryClient.cancelQueries({ queryKey: customerProfileQueryKey })
    await queryClient.cancelQueries({ queryKey: customerDevicesQueryKey })
    await queryClient.cancelQueries({ queryKey: ['cart'] })
    await queryClient.cancelQueries({ queryKey: ['cart-merge'] })
    queryClient.removeQueries({ queryKey: customerProfileQueryKey })
    queryClient.removeQueries({ queryKey: customerDevicesQueryKey })
    queryClient.removeQueries({ queryKey: ['cart'] })
    queryClient.removeQueries({ queryKey: ['cart-merge'] })
    queryClient.setQueryData(customerSessionQueryKey, false)
    navigate('/signed-out', { replace: true, state: { signedOut: true } })
  }
  const signOut = useMutation({
    mutationFn: logoutCustomer, retry: false,
    onMutate: async () => { await queryClient.cancelQueries({ queryKey: customerSessionQueryKey }) },
    onSuccess: finishSignOut,
  })
  const signOutEverywhere = useMutation({
    mutationFn: logoutCustomerEverywhere, retry: false,
    onMutate: async () => { await queryClient.cancelQueries({ queryKey: customerSessionQueryKey }) },
    onSuccess: finishSignOut,
  })
  const { reset: resetSignOut } = signOut
  useEffect(() => {
    if (signOut.isSuccess && location.pathname === '/signed-out') resetSignOut()
  }, [location.pathname, resetSignOut, signOut.isSuccess])
  const { reset: resetSignOutEverywhere } = signOutEverywhere
  useEffect(() => {
    if (signOutEverywhere.isSuccess && location.pathname === '/signed-out') resetSignOutEverywhere()
  }, [location.pathname, resetSignOutEverywhere, signOutEverywhere.isSuccess])

  return (
    <div className="app-shell">
      <div className="top-strip"><span>South African marketplace</span><Link to="/stores">Browse stores</Link></div>
      <header className="main-header">
        <Link className="logo" to="/" aria-label="ShopZA home">Shop<b>ZA</b></Link>
        <form className="search" role="search" onSubmit={event => {
          event.preventDefault()
          const query = new URLSearchParams()
          if (searchText.trim()) query.set('search', searchText.trim())
          if (searchCategoryId) query.set('categoryId', searchCategoryId)
          navigate(`/products${query.size ? `?${query.toString()}` : ''}`)
        }}>
          <select aria-label="Search category" value={searchCategoryId} onChange={event => setSearchCategoryId(event.target.value)}>
            <option value="">All categories</option>
            {categories.data?.filter(category => category.isActive).map(category =>
              <option key={category.id} value={category.id}>{category.name}</option>)}
          </select>
          <input aria-label="Search products" placeholder="Search products, brands or shops" maxLength={100}
            value={searchText} onChange={event => setSearchText(event.target.value)} />
          <button type="submit" aria-label="Search"><Icon name="search" /></button>
        </form>
        <form className="header-location" aria-label="Delivery location" onSubmit={event => {
          event.preventDefault()
          const values = new FormData(event.currentTarget)
          saveLocation({
            city: String(values.get('city') ?? ''),
            province: String(values.get('province') ?? ''),
          })
        }}>
          <Icon name="pin" />
          <label>
            <span>Delivery city</span>
            <select name="city" defaultValue={deliveryLocation.city}>
              <option value="">Choose city</option>
              {filterOptions.data?.cities.map(city => <option key={city} value={city}>{city}</option>)}
            </select>
          </label>
          <label>
            <span>Province</span>
            <select name="province" defaultValue={deliveryLocation.province}>
              <option value="">Choose province</option>
              {filterOptions.data?.provinces.map(province => <option key={province} value={province}>{province}</option>)}
            </select>
          </label>
          <button type="submit" title="Save your delivery location">Set</button>
        </form>
        <nav className="header-actions" aria-label="Account">
          <Link className="header-action" to={session.data === true ? '/account/profile' : '/login'} aria-label="Account" title={session.data === true ? 'My account' : 'Sign in'}>
            <Icon name="user" /><span>Account</span>
          </Link>
          {session.data === true && <button type="button" onClick={() => signOut.mutate()} disabled={signOut.isPending || signOutEverywhere.isPending}>
            {signOut.isPending ? 'Signing out…' : 'Sign out'}
          </button>}
          <Link className="header-action" to="/cart" aria-label={cart.isError ? 'Cart, item count unavailable' : cart.data?.itemCount
            ? `Cart, ${cart.data.itemCount} ${cart.data.itemCount === 1 ? 'item' : 'items'}` : 'Cart'}>
            <Icon name="cart" /><span>Cart</span>
            {!cart.isError && Boolean(cart.data?.itemCount) && <span className="cart-badge" aria-hidden="true">{cart.data?.itemCount}</span>}
          </Link>
        </nav>
      </header>
      <nav className="category-nav" aria-label="Shop categories">
        <Link to="/products">All products</Link>
        {categories.data?.map(category =>
          <Link to={`/products?categoryId=${encodeURIComponent(category.id)}`} key={category.id}>{category.name}</Link>)}
        <Link to="/stores">Stores</Link>
      </nav>
      {storageError && <p className="location-storage-warning" role="status">
        Your location could not be saved in this browser; it will be used until you leave this page.
      </p>}
      {filterOptions.isError && <p className="location-storage-warning" role="status">
        Delivery locations are unavailable right now. Product browsing remains available nationwide.
      </p>}
      {marketplaceActive && cart.isError && <div className="auth-page session-feedback">
        <div className="panel">
          <p className="form-error" role="alert">We could not load your cart count.</p>
          <button type="button" className="button ghost" onClick={() => { void cart.refetch() }} disabled={cart.isFetching}>Retry</button>
        </div>
      </div>}
      {(session.isError || signOut.isError || signOut.isPending || cartMerge.isError) && <div className="auth-page session-feedback">
        <div className="panel">
          {cartMerge.isError && <>
            <p className="form-error" role="alert">We could not add your guest cart to your account.</p>
            <button type="button" className="button ghost" onClick={() => { void cartMerge.refetch() }} disabled={cartMerge.isFetching}>Retry</button>
          </>}
          {session.isError && <>
            <p className="form-error" role="alert">We could not check your session. Please try again.</p>
            <button type="button" className="button ghost" onClick={() => { void session.refetch() }} disabled={session.isFetching}>Retry</button>
          </>}
          {signOut.isError && <p className="form-error" role="alert">We could not sign you out. Please try again.</p>}
          {signOut.isPending && <p className="muted" role="status">Signing you out…</p>}
        </div>
      </div>}
      <main>
        <Routes>
          <Route path="/" element={<MarketplaceHome />} />
          <Route path="/products" element={<ProductCatalogue />} />
          <Route path="/products/:productId" element={<ProductDetail />} />
          <Route path="/compare/:productGroupId" element={<ProductComparePage />} />
          <Route path="/stores" element={<StoreDirectory />} />
          <Route path="/stores/:slug" element={<StorePage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/forgot-password" element={<ForgotPasswordPage />} />
          <Route path="/forgot-password/sent" element={<PasswordResetSentPage />} />
          <Route path="/reset-password" element={<PasswordResetPage />} />
          <Route path="/reset-password/done" element={<PasswordResetDonePage />} />
          <Route path="/reset-password/expired" element={<PasswordResetExpiredPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/registration-pending" element={<RegistrationPendingPage />} />
          <Route path="/verify-email" element={<VerifyEmailPage />} />
          <Route path="/resend-verification" element={<ResendVerificationPage />} />
          <Route path="/resend-verification-sent" element={<ResendVerificationSentPage />} />
          <Route path="/email-verified" element={<EmailVerifiedPage />} />
          <Route path="/signed-out" element={<SignedOutPage />} />
          <Route path="/cart" element={<CartPage />} />
          <Route path="/checkout" element={<CheckoutPage />} />
          <Route path="/account/profile" element={session.isPending ? <p role="status">Checking your session…</p> : session.data === true ? <CustomerProfile /> : session.isError || signOut.isPending || signOut.isSuccess || signOutEverywhere.isPending || signOutEverywhere.isSuccess ? null : <Navigate to="/login" replace />} />
          <Route path="/account/security" element={session.isPending ? <p role="status">Checking your session…</p> : session.data === true ? <CustomerSecurity signOutEverywhere={signOutEverywhere} /> : session.isError || signOut.isPending || signOut.isSuccess || signOutEverywhere.isPending || signOutEverywhere.isSuccess ? null : <Navigate to="/login" replace />} />
          <Route path="*" element={<MarketplaceHome />} />
        </Routes>
      </main>
      <footer className="site-footer">
        <div className="site-footer-content">
          <div><Link className="logo" to="/">Shop<b>ZA</b></Link>
            <p>South Africa's multi-vendor marketplace. Products from real shops across the country, in one cart.</p></div>
          <div><h2>Shop</h2><Link to="/products">All products</Link><Link to="/stores">Stores</Link>
            <Link to="/products?dealsOnly=true">Best deals</Link></div>
          <div><h2>Account</h2><Link to="/account/profile">My account</Link><Link to="/cart">Cart</Link></div>
        </div>
        <div className="site-footer-copy">© ShopZA</div>
      </footer>
    </div>
  )
}

export default App