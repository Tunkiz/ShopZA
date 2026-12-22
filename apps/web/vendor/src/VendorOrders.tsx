import { useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  ApiError, getVendorOrder, getVendorOrders, performVendorOrderAction,
} from './identity-api'
import type {
  VendorOrder, VendorOrderAction, VendorOrderStatus,
} from './identity-api'
import './VendorOrders.css'

type Props = {
  orderId?: string
  onSignOut: () => void
  onMfaSetup: () => void
  pending: boolean
  signOutError: string
}

const statuses: { value: VendorOrderStatus; label: string }[] = [
  { value: 'PendingPayment', label: 'Payment pending' },
  { value: 'PaymentFailed', label: 'Payment failed' },
  { value: 'AwaitingVendorAcceptance', label: 'Awaiting your acceptance' },
  { value: 'Accepted', label: 'Accepted' },
  { value: 'Preparing', label: 'Preparing' },
  { value: 'ReadyForCollection', label: 'Ready for collection' },
  { value: 'Collected', label: 'Collected' },
  { value: 'OutForDelivery', label: 'Out for delivery' },
  { value: 'Delivered', label: 'Delivered' },
  { value: 'DeliveryFailed', label: 'Delivery failed' },
  { value: 'Rejected', label: 'Rejected by you' },
  { value: 'Cancelled', label: 'Cancelled' },
  { value: 'RefundPending', label: 'Refund pending' },
  { value: 'Refunded', label: 'Refunded' },
]

const statusLabel = (status: VendorOrderStatus) =>
  statuses.find(item => item.value === status)?.label ?? status
const money = (value: number) => new Intl.NumberFormat('en-ZA', {
  style: 'currency', currency: 'ZAR', minimumFractionDigits: 2, maximumFractionDigits: 2,
}).format(value)
const dateTime = (value: string) => {
  const date = new Date(value)
  return Number.isNaN(date.valueOf()) ? value : date.toLocaleString('en-ZA', {
    day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit',
  })
}
const allowedActions = (order: VendorOrder): VendorOrderAction[] => {
  if (order.status === 'AwaitingVendorAcceptance') return ['accept', 'reject']
  if (order.status === 'Accepted') return ['preparing', 'cancel']
  if (order.status === 'Preparing') return ['ready', 'cancel']
  if (order.status === 'ReadyForCollection' && order.deliveryMethod === 'StoreCollection') return ['collected']
  return []
}

function statusTone(status: VendorOrderStatus) {
  if (['PaymentFailed', 'DeliveryFailed', 'Rejected', 'Cancelled', 'Refunded'].includes(status))
    return 'status-negative'
  if (['Collected', 'Delivered'].includes(status)) return 'status-positive'
  return ''
}

function progressIndex(status: VendorOrderStatus) {
  if (['PendingPayment', 'PaymentFailed', 'DeliveryFailed', 'Rejected', 'Cancelled', 'RefundPending', 'Refunded'].includes(status))
    return -1
  if (status === 'AwaitingVendorAcceptance') return 0
  if (status === 'Accepted') return 1
  if (status === 'Preparing') return 2
  if (status === 'ReadyForCollection') return 3
  return 4
}

