import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { AdminApiError } from './identity-api'

type Summary = {
  id: string; orderNumber: string; customerId: string; createdAt: string; grandTotal: number
  currency: string; paymentStatus: string; orderStatus: string; stores: string[]
}
type Page = { items: Summary[]; page: number; pageSize: number; totalCount: number }
type Detail = Omit<Summary, 'stores'> & {
  deliveryCity: string | null; subtotal: number; deliveryTotal: number; discountTotal: number; vatTotal: number
  vendorOrders: Array<{
    id: string; vendorOrderNumber: string; storeName: string; deliveryMethod: string; status: string
    subtotal: number; deliveryFee: number
    items: Array<{ productName: string; sku: string | null; variantSnapshot: string | null; quantity: number; unitPrice: number; lineTotal: number }>
  }>
  history: Array<{ vendorOrderId: string | null; previousStatus: string | null; newStatus: string; createdAt: string }>
  payments: Array<{ id: string; provider: string; providerReference: string | null; status: string; amount: number; currency: string; createdAt: string }>
}

async function get<T>(path: string, signal: AbortSignal): Promise<T> {
  const response = await fetch(path, { credentials: 'same-origin', cache: 'no-store', signal })
  if (!response.ok) throw new AdminApiError(response.status)
  return response.json() as Promise<T>
}
const money = (amount: number, currency: string) => new Intl.NumberFormat('en-ZA', { style: 'currency', currency }).format(amount)
const date = (value: string) => new Date(value).toLocaleString('en-ZA')
function Status({ value }: { value: string }) {
  const tone = ['Succeeded', 'Paid', 'Delivered', 'Collected', 'Refunded', 'Completed'].includes(value) ? 'open'
    : ['Failed', 'PaymentFailed', 'DeliveryFailed', 'Rejected', 'Cancelled'].includes(value) ? 'closed' : 'o'
  return <span className={`pill ${tone}`}>{value}</span>
}

export function AdminOrders() {
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [payment, setPayment] = useState('')
  const params = new URLSearchParams({ page: String(page), pageSize: '10', search, status, payment })
  const list = useQuery({ queryKey: ['admin-orders', page, search, status, payment],
    queryFn: ({ signal }) => get<Page>(`/api/v1/admin/orders?${params}`, signal) })
  const update = (setter: (value: string) => void, value: string) => { setter(value); setPage(1) }
  return <section className="settings-content">
    <p>One customer order can contain several vendor orders. Open an order for the full picture.</p>
    <div className="admin-table">
      <div className="admin-table-tools vendor-review-tools">
        <label>Search orders<input type="search" placeholder="Search order number, customer ID or store" value={search}
          maxLength={100} onChange={event => update(setSearch, event.target.value)} /></label>
        <label>Order status<input value={status} maxLength={100} placeholder="All statuses"
          onChange={event => update(setStatus, event.target.value)} /></label>
        <label>Payment<input value={payment} maxLength={100} placeholder="All payments"
          onChange={event => update(setPayment, event.target.value)} /></label>
      </div>
      {list.isPending && <p className="admin-message" role="status">Loading orders…</p>}
      {list.isError && <p className="admin-message login-error" role="alert">We could not load orders. <button onClick={() => void list.refetch()}>Retry</button></p>}
      {list.data && <><div className="admin-table-scroll"><table><thead><tr>
        <th>Order</th><th>Placed</th><th>Customer ID</th><th>Stores</th><th>Total</th><th>Payment</th><th>Status</th>
      </tr></thead><tbody>{list.data.items.map(order => <tr key={order.id}>
        <td><Link to={`/admin/orders/${order.id}`}>{order.orderNumber}</Link></td><td>{date(order.createdAt)}</td>
        <td>{order.customerId}</td><td>{order.stores.join(', ') || '—'}</td>
        <td>{money(order.grandTotal, order.currency)}</td><td><Status value={order.paymentStatus} /></td><td><Status value={order.orderStatus} /></td>
      </tr>)}</tbody></table></div>
        {list.data.items.length === 0 && <p className="admin-message">No orders found.</p>}
        <div className="admin-pagination"><span>{list.data.totalCount} orders · Page {page}</span><div>
          <button className="admin-button ghost small" disabled={page === 1} onClick={() => setPage(page - 1)}>Previous</button>{' '}
          <button className="admin-button ghost small" disabled={page * list.data.pageSize >= list.data.totalCount}
            onClick={() => setPage(page + 1)}>Next</button></div></div></>}
    </div>
  </section>
}

