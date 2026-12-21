import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AdminApiError, approveStore, getAdminStores, rejectStore } from './identity-api'

export function AdminStores() {
  const [status, setStatus] = useState('Pending')
  const [reasons, setReasons] = useState<Record<string, string>>({})
  const [message, setMessage] = useState('')
  const client = useQueryClient()
  const stores = useQuery({
    queryKey: ['admin-stores', status],
    queryFn: ({ signal }) => getAdminStores(status, signal),
  })
  const mutation = useMutation({
    mutationFn: (run: () => Promise<Response>) => run(),
    onSuccess: async () => {
      setMessage('Store review action saved.')
      await client.invalidateQueries({ queryKey: ['admin-stores'] })
      await client.invalidateQueries({ queryKey: ['admin-vendors'] })
      await client.invalidateQueries({ queryKey: ['admin-vendor'] })
    },
    onError: failure => setMessage(failure instanceof AdminApiError && failure.status === 409
      ? 'The vendor must be approved before this store can be reviewed.'
      : 'The store review action failed. Please try again.'),
  })
  return <section className="settings-content vendor-review">
    <div className="admin-table-tools vendor-review-tools">
      <label>Store status
        <select value={status} onChange={event => setStatus(event.target.value)}>
          <option value="Pending">Pending</option><option value="Approved">Approved</option>
          <option value="Rejected">Rejected</option><option value="">All statuses</option>
        </select>
      </label>
      <button className="admin-button ghost small" onClick={() => void stores.refetch()}>Refresh</button>
    </div>
    {message && <p className="admin-message" role="status">{message}</p>}
    {stores.isPending && <p className="admin-message" role="status">Loading stores…</p>}
    {stores.isError && <p className="admin-message login-error" role="alert">We could not load stores.</p>}
    <div className="vendor-store-review-list">
      {stores.data?.map(store => <article className="panel" key={store.id}>
        <div className="vendor-detail-heading"><div><p>{store.status}</p><h2>{store.name || 'First store'}</h2></div>
          {store.status !== 'Approved' && <button className="admin-button" disabled={mutation.isPending}
            onClick={() => mutation.mutate(() => approveStore(store.id))}>Approve</button>}
        </div>
        <p>{store.address}, {store.city}, {store.province}</p>
        <p>{store.mainCategory} · {store.collectionEnabled ? 'Collection enabled' : 'Delivery only'}</p>
        <p>{store.serviceAreas.map(area => `${area.areaType}: ${area.areaValue}`).join(' · ')}</p>
        {store.status !== 'Approved' && <div className="vendor-reject">
          <label htmlFor={`store-reason-${store.id}`}>Reason if rejecting</label>
          <textarea id={`store-reason-${store.id}`} minLength={10} maxLength={1000}
            value={reasons[store.id] ?? ''} onChange={event => setReasons(current => ({
              ...current, [store.id]: event.target.value,
            }))} />
          <button className="admin-button ghost" disabled={mutation.isPending ||
            (reasons[store.id] ?? '').trim().length < 10}
            onClick={() => mutation.mutate(() => rejectStore(store.id, reasons[store.id].trim()))}>Reject</button>
        </div>}
      </article>)}
      {!stores.isPending && stores.data?.length === 0 && <p className="panel">No stores in this status.</p>}
    </div>
  </section>
}