export function VendorOrders({ orderId, onSignOut, onMfaSetup, pending, signOutError }: Props) {
  const [status, setStatus] = useState<VendorOrderStatus | ''>('')
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [list, setList] = useState<Awaited<ReturnType<typeof getVendorOrders>> | null>(null)
  const [order, setOrder] = useState<VendorOrder | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [actionError, setActionError] = useState('')
  const [notice, setNotice] = useState('')
  const [reasonAction, setReasonAction] = useState<'reject' | 'cancel' | null>(null)
  const [reason, setReason] = useState('')
  const [saving, setSaving] = useState(false)
  const [reload, setReload] = useState(0)

  useEffect(() => {
    document.title = orderId ? 'Order details - ShopZA Vendor' : 'Orders - ShopZA Vendor'
  }, [orderId])

  useEffect(() => {
    const controller = new AbortController()
    const request = orderId
      ? getVendorOrder(orderId, controller.signal).then(value => { setOrder(value); setList(null) })
      : getVendorOrders(status || undefined, page, controller.signal)
        .then(value => { setList(value); setOrder(null) })
    request.catch(failure => {
      if (controller.signal.aborted) return
      setError(failure instanceof ApiError && failure.status === 404 && orderId
        ? 'This order could not be found. It may have been removed or is no longer available to your account.'
        : failure instanceof ApiError && failure.status === 403
          ? 'Order management is available after your vendor and store have been approved.'
          : 'We could not load orders. Please try again.')
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false)
    })
    return () => controller.abort()
  }, [orderId, page, reload, status])

  const filteredItems = useMemo(() => {
    const query = search.trim().toLocaleLowerCase()
    return (list?.items ?? []).filter(item => !query ||
      `${item.vendorOrderNumber} ${item.orderNumber} ${item.storeName}`.toLocaleLowerCase().includes(query))
      .slice().sort((left, right) =>
        Number(right.status === 'AwaitingVendorAcceptance') - Number(left.status === 'AwaitingVendorAcceptance') ||
        Date.parse(right.createdAt) - Date.parse(left.createdAt))
  }, [list, search])

  function retry() {
    setError('')
    setLoading(true)
    setReload(value => value + 1)
  }

  async function runAction(action: VendorOrderAction, actionReason?: string) {
    if (!order || !allowedActions(order).includes(action) || saving) return
    setSaving(true)
    setActionError('')
    setNotice('')
    try {
      await performVendorOrderAction(order.vendorOrderId, action, actionReason)
      setReasonAction(null)
      setReason('')
      setNotice('Order updated.')
      setLoading(true)
      setReload(value => value + 1)
    } catch (failure) {
      setActionError(failure instanceof ApiError && failure.status === 409
        ? 'This order changed before your action was saved. Its latest status is being refreshed.'
        : 'We could not update this order. Please try again.')
      if (failure instanceof ApiError && failure.status === 409) {
        setLoading(true)
        setReload(value => value + 1)
      }
    } finally {
      setSaving(false)
    }
  }

  function submitReason(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (reasonAction && reason.trim()) void runAction(reasonAction, reason.trim())
  }

  const heading = orderId ? 'Order details' : 'Orders'
  return <section className="portal-content vendor-orders">
    <header className="vendor-header">
      <div><p>Vendor portal</p><h1>{heading}</h1></div>
      <div className="header-actions">
        <button type="button" onClick={onMfaSetup}>Security settings</button>
        <button type="button" onClick={onSignOut} disabled={pending}>{pending ? 'Signing out…' : 'Sign out'}</button>
      </div>
    </header>
    {signOutError && <p className="portal-alert" role="alert">{signOutError}</p>}
    {orderId && <p className="orders-back"><a href="/orders">← Back to orders</a></p>}
    {error && <div className="orders-state" role="alert"><p>{error}</p><button className="secondary-button" type="button" onClick={retry}>Retry</button></div>}
    {!error && loading && <p className="portal-message" role="status">Loading {orderId ? 'order details' : 'orders'}…</p>}
    {!error && !loading && !orderId && list && <section className="panel">
      <div className="panel-heading orders-panel-heading">
        <div><p>Fulfilment</p><h2>Your orders</h2></div>
        <button className="secondary-button" type="button" onClick={retry}>Refresh</button>
      </div>
      {notice && <p className="portal-notice" role="status">{notice}</p>}
      <div className="orders-toolbar">
        <label className="portal-field"><span>Search this page</span>
          <input type="search" value={search} onChange={event => setSearch(event.target.value)}
            placeholder="Order number or store on this page" />
        </label>
        <label className="portal-field"><span>Filter by status</span>
          <select value={status} onChange={event => {
            setError('')
            setLoading(true)
            setPage(1)
            setStatus(event.target.value as VendorOrderStatus | '')
          }}>
            <option value="">All statuses</option>
            {statuses.map(item => <option key={item.value} value={item.value}>{item.label}</option>)}
          </select>
        </label>
      </div>
      {filteredItems.length === 0
        ? <div className="orders-empty" role="status">
          <h3>{list.totalCount === 0 && !status && !search ? 'No orders yet' : 'No orders found'}</h3>
          <p>{list.totalCount === 0 && !status && !search
            ? 'New orders for your stores will appear here.'
            : 'Try clearing your search or choosing a different status.'}</p>
          {(status || search) && <button className="secondary-button" type="button" onClick={() => {
            setSearch('')
            if (status) {
              setError('')
              setLoading(true)
              setStatus('')
            }
          }}>Clear filters</button>}
        </div>
        : <>
          <p className="orders-result-count" aria-live="polite">
            Showing {filteredItems.length} of {list.totalCount} orders
          </p>
          <div className="orders-table-wrap">
            <table className="orders-table">
              <thead><tr><th scope="col">Order</th><th scope="col">Store</th><th scope="col">Hand-over</th>
                <th scope="col">Amount</th><th scope="col">Status</th></tr></thead>
              <tbody>{filteredItems.map(item => <tr key={item.vendorOrderId}>
                <th scope="row"><a href={`/orders/${encodeURIComponent(item.vendorOrderId)}`}>
                  {item.vendorOrderNumber}</a><small>{item.orderNumber} · {dateTime(item.createdAt)}</small></th>
                <td>{item.storeName}</td><td>{item.deliveryMethod === 'StoreCollection' ? 'Store collection' : item.deliveryMethod}</td>
                <td>{money(item.subtotal)}</td><td><span className={`status-pill ${statusTone(item.status)}`}>
                  {statusLabel(item.status)}</span></td>
              </tr>)}</tbody>
            </table>
          </div>
          {list.totalCount > 0 && <nav className="orders-pagination" aria-label="Order pages">
            <span>Page {list.page} of {Math.ceil(list.totalCount / list.pageSize)}</span>
            <div>
              <button className="secondary-button" type="button" disabled={loading || list.page <= 1}
                onClick={() => { setError(''); setLoading(true); setPage(value => Math.max(1, value - 1)) }}>
                Previous
              </button>
              <button className="secondary-button" type="button" disabled={loading ||
                list.page * list.pageSize >= list.totalCount}
                onClick={() => { setError(''); setLoading(true); setPage(value => value + 1) }}>
                Next
              </button>
            </div>
          </nav>}
        </>}
    </section>}
    {!error && !loading && orderId && order && <OrderDetails order={order} saving={saving}
      actionError={actionError} notice={notice} reasonAction={reasonAction} reason={reason}
      setReason={setReason} setReasonAction={setReasonAction} onSubmitReason={submitReason}
      onAction={action => { void runAction(action) }} onRetry={retry} />}
  </section>
}

