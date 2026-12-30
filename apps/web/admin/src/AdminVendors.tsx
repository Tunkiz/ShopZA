import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  AdminApiError, approveVendor, getAdminVendor, getAdminVendors, rejectVendor,
  rejectVendorDocument, verifyVendorDocument,
} from './identity-api'

const requiredDocuments = ['BusinessRegistration', 'BankConfirmation', 'AuthorizedPersonId']

export function AdminVendors() {
  const [status, setStatus] = useState('Submitted')
  const [selectedId, setSelectedId] = useState('')
  const [reason, setReason] = useState('')
  const [documentNotes, setDocumentNotes] = useState<Record<string, string>>({})
  const [message, setMessage] = useState('')
  const queryClient = useQueryClient()
  const list = useQuery({
    queryKey: ['admin-vendors', status],
    queryFn: ({ signal }) => getAdminVendors(status, signal),
  })
  const selectedVendorId = list.data?.some(item => item.id === selectedId)
    ? selectedId
    : list.data?.[0]?.id ?? ''
  const detail = useQuery({
    queryKey: ['admin-vendor', selectedVendorId],
    queryFn: ({ signal }) => getAdminVendor(selectedVendorId, signal),
    enabled: Boolean(selectedVendorId),
  })
  async function refresh() {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['admin-vendors'] }),
      queryClient.invalidateQueries({ queryKey: ['admin-vendor', selectedVendorId] }),
    ])
  }
  const action = useMutation({
    mutationFn: async (run: () => Promise<Response>) => run(),
    onSuccess: async () => { setReason(''); setDocumentNotes({}); setMessage('Review action saved.'); await refresh() },
    onError: failure => setMessage(failure instanceof AdminApiError && failure.status === 409
      ? 'This action is not available in the current review state.'
      : 'The review action failed. Please try again.'),
  })
  const vendor = detail.data
  const allRequiredVerified = Boolean(vendor &&
    [...requiredDocuments, ...(vendor.vatNumber ? ['VatCertificate'] : [])].every(type =>
      vendor.documents.some(document => document.documentType === type && document.scanStatus === 'Clean' &&
        document.verificationStatus === 'Verified')))

  return <section className="settings-content vendor-review">
    <div className="admin-table-tools vendor-review-tools">
      <label>Application status
        <select value={status} onChange={event => { setStatus(event.target.value); setSelectedId(''); setMessage('') }}>
          <option value="Submitted">Submitted</option><option value="UnderReview">Under review</option>
          <option value="Approved">Approved</option><option value="Rejected">Rejected</option><option value="">All statuses</option>
        </select>
      </label>
      <button className="admin-button ghost small" onClick={() => void refresh()}>Refresh</button>
    </div>
    {message && <p className="admin-message" role="status">{message}</p>}
    {list.isPending && <p className="admin-message" role="status">Loading vendor applications…</p>}
    {list.isError && <p className="admin-message login-error" role="alert">We could not load vendor applications.</p>}
    <div className="vendor-review-layout">
      <div className="admin-table vendor-list">
        <div className="admin-table-scroll"><table>
          <thead><tr><th>Business</th><th>Status</th><th>Submitted</th></tr></thead>
          <tbody>{list.data?.map(item => <tr key={item.id}>
            <td><button className="vendor-select" aria-current={selectedVendorId === item.id ? 'true' : undefined}
              onClick={() => { setSelectedId(item.id); setMessage('') }}>{item.tradingName || item.businessName}</button>
              <small>{item.contactPerson} · {item.email}</small></td>
            <td>{item.status}</td><td>{item.submittedAt ? new Date(item.submittedAt).toLocaleDateString() : '—'}</td>
          </tr>)}</tbody>
        </table></div>
        {!list.isPending && list.data?.length === 0 && <p className="admin-message">No applications in this status.</p>}
      </div>
      {detail.isPending && selectedVendorId && <p className="admin-message" role="status">Loading application…</p>}
      {detail.isError && <p className="admin-message login-error" role="alert">We could not load this vendor application.</p>}
      {vendor && <article className="panel vendor-detail">
        <div className="vendor-detail-heading"><div><p>{vendor.businessType} · {vendor.status}</p>
          <h2>{vendor.tradingName || vendor.businessName}</h2></div>
          {vendor.status === 'Submitted' || vendor.status === 'UnderReview'
            ? <button className="admin-button" disabled={!allRequiredVerified || action.isPending}
              title={allRequiredVerified ? undefined : 'Verify all required documents before approving'}
              onClick={() => action.mutate(() => approveVendor(vendor.id))}>Approve vendor</button>
            : null}
        </div>
        <dl className="vendor-facts">
          <div><dt>Registered business</dt><dd>{vendor.businessName}</dd></div>
          <div><dt>Registration number</dt><dd>{vendor.registrationNumber}</dd></div>
          <div><dt>VAT number</dt><dd>{vendor.vatNumber || 'Not registered'}</dd></div>
          <div><dt>Contact person</dt><dd>{vendor.contactPerson}</dd></div>
          <div><dt>Email and phone</dt><dd>{vendor.email} · {vendor.phoneNumber}</dd></div>
          <div><dt>Address</dt><dd>{[vendor.businessAddress, vendor.city, vendor.province].filter(Boolean).join(', ')}</dd></div>
        </dl>
        {vendor.reviewReason && <p className="review-note">{vendor.reviewReason}</p>}
        <h3>Verification documents</h3>
        <div className="review-document-list">
          {vendor.documents.map(document => <div className="review-document" key={document.id}>
            <div><strong>{document.documentType}</strong><small>{document.fileName} · {document.scanStatus === 'Pending'
              ? 'Safety check pending' : document.scanStatus === 'Failed' ? 'Safety check failed' : document.verificationStatus}</small>
              {document.reviewNote && <small className="review-note">{document.reviewNote}</small>}
            </div>
            <div className="review-document-actions">
              {document.scanStatus === 'Clean' && <a className="admin-button ghost small" href={`/api/v1/admin/vendors/${vendor.id}/documents/${document.id}`}
                target="_blank" rel="noreferrer">Open privately</a>}
              {document.scanStatus === 'Clean' && document.verificationStatus !== 'Verified' && <>
                <button className="admin-button small" disabled={action.isPending}
                  onClick={() => action.mutate(() => verifyVendorDocument(vendor.id, document.id))}>Verify</button>
                <input aria-label={`Reason for rejecting ${document.documentType}`} minLength={10} maxLength={1000}
                  placeholder="Reason required (10+ characters)" value={documentNotes[document.id] ?? ''}
                  onChange={event => setDocumentNotes(current => ({ ...current, [document.id]: event.target.value }))} />
                <button className="admin-button ghost small" disabled={action.isPending ||
                  (documentNotes[document.id] ?? '').trim().length < 10}
                  onClick={() => action.mutate(() =>
                    rejectVendorDocument(vendor.id, document.id, documentNotes[document.id].trim()))}>Reject</button>
              </>}
            </div>
          </div>)}
          {vendor.documents.length === 0 && <p>No documents have been uploaded.</p>}
        </div>
        {vendor.status === 'Submitted' || vendor.status === 'UnderReview'
          ? <div className="vendor-reject">
            <label htmlFor="vendor-reject-reason">Reason if rejecting this application</label>
            <textarea id="vendor-reject-reason" minLength={10} maxLength={1000} value={reason}
              onChange={event => setReason(event.target.value)} />
            <button className="admin-button ghost" disabled={action.isPending || reason.trim().length < 10}
              onClick={() => action.mutate(() => rejectVendor(vendor.id, reason.trim()))}>Reject application</button>
          </div>
          : null}
        <h3>Stores in this application</h3>
        <StoreSummary stores={vendor.stores} />
      </article>}
    </div>
  </section>
}

function StoreSummary({ stores }: { stores: Array<{
  id: string; name: string; address: string; city: string; status: string; serviceAreas: Array<{ areaType: string; areaValue: string }>
}> }) {
  return stores.length === 0 ? <p>No stores added.</p> : <ul className="vendor-store-summary">
    {stores.map(store => <li key={store.id}>
      <strong>{store.name || 'First store'} · {store.status}</strong>
      <span>{[store.address, store.city].filter(Boolean).join(', ')}</span>
      <small>{store.serviceAreas.map(area => `${area.areaType}: ${area.areaValue}`).join(' · ') || 'No service areas yet'}</small>
    </li>)}
  </ul>
}
