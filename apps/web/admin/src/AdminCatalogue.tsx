import { useEffect, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  AdminApiError, assignAdminProductGroup, createAdminCategory, createAdminProductGroup,
  getAdminCategories, getAdminCatalogueProducts, getAdminProductsMissingParcelDetails,
  getAdminProductGroups, reviewAdminProduct,
  updateAdminCategory, updateAdminProductGroup,
} from './identity-api'
import type {
  AdminCategory, AdminCategoryRequest, AdminCatalogueProduct,
  AdminProductGroup, AdminProductGroupRequest,
} from './identity-api'

type Tab = 'products' | 'categories' | 'groups'
type CategoryDraft = { name: string; parentCategoryId: string; description: string; displayOrder: string; isActive: boolean }
type GroupDraft = { name: string; gtin: string; categoryId: string }

const blankCategory = (): CategoryDraft => ({
  name: '', parentCategoryId: '', description: '', displayOrder: '0', isActive: true,
})
const blankGroup = (): GroupDraft => ({ name: '', gtin: '', categoryId: '' })

export function AdminCatalogue() {
  const [tab, setTab] = useState<Tab>('products')
  const [status, setStatus] = useState('Pending approval')
  const [categoryDraft, setCategoryDraft] = useState<CategoryDraft>(blankCategory)
  const [categoryEdits, setCategoryEdits] = useState<Record<string, CategoryDraft>>({})
  const [groupDraft, setGroupDraft] = useState<GroupDraft>(blankGroup)
  const [groupEdits, setGroupEdits] = useState<Record<string, GroupDraft>>({})
  const [rejecting, setRejecting] = useState<AdminCatalogueProduct | null>(null)
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('')
  const [message, setMessage] = useState('')
  const [pending, setPending] = useState(false)
  const client = useQueryClient()
  const categories = useQuery({ queryKey: ['admin-catalogue-categories'], queryFn: ({ signal }) => getAdminCategories(signal) })
  const groups = useQuery({ queryKey: ['admin-product-groups'], queryFn: ({ signal }) => getAdminProductGroups(signal) })
  const products = useQuery({
    queryKey: ['admin-catalogue-products', status],
    queryFn: ({ signal }) => getAdminCatalogueProducts(status, signal),
    enabled: tab === 'products',
  })
  const parcelDetailsNeeded = useQuery({
    queryKey: ['admin-products-missing-parcel-details'],
    queryFn: ({ signal }) => getAdminProductsMissingParcelDetails(signal),
    enabled: tab === 'products',
  })
  const review = useMutation({
    mutationFn: ({ product, approved, reason }: { product: AdminCatalogueProduct; approved: boolean; reason: string | null }) =>
      reviewAdminProduct(product.id, approved, reason),
    onMutate: () => setMessage(''),
    onSuccess: async (_, { approved }) => {
      setRejecting(null)
      setMessage(approved ? 'Product approved and published.' : 'Product rejected with review feedback.')
      await Promise.all([
        client.invalidateQueries({ queryKey: ['admin-catalogue-products'] }),
        client.invalidateQueries({ queryKey: ['admin-products-missing-parcel-details'] }),
      ])
    },
    onError: failure => setMessage(failure instanceof AdminApiError && failure.status === 409
      ? 'This product cannot be approved or reviewed in its current state. Check its category, store, vendor, photos and parcel details, then refresh.'
      : 'The review action failed. Please try again.'),
  })

  async function run(operation: () => Promise<unknown>, success: string): Promise<boolean> {
    setPending(true)
    setMessage('')
    try {
      await operation()
      setMessage(success)
      await Promise.all([
        client.invalidateQueries({ queryKey: ['admin-catalogue-categories'] }),
        client.invalidateQueries({ queryKey: ['admin-product-groups'] }),
        client.invalidateQueries({ queryKey: ['admin-catalogue-products'] }),
      ])
      return true
    } catch (failure) {
      setMessage(failure instanceof AdminApiError && failure.status === 409
        ? 'That change conflicts with the current catalogue state.'
        : 'The catalogue change failed. Please review the fields and try again.')
      return false
    } finally { setPending(false) }
  }

  function toCategoryRequest(draft: CategoryDraft): AdminCategoryRequest {
    return {
      name: draft.name.trim(), parentCategoryId: draft.parentCategoryId || null,
      description: draft.description.trim() || null, displayOrder: Number(draft.displayOrder),
      isActive: draft.isActive,
    }
  }

  function categoryEdit(category: AdminCategory): CategoryDraft {
    return categoryEdits[category.id] ?? {
      name: category.name, parentCategoryId: category.parentCategoryId ?? '',
      description: category.description ?? '', displayOrder: String(category.displayOrder),
      isActive: category.isActive,
    }
  }

  function groupEdit(group: AdminProductGroup): GroupDraft {
    return groupEdits[group.id] ?? {
      name: group.name, gtin: group.gtin ?? '', categoryId: group.categoryId,
    }
  }

  function changeGroup(product: AdminCatalogueProduct, value: string) {
    void run(() => assignAdminProductGroup(product.id, value || null), 'Product group assignment saved.')
  }

  const errorMessage = 'We could not load catalogue data. Please retry.'
  const visibleProducts = products.data?.filter(product =>
    (!category || product.categoryId === category) &&
    [product.name, product.storeName, product.vendorName, product.gtin ?? '']
      .some(value => value.toLowerCase().includes(search.trim().toLowerCase())))

  return <section className="settings-content admin-catalogue">
    <div className="settings-tabs" role="tablist" aria-label="Catalogue management">
      {(['products', 'categories', 'groups'] as const).map(item =>
        <button key={item} type="button" role="tab" aria-selected={tab === item}
          aria-current={tab === item ? 'page' : undefined} onClick={() => setTab(item)}>
          {item === 'products' ? 'Product review' : item === 'categories' ? 'Categories' : 'Product groups'}
        </button>)}
    </div>
    {message && <p className="admin-message" role="status">{message}</p>}

    {tab === 'products' && <section>
      <p>Moderate new listings. Approved listings appear in search; rejected ones tell the vendor why.</p>
      {status === 'Pending approval' && Boolean(products.data?.length) && <p className="admin-message" role="status">
        Check the category, price, photos and whether the item is allowed. A rejection reason is required and is shown to the vendor.
      </p>}
      {parcelDetailsNeeded.data?.count ? <p className="admin-message" role="status">
        {parcelDetailsNeeded.data.count} approved {parcelDetailsNeeded.data.count === 1 ? 'listing is' : 'listings are'}
        {' '}missing parcel details. Vendors can add them to enable delivery.
      </p> : null}
      {parcelDetailsNeeded.isError && <p className="admin-message login-error" role="alert">
        The parcel details count is unavailable.
      </p>}
      <div className="admin-table-tools vendor-review-tools">
        <label>Search products
          <input type="search" placeholder="Search products, stores or barcodes" value={search}
            onChange={event => setSearch(event.target.value)} />
        </label>
        <label>Product status
          <select value={status} onChange={event => setStatus(event.target.value)}>
            <option value="Pending approval">Pending approval</option><option value="Approved">Approved</option>
            <option value="Rejected">Rejected</option><option value="Draft">Draft</option>
            <option value="Archived">Archived</option><option value="">All statuses</option>
          </select>
        </label>
        <label>Category
          <select value={category} disabled={categories.isPending || categories.isError}
            onChange={event => setCategory(event.target.value)}>
            <option value="">All categories</option>
            {categories.data?.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
          </select>
        </label>
        <button className="admin-button ghost small" type="button" onClick={() => {
          void products.refetch()
          void parcelDetailsNeeded.refetch()
        }}>Refresh</button>
      </div>
      {categories.isError && <p className="admin-message login-error" role="alert">
        Categories could not be loaded, so category filtering is unavailable.
      </p>}
      {groups.isError && <p className="admin-message login-error" role="alert">
        Product groups could not be loaded, so product matching is unavailable.
      </p>}
      {products.isPending && <p className="admin-message" role="status">Loading products…</p>}
      {products.isError && <p className="admin-message login-error" role="alert">{errorMessage}</p>}
      {products.data?.length === 200 && <p className="admin-message">Showing up to 200 products in this status. Search and category filters apply to these results.</p>}
      {products.data && <div className="admin-table">
        <div className="admin-table-scroll"><table>
          <thead><tr><th>Product</th><th>Store</th><th>Price</th><th>Parcel</th><th>Updated</th><th>Group</th><th>Status</th><th>Review</th></tr></thead>
          <tbody>{visibleProducts?.map(product => <ProductReviewRow key={product.id} product={product}
            groups={groups.data ?? []} groupsUnavailable={groups.isPending || groups.isError}
            onApprove={() => review.mutate({ product, approved: true, reason: null })}
            onReject={() => { setMessage(''); setRejecting(product) }}
            onGroup={value => changeGroup(product, value)} pending={pending || review.isPending} />)}</tbody>
        </table></div>
        {visibleProducts?.length === 0 && <p className="admin-message">No products match these filters.</p>}
      </div>}
      {rejecting && <RejectProductDialog product={rejecting} pending={review.isPending}
        error={review.isError ? message : ''}
        onClose={() => { setRejecting(null); setMessage(''); review.reset() }}
        onConfirm={reason => review.mutate({ product: rejecting, approved: false, reason })} />}
    </section>}

    {tab === 'categories' && <section className="admin-catalogue-layout">
      <form className="panel admin-catalogue-form" onSubmit={event => {
        event.preventDefault()
        void run(() => createAdminCategory(toCategoryRequest(categoryDraft)), 'Category created.')
          .then(saved => { if (saved) setCategoryDraft(blankCategory()) })
      }}>
        <h2>Create a category</h2>
        <CategoryFields value={categoryDraft} categories={categories.data ?? []}
          onChange={setCategoryDraft} />
        <button className="admin-button" disabled={pending}>Create category</button>
      </form>
      <div className="admin-catalogue-list">
        {categories.isError && <p className="admin-message login-error" role="alert">{errorMessage}</p>}
        {categories.data?.map(category => {
          const draft = categoryEdit(category)
          return <form className="panel admin-category-row" key={category.id} onSubmit={event => {
            event.preventDefault()
            void run(() => updateAdminCategory(category.id, toCategoryRequest(draft)), 'Category updated.')
          }}>
            <div className="admin-category-heading"><h3>{category.name}</h3>
              <span className="admin-muted">{category.isActive ? 'Active' : 'Inactive'}</span></div>
            <CategoryFields value={draft} categories={categories.data ?? []} excludeId={category.id}
              onChange={value => setCategoryEdits(current => ({ ...current, [category.id]: value }))} />
            <button className="admin-button ghost" disabled={pending}>Save category</button>
          </form>
        })}
      </div>
    </section>}

    {tab === 'groups' && <section className="admin-catalogue-layout">
      <form className="panel admin-catalogue-form" onSubmit={event => {
        event.preventDefault()
        const request: AdminProductGroupRequest = {
          name: groupDraft.name.trim(), gtin: groupDraft.gtin.trim() || null, categoryId: groupDraft.categoryId,
        }
        void run(() => createAdminProductGroup(request), 'Product group created.')
          .then(saved => { if (saved) setGroupDraft(blankGroup()) })
      }}>
        <h2>Create a product group</h2>
        <GroupFields value={groupDraft} categories={categories.data ?? []} onChange={setGroupDraft} />
        <button className="admin-button" disabled={pending}>Create group</button>
      </form>
      <div className="admin-catalogue-list">
        {groups.isError && <p className="admin-message login-error" role="alert">{errorMessage}</p>}
        {groups.data?.map(group => {
          const draft = groupEdit(group)
          return <form className="panel admin-group-row" key={group.id} onSubmit={event => {
            event.preventDefault()
            void run(() => updateAdminProductGroup(group.id, {
              name: draft.name.trim(), gtin: draft.gtin.trim() || null, categoryId: draft.categoryId,
            }), 'Product group updated.')
          }}>
            <div className="admin-category-heading"><h3>{group.name}</h3>
              <span className="admin-muted">{group.productCount} listings</span></div>
            <GroupFields value={draft} categories={categories.data ?? []}
              onChange={value => setGroupEdits(current => ({ ...current, [group.id]: value }))} />
            <button className="admin-button ghost" disabled={pending}>Save group</button>
          </form>
        })}
      </div>
    </section>}
  </section>
}

function ProductReviewRow({
  product, groups, groupsUnavailable, onApprove, onReject, onGroup, pending,
}: {
  product: AdminCatalogueProduct; groups: AdminProductGroup[]; groupsUnavailable: boolean;
  onApprove: () => void; onReject: () => void;
  onGroup: (value: string) => void; pending: boolean
}) {
  return <tr>
    <td><strong>{product.name}</strong><small>{product.categoryName} · SKU {product.sku} · {product.gtin || 'no barcode'}</small>
      <div className="admin-product-images">
        {product.images.map((image, index) => <a key={image.id} href={image.url} target="_blank" rel="noreferrer"
          aria-label={`Open ${product.name} photo ${index + 1}`}>
          <img src={image.url} alt="" />
        </a>)}
        {product.images.length === 0 && <small>No images uploaded.</small>}
      </div>
    </td>
    <td>{product.storeName}<small>{product.vendorName}</small></td>
    <td>R {product.price.toFixed(2)}</td>
    <td>{product.collectionOnly ? 'Collection only' : product.hasParcelDetails
      ? <>{product.weightKg} kg<small>{product.packedLengthCm} × {product.packedWidthCm} × {product.packedHeightCm} cm</small></>
      : 'Missing'}</td>
    <td>{new Date(product.updatedAt).toLocaleDateString()}</td>
    <td>{product.status === 'Approved' ? <label className="admin-group-select"><span className="sr-only">Product group for {product.name}</span>
      <select value={product.productGroupId ?? ''} disabled={pending || groupsUnavailable}
        onChange={event => onGroup(event.target.value)}>
        <option value="">Not grouped</option>
        {groups.filter(group => group.categoryId === product.categoryId).map(group =>
          <option value={group.id} key={group.id}>{group.name}{group.gtin ? ` · ${group.gtin}` : ''}</option>)}
      </select>
    </label> : product.suggestedProductGroupName ? `Suggested: ${product.suggestedProductGroupName}` : 'n/a'}</td>
    <td><span className={`admin-product-status ${product.status === 'Approved' ? 'approved' : product.status === 'Rejected' ? 'rejected' : 'waiting'}`}>{product.status}</span>
      {product.reviewReason && <small className="admin-review-reason">{product.reviewReason}</small>}</td>
    <td>{product.status === 'Pending approval' && <div className="admin-product-actions">
      <button className="admin-button small" type="button" disabled={pending} onClick={onApprove} title={pending ? 'A catalogue action is in progress.' : undefined}
        aria-label={`Approve ${product.name}`}>Approve</button>
      <button className="admin-button ghost small" type="button" disabled={pending} onClick={onReject} title={pending ? 'A catalogue action is in progress.' : undefined}
        aria-label={`Reject ${product.name}`}>Reject</button>
    </div>}</td>
  </tr>
}

function RejectProductDialog({ product, pending, error, onClose, onConfirm }: {
  product: AdminCatalogueProduct; pending: boolean; error: string;
  onClose: () => void; onConfirm: (reason: string) => void
}) {
  const dialog = useRef<HTMLDialogElement>(null)
  const [reason, setReason] = useState('')
  useEffect(() => {
    const element = dialog.current
    element?.showModal()
    return () => { if (element?.open) element.close() }
  }, [])
  return <dialog ref={dialog} className="admin-dialog" aria-labelledby="reject-product-title"
    onCancel={event => { event.preventDefault(); if (!pending) onClose() }}>
    <h2 id="reject-product-title">Reject “{product.name}”?</h2>
    <p>The vendor sees this reason and can edit and resubmit.</p>
    <form onSubmit={event => { event.preventDefault(); if (reason.trim().length >= 10) onConfirm(reason.trim()) }}>
      <label className="login-field" htmlFor="reject-product-reason"><span>Reason shown to the vendor</span></label>
      <textarea id="reject-product-reason" autoFocus maxLength={1000} value={reason}
        onChange={event => setReason(event.target.value)} aria-describedby="reject-product-help" />
      <p id="reject-product-help">Enter at least 10 characters.</p>
      {error && <p className="login-error" role="alert">{error}</p>}
      <div className="dialog-actions">
        <button className="admin-button ghost" type="button" disabled={pending} onClick={onClose}>Cancel</button>
        <button className="admin-button" type="submit" disabled={pending || reason.trim().length < 10}>Reject product</button>
      </div>
    </form>
  </dialog>
}

function CategoryFields({
  value, categories, excludeId, onChange,
}: {
  value: CategoryDraft; categories: AdminCategory[]; excludeId?: string;
  onChange: (value: CategoryDraft) => void
}) {
  function update<K extends keyof CategoryDraft>(key: K, next: CategoryDraft[K]) {
    onChange({ ...value, [key]: next })
  }
  return <>
    <label className="login-field"><span>Name</span><input required minLength={2} maxLength={100} value={value.name}
      onChange={event => update('name', event.target.value)} /></label>
    <label className="login-field"><span>Parent category</span>
      <select value={value.parentCategoryId} onChange={event => update('parentCategoryId', event.target.value)}>
        <option value="">Top-level category</option>
        {categories.filter(category => category.id !== excludeId && category.isActive).map(category =>
          <option key={category.id} value={category.id}>{category.name}</option>)}
      </select>
    </label>
    <label className="login-field"><span>Description</span><textarea maxLength={1000} value={value.description}
      onChange={event => update('description', event.target.value)} /></label>
    <label className="login-field"><span>Display order</span><input required type="number" min="0" max="100000"
      value={value.displayOrder} onChange={event => update('displayOrder', event.target.value)} /></label>
    <label className="admin-check"><input type="checkbox" checked={value.isActive}
      onChange={event => update('isActive', event.target.checked)} /> Active</label>
  </>
}

function GroupFields({
  value, categories, onChange,
}: {
  value: GroupDraft; categories: AdminCategory[]; onChange: (value: GroupDraft) => void
}) {
  function update<K extends keyof GroupDraft>(key: K, next: GroupDraft[K]) {
    onChange({ ...value, [key]: next })
  }
  return <>
    <label className="login-field"><span>Canonical product name</span><input required minLength={2} maxLength={160}
      value={value.name} onChange={event => update('name', event.target.value)} /></label>
    <label className="login-field"><span>GTIN (optional)</span><input maxLength={14} inputMode="numeric"
      value={value.gtin} onChange={event => update('gtin', event.target.value)} /></label>
    <label className="login-field"><span>Category</span><select required value={value.categoryId}
      onChange={event => update('categoryId', event.target.value)}>
      <option value="">Choose a category</option>
      {categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}
    </select></label>
  </>
}