type OrderDetailsProps = {
  order: VendorOrder
  saving: boolean
  actionError: string
  notice: string
  reasonAction: 'reject' | 'cancel' | null
  reason: string
  setReason: (value: string) => void
  setReasonAction: (action: 'reject' | 'cancel' | null) => void
  onSubmitReason: (event: FormEvent<HTMLFormElement>) => void
  onAction: (action: VendorOrderAction) => void
  onRetry: () => void
}

function OrderDetails({
  order, saving, actionError, notice, reasonAction, reason, setReason, setReasonAction,
  onSubmitReason, onAction, onRetry,
}: OrderDetailsProps) {
  const allowed = allowedActions(order)
  const label: Partial<Record<VendorOrderAction, string>> = {
    accept: 'Accept order', reject: 'Reject order', preparing: 'Start preparing',
    ready: 'Mark as ready for collection', collected: 'Customer has collected', cancel: 'Cancel order',
  }

  return <div className="orders-detail">
    <div className="orders-detail-title">
      <div><p>{order.orderNumber} · {order.storeName}</p>
        <h2>{order.vendorOrderNumber}</h2></div>
      <span className={`status-pill ${statusTone(order.status)}`}>{statusLabel(order.status)}</span>
    </div>
    {notice && <p className="portal-notice" role="status">{notice}</p>}
    {actionError && <div className="orders-state" role="alert"><p>{actionError}</p>
      <button className="secondary-button" type="button" onClick={onRetry}>Refresh order</button></div>}
    {order.status === 'AwaitingVendorAcceptance' && <aside className="orders-deadline">
      <strong>This order is waiting for you</strong>
      {order.acceptanceDeadline && <span>Acceptance deadline: {dateTime(order.acceptanceDeadline)}</span>}
    </aside>}
    {progressIndex(order.status) >= 0 && <ol className="orders-progress" aria-label="Order progress">
      {['Awaiting', 'Accepted', 'Preparing', 'Ready', 'Handed over'].map((step, index) => <li
        key={step} className={index < progressIndex(order.status) ? 'complete' :
          index === progressIndex(order.status) ? 'current' : ''}
        aria-current={index === progressIndex(order.status) ? 'step' : undefined}>{step}</li>)}
    </ol>}
    <div className="orders-detail-grid">
      <div className="orders-main-column">
        <section className="panel">
          <div className="panel-heading"><div><p>Order contents</p><h2>Items to pack</h2></div></div>
          <div className="orders-table-wrap">
            <table className="orders-table">
              <thead><tr><th scope="col">Product</th><th scope="col">SKU</th>
                <th scope="col">Quantity</th><th scope="col">Unit price</th><th scope="col">Total</th></tr></thead>
              <tbody>{order.items.map((item, index) => <tr key={`${item.sku}-${index}`}>
                <th scope="row">{item.productName}</th><td>{item.sku}</td><td>{item.quantity}</td>
                <td>{money(item.unitPrice)}</td><td>{money(item.lineTotal)}</td>
              </tr>)}</tbody>
            </table>
          </div>
          <dl className="orders-totals">
            <div><dt>Items</dt><dd>{money(order.subtotal)}</dd></div>
            <div><dt>Delivery</dt><dd>{order.deliveryFee === 0 ? 'Free' : money(order.deliveryFee)}</dd></div>
          </dl>
        </section>
        <section className="panel orders-history">
          <div className="panel-heading"><div><p>Order activity</p><h2>History</h2></div></div>
          {order.history.length === 0 ? <p className="empty-state">No status changes have been recorded.</p>
            : <ol>{order.history.slice().reverse().map((entry, index) => <li key={`${entry.createdAt}-${index}`}>
              <strong>{entry.previousStatus
                ? `${statusLabel(entry.previousStatus)} → ${statusLabel(entry.newStatus)}`
                : statusLabel(entry.newStatus)}</strong>
              <time dateTime={entry.createdAt}>{dateTime(entry.createdAt)}</time>
            </li>)}</ol>}
        </section>
      </div>
      <aside className="orders-side-column">
        <section className="panel">
          <div className="panel-heading"><div><p>Fulfilment</p><h2>Hand-over</h2></div></div>
          <dl className="orders-info">
            <div><dt>Method</dt><dd>{order.deliveryMethod === 'StoreCollection' ? 'Store collection' : order.deliveryMethod}</dd></div>
            <div><dt>Store</dt><dd>{order.storeName}</dd></div>
            <div><dt>Placed</dt><dd>{dateTime(order.createdAt)}</dd></div>
          </dl>
        </section>
        <section className="panel orders-actions">
          <div className="panel-heading"><div><p>Next step</p><h2>Order actions</h2></div></div>
          {allowed.length > 0 ? <div className="orders-action-buttons">
            {allowed.map(action => <button key={action}
              className={['accept', 'preparing', 'ready', 'collected'].includes(action) ? 'primary-button' : 'secondary-button'}
              type="button" disabled={saving} onClick={() => {
                if (action === 'reject' || action === 'cancel') {
                  setReasonAction(action)
                  return
                }
                onAction(action)
              }}>{saving ? 'Updating…' : label[action]}</button>)}
          </div> : <p className="empty-state">No actions are available for this order status.</p>}
          {reasonAction && allowed.includes(reasonAction) && <form className="orders-reason-form" onSubmit={onSubmitReason}>
            <label className="portal-field"><span>{reasonAction === 'reject' ? 'Reason for rejecting' : 'Reason for cancelling'}</span>
              <textarea required minLength={10} maxLength={500} value={reason}
                onChange={event => setReason(event.target.value)} />
            </label>
            <div className="orders-reason-buttons">
              <button className="secondary-button" type="button" disabled={saving} onClick={() => {
                setReasonAction(null)
                setReason('')
              }}>Keep order</button>
              <button className="primary-button" type="submit" disabled={saving || reason.trim().length < 10}>
                {saving ? 'Submitting…' : reasonAction === 'reject' ? 'Submit rejection' : 'Submit cancellation'}
              </button>
            </div>
          </form>}
        </section>
      </aside>
    </div>
  </div>
}
