import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { getCart, removeCartItem, updateCartItem } from './cart-api'

const money = new Intl.NumberFormat('en-ZA', { style: 'currency', currency: 'ZAR' })

export function CartPage() {
  const queryClient = useQueryClient()
  const cart = useQuery({ queryKey: ['cart'], queryFn: getCart })
  const update = useMutation({
    mutationFn: ({ id, quantity }: { id: string; quantity: number }) => updateCartItem(id, quantity),
    onSuccess: async value => {
      queryClient.setQueryData(['cart'], value)
    },
  })
  const remove = useMutation({
    mutationFn: removeCartItem,
    onSuccess: async value => {
      queryClient.setQueryData(['cart'], value)
    },
  })
  const hasItems = cart.data?.stores.some(store => store.items.length > 0) ?? false
  const hasUnavailableItems = cart.data?.stores.some(store =>
    store.items.some(item => !item.available)) ?? false

  return (
    <section className="cart-page">
      <nav className="breadcrumbs"><Link to="/">Home</Link> / Cart</nav>
      <h1>Your cart</h1>
      {cart.isPending && <p role="status" className="muted">Loading your cart…</p>}
      {cart.isError && <div className="panel"><p className="form-error" role="alert">We could not load your cart.</p><button type="button" className="button ghost" onClick={() => void cart.refetch()}>Try again</button></div>}
      {cart.data && !hasItems && <div className="panel"><p>Your cart is empty.</p><Link className="button" to="/">Continue shopping</Link></div>}
      {cart.data && hasItems && <div className="cart-layout">
        <div>
          {cart.data.stores.map(store =>
            <section className="cart-store" key={store.storeId}>
              <header><strong>{store.storeName}</strong><span>{money.format(store.subtotal)}</span></header>
              {store.items.map(item =>
                <div className="cart-line" key={item.id}>
                  <div>
                    <strong>{item.name}</strong>
                    {item.sku && <small>{item.sku}</small>}
                    {!item.available && <p className="form-error" role="alert">{item.unavailableReason}</p>}
                  </div>
                  <div className="cart-line-actions">
                    <label>
                      <span>Qty</span>
                      <input
                        type="number"
                        min="1"
                        value={item.quantity}
                        onChange={event => {
                          const quantity = Number(event.target.value)
                          if (Number.isInteger(quantity) && quantity > 0) update.mutate({ id: item.id, quantity })
                        }}
                      />
                    </label>
                    <strong>{money.format(item.lineTotal)}</strong>
                    <button type="button" className="button ghost" onClick={() => remove.mutate(item.id)}>Remove</button>
                  </div>
                </div>)}
            </section>)}
        </div>
        <aside className="cart-summary">
          <h2>Summary</h2>
          <div><span>Items</span><strong>{money.format(cart.data.subtotal)}</strong></div>
          {hasUnavailableItems
            ? <button type="button" className="button block" disabled>Continue to checkout</button>
            : <Link className="button block" to="/checkout">Continue to checkout</Link>}
        </aside>
      </div>}
      {(update.isError || remove.isError) && <p className="form-error" role="alert">{update.error?.message ?? remove.error?.message}</p>}
    </section>
  )
}
