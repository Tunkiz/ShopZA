import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { createCheckoutQuote } from './checkout-api'
import { getCart } from './cart-api'
import { customerSessionQueryKey, getCustomerSession } from './identity-api'
import { useMarketplaceLocation } from './MarketplaceLocationContext'

const money = new Intl.NumberFormat('en-ZA', { style: 'currency', currency: 'ZAR' })

export function CheckoutPage() {
  const { location } = useMarketplaceLocation()
  const [fulfilmentMethod, setFulfilmentMethod] =
    useState<'Delivery' | 'Collection'>('Delivery')
  const [deliveryCity, setDeliveryCity] = useState(location.city)
  const [deliveryProvince, setDeliveryProvince] = useState(location.province)
  const cart = useQuery({ queryKey: ['cart'], queryFn: getCart })
  const session = useQuery({
    queryKey: customerSessionQueryKey,
    queryFn: ({ signal }) => getCustomerSession(signal),
    retry: false,
  })
  const quote = useMutation({
    mutationFn: createCheckoutQuote,
  })

  const hasItems = cart.data?.stores.some(store => store.items.length > 0) ?? false
  const hasUnavailableItems = cart.data?.stores.some(store =>
    store.items.some(item => !item.available)) ?? false

  function getQuote(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    quote.reset()
    quote.mutate(fulfilmentMethod === 'Delivery'
      ? { fulfilmentMethod, deliveryCity: deliveryCity.trim(), deliveryProvince: deliveryProvince.trim() }
      : { fulfilmentMethod })
  }

  return (
    <section className="checkout-page">
      <nav className="breadcrumbs"><Link to="/">Home</Link> / <Link to="/cart">Cart</Link> / Checkout</nav>
      <div className="checkout-heading">
        <div><p className="eyebrow">Cart · Checkout</p><h1>Checkout</h1></div>
        <Link to="/cart">Return to cart</Link>
      </div>
      {cart.isPending && <p role="status" className="muted">Loading your cart…</p>}
      {cart.isError && <div className="panel">
        <p className="form-error" role="alert">We could not load your cart.</p>
        <button type="button" className="button ghost" onClick={() => void cart.refetch()}>Try again</button>
      </div>}
      {cart.data && !hasItems && <div className="panel">
        <p>Your cart is empty.</p><Link className="button" to="/cart">Return to cart</Link>
      </div>}
      {cart.data && hasItems && <>
        {!session.isPending && session.data !== true && <div className="checkout-signin">
          <strong>Sign in to pay</strong>
          <p>You can get a checkout quote first. Your cart stays in this browser; sign in or create an account before placing an order.</p>
          <div><Link className="button ghost" to="/login">Sign in</Link>
            <Link className="button ghost" to="/register">Create an account</Link></div>
        </div>}
        <form className="checkout-layout" onSubmit={event => void getQuote(event)}>
          <div className="checkout-sections">
            <fieldset className="panel checkout-method">
              <legend>Delivery method</legend>
              <label className={`checkout-option ${fulfilmentMethod === 'Delivery' ? 'selected' : ''}`}>
                <input type="radio" name="fulfilmentMethod" value="Delivery"
                  checked={fulfilmentMethod === 'Delivery'}
                  onChange={() => { setFulfilmentMethod('Delivery'); quote.reset() }} />
                <span><strong>Home delivery</strong><small>Each store ships its own parcel; delivery is priced per store.</small></span>
              </label>
              <label className={`checkout-option ${fulfilmentMethod === 'Collection' ? 'selected' : ''}`}>
                <input type="radio" name="fulfilmentMethod" value="Collection"
                  checked={fulfilmentMethod === 'Collection'}
                  onChange={() => { setFulfilmentMethod('Collection'); quote.reset() }} />
                <span><strong>Click &amp; collect</strong><small>Collect from each store when your items are ready.</small></span>
              </label>
              {fulfilmentMethod === 'Delivery' && <div className="checkout-location">
                <label className="field"><span>Delivery city</span>
                  <input required maxLength={100} value={deliveryCity}
                    onChange={event => { setDeliveryCity(event.target.value); quote.reset() }} />
                </label>
                <label className="field"><span>Province</span>
                  <input required maxLength={40} value={deliveryProvince}
                    onChange={event => { setDeliveryProvince(event.target.value); quote.reset() }} />
                </label>
              </div>}
            </fieldset>
            {quote.isError && <p className="form-error" role="alert">
              {quote.error instanceof Error ? quote.error.message : 'We could not prepare your checkout quote.'}
            </p>}
            {quote.data && <section className="panel checkout-result" aria-live="polite">
              <h2>Your quote</h2>
              {quote.data.stores.map(store => <div className="checkout-store" key={store.storeId}>
                <header><strong>{store.storeName}</strong>
                  <strong>{money.format(store.itemSubtotal)}</strong></header>
                {store.items.map(item => <p key={item.cartItemId}>
                  {item.name} × {item.quantity}<span>{money.format(item.lineTotal)}</span>
                </p>)}
                <p>{quote.data.fulfilmentMethod === 'Collection' ? 'Collection' : 'Delivery'}
                  <span>{store.deliveryFee === null
                    ? 'Not available'
                    : money.format(store.deliveryFee)}</span>
                </p>
                {!store.available && <p className="form-error" role="alert">{store.unavailableReason ?? 'This option is not available.'}</p>}
              </div>)}
              <div className="checkout-total"><strong>Items</strong><strong>{money.format(quote.data.itemSubtotal)}</strong></div>
              {quote.data.grandTotal !== null
                ? <div className="checkout-total"><strong>Total</strong><strong>{money.format(quote.data.grandTotal)}</strong></div>
                : <p className="form-error" role="status">{quote.data.fulfilmentMethod === 'Delivery'
                  ? 'A delivery price is unavailable. Choose collection or try again later.'
                  : 'Collection is unavailable at one or more stores.'}</p>}
              <p className="muted">Prices include VAT. This quote expires at {new Date(quote.data.expiresAt).toLocaleTimeString('en-ZA')}.</p>
            </section>}
            <section className="panel checkout-next-step">
              <h2>Payment</h2>
              <p>Payment and order confirmation are not available yet. No payment details are collected on this page.</p>
            </section>
          </div>
          <aside className="cart-summary">
            <h2>Order summary</h2>
            <div><span>Items</span><strong>{money.format(cart.data.subtotal)}</strong></div>
            <div><span>Delivery</span><strong>{quote.data?.deliveryTotal === null || !quote.data
              ? 'At checkout' : money.format(quote.data.deliveryTotal)}</strong></div>
            <button type="submit" className="button block"
              disabled={cart.isPending || hasUnavailableItems || quote.isPending ||
                (fulfilmentMethod === 'Delivery' && (!deliveryCity.trim() || !deliveryProvince.trim()))}>
              {quote.isPending ? 'Getting price…' :
                fulfilmentMethod === 'Collection' ? 'Get collection total' : 'Get delivery price'}
            </button>
            {hasUnavailableItems && <p className="form-error" role="alert">
              Resolve unavailable cart items before requesting a quote.
            </p>}
          </aside>
        </form>
      </>}
    </section>
  )
}