export function AdminOrderDetail() {
  const { id = '' } = useParams()
  const detail = useQuery({ queryKey: ['admin-order', id],
    queryFn: ({ signal }) => get<Detail>(`/api/v1/admin/orders/${encodeURIComponent(id)}`, signal), retry: false })
  const order = detail.data
  return <section className="settings-content">
    <p><Link to="/admin/orders">Orders</Link> › {order?.orderNumber ?? 'Order detail'}</p>
    {detail.isPending && <p role="status">Loading order…</p>}
    {detail.isError && <p role="alert">{detail.error instanceof AdminApiError && detail.error.status === 404
      ? 'Order not found.' : 'We could not load this order.'} <button onClick={() => void detail.refetch()}>Retry</button></p>}
    {order && <>
      <h2>{order.orderNumber} <Status value={order.orderStatus} /></h2><p>Placed {date(order.createdAt)} · Customer ID {order.customerId}</p>
      <div className="admin-order-layout"><div>
        <div className="admin-table"><div className="admin-table-tools"><b>Vendor orders ({order.vendorOrders.length})</b></div>
          <div className="admin-table-scroll"><table><thead><tr><th>Vendor order</th><th>Items</th><th>Amount</th><th>Status</th></tr></thead>
            <tbody>{order.vendorOrders.map(v => <tr key={v.id}><td><b>{v.vendorOrderNumber}</b><small>{v.storeName} · {v.deliveryMethod}</small></td>
              <td>{v.items.map((item, index) => <div key={index}>{item.quantity} × {item.productName}
                <small>{[item.sku, item.variantSnapshot].filter(Boolean).join(' · ')} · {money(item.unitPrice, order.currency)} each · {money(item.lineTotal, order.currency)}</small></div>)}</td>
              <td>{money(v.subtotal, order.currency)}<small>+ {money(v.deliveryFee, order.currency)} delivery</small></td><td><Status value={v.status} /></td></tr>)}</tbody></table></div></div>
        <article className="panel vendor-detail"><h3>Status history</h3>
          {order.history.length === 0 ? <p>No status history.</p> : <ol>{order.history.map((h, index) => <li key={index}>
            {date(h.createdAt)} · {h.vendorOrderId ? order.vendorOrders.find(v => v.id === h.vendorOrderId)?.vendorOrderNumber ?? 'Vendor order' : 'Order'} · {h.previousStatus ? `${h.previousStatus} → ` : ''}{h.newStatus}
          </li>)}</ol>}</article>
      </div><div>
        <article className="panel vendor-detail"><h3>Payment</h3><dl className="vendor-facts">
          <div><dt>Order payment status</dt><dd><Status value={order.paymentStatus} /></dd></div>
          <div><dt>Items</dt><dd>{money(order.subtotal, order.currency)}</dd></div>
          <div><dt>Delivery</dt><dd>{money(order.deliveryTotal, order.currency)}</dd></div>
          <div><dt>Discount</dt><dd>{money(order.discountTotal, order.currency)}</dd></div>
          <div><dt>VAT included</dt><dd>{money(order.vatTotal, order.currency)}</dd></div>
          <div><dt>Total</dt><dd>{money(order.grandTotal, order.currency)}</dd></div>
        </dl><h4>Payment attempts</h4>{order.payments.length === 0 ? <p>No payment attempts.</p> : order.payments.map(p =>
          <div key={p.id}><p><Status value={p.status} /> · {p.provider} · {money(p.amount, p.currency)} · {date(p.createdAt)}</p>
            <p>Reference: {p.providerReference || 'Not available'}</p></div>)}</article>
        <article className="panel vendor-detail"><h3>Customer</h3><dl className="vendor-facts">
          <div><dt>Customer ID</dt><dd>{order.customerId}</dd></div><div><dt>Delivery city</dt><dd>{order.deliveryCity || 'Not available'}</dd></div>
        </dl></article>
      </div></div>
    </>}
  </section>
}
