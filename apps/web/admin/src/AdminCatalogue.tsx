import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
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
  const [reasons, setReasons] = useState<Record<string, string>>({})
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

  function productReview(product: AdminCatalogueProduct, approved: boolean) {
    const reason = reasons[product.id]?.trim() ?? ''
    if (!approved && reason.length < 10) {
      setMessage('Enter a rejection reason of at least 10 characters.')
      return
    }
    void run(() => reviewAdminProduct(product.id, approved, approved ? null : reason),
      approved ? 'Product approved and published.' : 'Product rejected with review feedback.')
  }

  function changeGroup(product: AdminCatalogueProduct, value: string) {
    void run(() => assignAdminProductGroup(product.id, value || null), 'Product group assignment saved.')
  }

  const errorMessage = 'We could not load catalogue data. Please retry.'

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
      {parcelDetailsNeeded.data?.count ? <p className="admin-message" role="status">
        {parcelDetailsNeeded.data.count} approved {parcelDetailsNeeded.data.count === 1 ? 'listing is' : 'listings are'}
        {' '}missing parcel details. Vendors can add them to enable delivery.
      </p> : null}
      {parcelDetailsNeeded.isError && <p className="admin-message login-error" role="alert">
        The parcel details count is unavailable.
      </p>}
      <div className="admin-table-tools vendor-review-tools">
        <label>Product status
          <select value={status} onChange={event => setStatus(event.target.value)}>
            <option value="Pending approval">Pending approval</option><option value="Approved">Approved</option>
            <option value="Rejected">Rejected</option><option value="Draft">Draft</option>
            <option value="Archived">Archived</option><option value="">All statuses</option>
          </select>
        </label>
        <button className="admin-button ghost small" type="button" onClick={() => void products.refetch()}>Refresh</button>
      </div>
      {groups.isError && <p className="admin-message login-error" role="alert">
        Product groups could not be loaded, so product matching is unavailable.
      </p>}
      {products.isPending && <p className="admin-message" role="status">Loading products…</p>}
      {products.isError && <p className="admin-message login-error" role="alert">{errorMessage}</p>}
      <div className="admin-product-list">
        {products.data?.map(product => <ProductReviewCard key={product.id} product={product}
          groups={groups.data ?? []} groupsUnavailable={groups.isPending || groups.isError}
          reason={reasons[product.id] ?? ''}
          setReason={value => setReasons(current => ({ ...current, [product.id]: value }))}
          onReview={approved => productReview(product, approved)}
          onGroup={value => changeGroup(product, value)} pending={pending} />)}
        {!products.isPending && products.data?.length === 0 && <p className="panel">No products in this status.</p>}
      </div>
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

function ProductReviewCard({
  product, groups, groupsUnavailable, reason, setReason, onReview, onGroup, pending,
}: {
  product: AdminCatalogueProduct; groups: AdminProductGroup[]; groupsUnavailable: boolean; reason: string;
  setReason: (value: string) => void; onReview: (approved: boolean) => void;
  onGroup: (value: string) => void; pending: boolean
}) {
  return <article className="panel admin-product-card">
    <div className="admin-product-heading">
      {product.images.find(image => image.url)?.url && <img src={product.images.find(image => image.url)?.url ?? undefined} alt="" />}
      <div><span className={`status-pill ${product.status === 'Rejected' ? 'status-rejected' : ''}`}>{product.status}</span>
        <h2>{product.name}</h2><p>{product.vendorName} · {product.storeName} · {product.categoryName}</p>
        <p>SKU {product.sku}{product.gtin ? ` · GTIN ${product.gtin}` : ''} · R {product.price.toFixed(2)}</p>
        <p>Parcel: {product.collectionOnly ? 'Collection only' : product.hasParcelDetails
          ? `${product.weightKg} kg · ${product.packedLengthCm} × ${product.packedWidthCm} × ${product.packedHeightCm} cm`
          : 'Missing'}</p>
      </div>
    </div>
    <div className="admin-product-images">
      {product.images.map(image => image.url
        ? <a key={image.id} href={image.url} target="_blank" rel="noreferrer">
          <img src={image.url} alt={`${product.name} product`} />
        </a>
        : <p key={image.id}>{image.scanStatus === 'Pending' ? 'Image safety check pending' : 'Image safety check failed'}</p>)}
      {product.images.length === 0 && <p className="admin-muted">No images uploaded.</p>}
    </div>
    {product.suggestedProductGroupName &&
      <p className="admin-suggestion">Exact GTIN match suggested: <strong>{product.suggestedProductGroupName}</strong></p>}
    {product.status === 'Approved' && <label className="admin-group-select">Product group
      <select value={product.productGroupId ?? ''} disabled={pending || groupsUnavailable}
        onChange={event => onGroup(event.target.value)}>
        <option value="">Not grouped</option>
        {groups.filter(group => group.categoryId === product.categoryId).map(group =>
          <option value={group.id} key={group.id}>{group.name}{group.gtin ? ` · ${group.gtin}` : ''}</option>)}
      </select>
    </label>}
    {product.status === 'Pending approval' && <div className="vendor-reject">
      <label htmlFor={`catalogue-reason-${product.id}`}>Reason if rejecting</label>
      <textarea id={`catalogue-reason-${product.id}`} minLength={10} maxLength={1000} value={reason}
        onChange={event => setReason(event.target.value)} />
      <div className="admin-product-actions">
        <button className="admin-button" type="button" disabled={pending}
          onClick={() => onReview(true)}>Approve and publish</button>
        <button className="admin-button ghost" type="button" disabled={pending || reason.trim().length < 10}
          onClick={() => onReview(false)}>Reject</button>
      </div>
    </div>}
  </article>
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
