import { useEffect, useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import {
  ApiError, archiveVendorProduct, createVendorProduct, getCatalogueCategories, getVendorInventory,
  getVendorProducts, getVendorStores, submitVendorProduct, updateVendorInventory, updateVendorProduct,
  uploadVendorProductImage,
} from './identity-api'
import type {
  CatalogueCategory, VendorInventory, VendorProduct, VendorProductRequest, VendorStore,
} from './identity-api'

type Props = {
  onSignOut: () => void
  onMfaSetup: () => void
  pending: boolean
  signOutError: string
}

type ProductDraft = {
  storeId: string; categoryId: string; name: string; description: string; sku: string;
  gtin: string; brand: string; price: string; compareAtPrice: string; vatCategory: VendorProductRequest['vatCategory'];
  weightKg: string; packedLengthCm: string; packedWidthCm: string; packedHeightCm: string; collectionOnly: boolean
}

type InventoryDraft = { physicalQuantity: string; price: string; reason: string }

const emptyDraft = (): ProductDraft => ({
  storeId: '', categoryId: '', name: '', description: '', sku: '', gtin: '', brand: '',
  price: '', compareAtPrice: '', vatCategory: 'Standard', weightKg: '',
  packedLengthCm: '', packedWidthCm: '', packedHeightCm: '', collectionOnly: false,
})

const money = (value: number) => `R ${value.toFixed(2)}`

export function VendorCatalogue({ onSignOut, onMfaSetup, pending, signOutError }: Props) {
  const [products, setProducts] = useState<VendorProduct[]>([])
  const [categories, setCategories] = useState<CatalogueCategory[]>([])
  const [stores, setStores] = useState<VendorStore[]>([])
  const [inventory, setInventory] = useState<VendorInventory[]>([])
  const [draft, setDraft] = useState<ProductDraft>(emptyDraft)
  const [editingId, setEditingId] = useState('')
  const [inventoryDrafts, setInventoryDrafts] = useState<Record<string, InventoryDraft>>({})
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [reload, setReload] = useState(0)
  const hasPendingImages = products.some(product => product.images.some(image => image.scanStatus === 'Pending'))

  useEffect(() => {
    document.title = 'Products and inventory - ShopZA Vendor'
  }, [])

  useEffect(() => {
    if (!hasPendingImages) return
    const timer = window.setInterval(() => setReload(value => value + 1), 10000)
    return () => window.clearInterval(timer)
  }, [hasPendingImages])

  useEffect(() => {
    const controller = new AbortController()
    Promise.all([
      getVendorProducts(controller.signal),
      getCatalogueCategories(controller.signal),
      getVendorStores(controller.signal),
      getVendorInventory(controller.signal),
    ]).then(([nextProducts, nextCategories, nextStores, nextInventory]) => {
      setProducts(nextProducts)
      setCategories(nextCategories)
      setStores(nextStores)
      setInventory(nextInventory)
      setInventoryDrafts(Object.fromEntries(nextInventory.map(item => [item.id, {
        physicalQuantity: String(item.physicalQuantity), price: String(item.price), reason: '',
      }])))
      setError('')
    }).catch(failure => {
      if (controller.signal.aborted) return
      setError(failure instanceof ApiError && failure.status === 403
        ? 'Product management is available after your vendor and store have been approved.'
        : 'We could not load catalogue data. Please retry.')
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false)
    })
    return () => controller.abort()
  }, [reload])

  function updateDraft<K extends keyof ProductDraft>(field: K, value: ProductDraft[K]) {
    setDraft(current => ({ ...current, [field]: value }))
  }

  function edit(product: VendorProduct) {
    setEditingId(product.id)
    setDraft({
      storeId: product.storeId, categoryId: product.categoryId, name: product.name,
      description: product.description, sku: product.sku, gtin: product.gtin ?? '',
      brand: product.brand ?? '', price: String(product.price),
      compareAtPrice: product.compareAtPrice === null ? '' : String(product.compareAtPrice),
      vatCategory: product.vatCategory as ProductDraft['vatCategory'],
      weightKg: product.weightKg === null ? '' : String(product.weightKg),
      packedLengthCm: product.packedLengthCm === null ? '' : String(product.packedLengthCm),
      packedWidthCm: product.packedWidthCm === null ? '' : String(product.packedWidthCm),
      packedHeightCm: product.packedHeightCm === null ? '' : String(product.packedHeightCm),
      collectionOnly: product.collectionOnly,
    })
    setError('')
    setNotice('')
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  async function saveProduct(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError('')
    setNotice('')
    try {
      const request: VendorProductRequest = {
        storeId: draft.storeId, categoryId: draft.categoryId, name: draft.name.trim(),
        description: draft.description.trim(), sku: draft.sku.trim(),
        gtin: draft.gtin.trim() || null, brand: draft.brand.trim() || null,
        price: Number(draft.price), compareAtPrice: draft.compareAtPrice ? Number(draft.compareAtPrice) : null,
        vatCategory: draft.vatCategory,
        weightKg: draft.weightKg ? Number(draft.weightKg) : null,
        packedLengthCm: draft.packedLengthCm ? Number(draft.packedLengthCm) : null,
        packedWidthCm: draft.packedWidthCm ? Number(draft.packedWidthCm) : null,
        packedHeightCm: draft.packedHeightCm ? Number(draft.packedHeightCm) : null,
        collectionOnly: draft.collectionOnly,
      }
      if (editingId) await updateVendorProduct(editingId, request)
      else await createVendorProduct(request)
      setDraft(emptyDraft())
      setEditingId('')
      setNotice(editingId ? 'Product changes saved.' : 'Draft product created. Add at least one image before submitting.')
      setReload(value => value + 1)
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 409
        ? 'The product could not be saved in its current state. Check its store, SKU and approval status.'
        : 'We could not save the product. Check the required fields and try again.')
    } finally { setSaving(false) }
  }

  async function uploadImage(productId: string, event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file) return
    if (file.size > 5 * 1024 * 1024 ||
      !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
      setError('Choose a JPEG, PNG or WebP image no larger than 5 MB.')
      return
    }
    setSaving(true)
    setError('')
    setNotice('')
    try {
      const image = await uploadVendorProductImage(productId, file)
      setNotice(image.scanStatus === 'Pending'
        ? 'Product image is awaiting a safety check.' : 'Product image uploaded securely.')
      setReload(value => value + 1)
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 429
        ? 'Too many uploads. Wait a minute before trying again.'
        : failure instanceof ApiError && failure.status === 503
          ? 'The safety check is unavailable. Please try uploading again later.'
          : failure instanceof ApiError && failure.status === 409
            ? 'The product changed or an image is awaiting a safety check. Refresh and try again.'
            : 'The image could not be uploaded. It must be a valid JPEG, PNG or WebP under 5 MB.')
    } finally { setSaving(false) }
  }

  async function submitProduct(product: VendorProduct) {
    setError('')
    setNotice('')
    if (!product.collectionOnly && !product.hasParcelDetails) {
      setError('Enter packed weight and length, width and height (up to 30 kg and 120 cm), or select Collection only.')
      return
    }
    setSaving(true)
    setError('')
    setNotice('')
    try {
      await submitVendorProduct(product.id)
      setNotice(`${product.name} was submitted for review.`)
      setReload(value => value + 1)
    } catch {
      setError('The product needs a complete listing and at least one image before it can be submitted.')
    } finally { setSaving(false) }
  }

  async function archiveProduct(product: VendorProduct) {
    if (!window.confirm(`Archive ${product.name}?`)) return
    setSaving(true)
    setError('')
    setNotice('')
    try {
      await archiveVendorProduct(product.id)
      setNotice(`${product.name} was archived.`)
      setReload(value => value + 1)
    } catch {
      setError('The product could not be archived in its current state.')
    } finally { setSaving(false) }
  }

  function updateInventoryDraft(id: string, field: keyof InventoryDraft, value: string) {
    setInventoryDrafts(current => ({
      ...current,
      [id]: { ...current[id], [field]: value },
    }))
  }

  async function saveInventory(item: VendorInventory) {
    const values = inventoryDrafts[item.id]
    if (!values) return
    setSaving(true)
    setError('')
    setNotice('')
    try {
      await updateVendorInventory(item.id, {
        physicalQuantity: Number(values.physicalQuantity),
        price: Number(values.price),
        reason: values.reason.trim(),
      })
      setNotice(`${item.productName} inventory updated.`)
      setReload(value => value + 1)
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 400
        ? 'Stock must be at least the reserved quantity, and quantity changes need a reason of 10 characters or more.'
        : 'We could not update inventory. Please try again.')
    } finally { setSaving(false) }
  }

  const approvedStores = stores.filter(store => store.status === 'Approved')

  return <section className="portal-content vendor-catalogue">
    <header className="vendor-header">
      <div><p>Vendor portal</p><h1>Products and inventory</h1></div>
      <div className="header-actions">
        <button type="button" onClick={onMfaSetup}>Security settings</button>
        <button type="button" onClick={onSignOut} disabled={pending}>{pending ? 'Signing out…' : 'Sign out'}</button>
      </div>
    </header>
    {signOutError && <p className="portal-alert" role="alert">{signOutError}</p>}
    {error && <p className="portal-alert" role="alert">{error}</p>}
    {notice && <p className="portal-notice" role="status">{notice}</p>}
    {loading ? <p className="portal-message" role="status">Loading products and inventory…</p> : <>
      <form className="panel product-editor" onSubmit={saveProduct}>
        <div className="panel-heading">
          <div><p>Catalogue</p><h2>{editingId ? 'Edit product' : 'Create a product draft'}</h2></div>
          {editingId && <button className="secondary-button" type="button" onClick={() => {
            setEditingId(''); setDraft(emptyDraft())
          }}>Cancel edit</button>}
        </div>
        <p className="form-hint">New products stay private until approved. Add an image, then submit the complete listing for review.</p>
        <div className="form-grid">
          <label className="portal-field"><span>Store</span>
            <select required disabled={Boolean(editingId) || approvedStores.length === 0} value={draft.storeId}
              onChange={event => updateDraft('storeId', event.target.value)}>
              <option value="">Choose an approved store</option>
              {approvedStores.map(store => <option key={store.id} value={store.id}>{store.name}</option>)}
            </select>
          </label>
          <label className="portal-field"><span>Category</span>
            <select required value={draft.categoryId} onChange={event => updateDraft('categoryId', event.target.value)}>
              <option value="">Choose a category</option>
              {categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}
            </select>
          </label>
          <label className="portal-field"><span>Product name</span>
            <input required minLength={3} maxLength={120} value={draft.name}
              onChange={event => updateDraft('name', event.target.value)} />
          </label>
          <label className="portal-field"><span>SKU</span>
            <input required maxLength={80} value={draft.sku}
              onChange={event => updateDraft('sku', event.target.value)} />
          </label>
          <label className="portal-field"><span>GTIN / barcode</span>
            <input maxLength={14} inputMode="numeric" value={draft.gtin}
              onChange={event => updateDraft('gtin', event.target.value)} />
          </label>
          <label className="portal-field"><span>Brand</span>
            <input maxLength={100} value={draft.brand}
              onChange={event => updateDraft('brand', event.target.value)} />
          </label>
          <label className="portal-field"><span>Price (R)</span>
            <input required type="number" min="0.01" step="0.01" value={draft.price}
              onChange={event => updateDraft('price', event.target.value)} />
          </label>
          <label className="portal-field"><span>Compare-at price (optional)</span>
            <input type="number" min="0.01" step="0.01" value={draft.compareAtPrice}
              onChange={event => updateDraft('compareAtPrice', event.target.value)} />
          </label>
          <label className="portal-field"><span>VAT category</span>
            <select value={draft.vatCategory} onChange={event =>
              updateDraft('vatCategory', event.target.value as ProductDraft['vatCategory'])}>
              <option value="Standard">Standard</option><option value="ZeroRated">Zero rated</option>
              <option value="Exempt">Exempt</option>
            </select>
          </label>
          <label className="portal-field"><span>Description</span>
            <textarea required minLength={20} maxLength={2000} value={draft.description}
              onChange={event => updateDraft('description', event.target.value)} />
          </label>
        </div>
        <fieldset className="parcel-details">
          <legend>Parcel for delivery</legend>
          <p className="form-hint">Enter packed measurements for delivery pricing. Example limits: 30 kg and 120 cm per side.</p>
          <div className="form-grid">
            <label className="portal-field"><span>Weight packed (kg)</span>
              <input type="number" min="0.001" max="30" step="0.001" value={draft.weightKg}
                onChange={event => updateDraft('weightKg', event.target.value)} />
            </label>
            <label className="portal-field"><span>Packed length (cm)</span>
              <input type="number" min="0.01" max="120" step="0.01" value={draft.packedLengthCm}
                onChange={event => updateDraft('packedLengthCm', event.target.value)} />
            </label>
            <label className="portal-field"><span>Packed width (cm)</span>
              <input type="number" min="0.01" max="120" step="0.01" value={draft.packedWidthCm}
                onChange={event => updateDraft('packedWidthCm', event.target.value)} />
            </label>
            <label className="portal-field"><span>Packed height (cm)</span>
              <input type="number" min="0.01" max="120" step="0.01" value={draft.packedHeightCm}
                onChange={event => updateDraft('packedHeightCm', event.target.value)} />
            </label>
          </div>
          <label className="portal-field parcel-collection-only">
            <input type="checkbox" checked={draft.collectionOnly}
              onChange={event => updateDraft('collectionOnly', event.target.checked)} />
            <span>Collection only (too large or fragile to send)</span>
          </label>
        </fieldset>
        <div className="form-actions">
          <button className="primary-button" disabled={saving || approvedStores.length === 0}>
            {saving ? 'Saving…' : editingId ? 'Save product' : 'Create draft'}
          </button>
        </div>
        {approvedStores.length === 0 && <p className="empty-state">An approved store is required before creating products.</p>}
      </form>

      <section className="panel">
        <div className="panel-heading"><div><p>Manage your catalogue</p><h2>Products ({products.length})</h2></div>
          <button className="secondary-button" type="button" onClick={() => setReload(value => value + 1)}>Refresh</button>
        </div>
        <div className="vendor-product-list">
          {products.map(product => <article className="vendor-product-card" key={product.id}>
            <div className="vendor-product-top">
              {product.images.find(image => image.url)?.url ? <img src={product.images.find(image => image.url)?.url ?? undefined} alt="" /> :
                <div className="vendor-product-placeholder" aria-hidden="true">No image</div>}
              <div className="vendor-product-main">
                <span className={`status-pill ${product.status === 'Rejected' ? 'status-rejected' : ''}`}>{product.status}</span>
                <h3>{product.name}</h3>
                <p>{product.storeName} · {product.categoryName} · SKU {product.sku}</p>
                <strong>{money(product.price)}</strong>
                <p>{product.collectionOnly ? 'Collection only' : product.hasParcelDetails
                  ? `${product.weightKg} kg · ${product.packedLengthCm} × ${product.packedWidthCm} × ${product.packedHeightCm} cm`
                  : 'Parcel details needed'}</p>
                {product.reviewReason && <p className="review-note">Review note: {product.reviewReason}</p>}
                {product.suggestedProductGroupName &&
                  <p>Possible matching product: {product.suggestedProductGroupName} (admin review required)</p>}
              </div>
            </div>
            <div className="vendor-product-images">
              {product.images.map(image => image.url
                ? <img key={image.id} src={image.url} alt={`${product.name} product`} />
                : <p key={image.id}>{image.scanStatus === 'Pending' ? 'Image safety check pending' : 'Image safety check failed'}</p>)}
              {(product.images.length < 6 || product.images.some(image => image.scanStatus === 'Failed')) &&
                product.status !== 'Pending approval' &&
                product.status !== 'Archived' && <label className="secondary-button file-button">
                  {product.images.some(image => image.scanStatus === 'Failed') ? 'Replace failed image' : 'Add image'}<input type="file" accept="image/jpeg,image/png,image/webp"
                    aria-label={`Add image for ${product.name}`}
                    onChange={event => { void uploadImage(product.id, event) }} />
                </label>}
            </div>
            <div className="vendor-product-actions">
              {product.status !== 'Pending approval' && product.status !== 'Archived' &&
                <button className="secondary-button" type="button" disabled={saving} onClick={() => edit(product)}>Edit</button>}
              {(product.status === 'Draft' || product.status === 'Rejected') &&
                <button className="primary-button" type="button" disabled={saving ||
                  !product.images.some(image => image.scanStatus === 'Clean') ||
                  product.images.some(image => image.scanStatus === 'Pending')}
                  onClick={() => { void submitProduct(product) }}>Submit for review</button>}
              {product.status !== 'Archived' &&
                <button className="secondary-button" type="button" disabled={saving}
                  onClick={() => { void archiveProduct(product) }}>Archive</button>}
            </div>
          </article>)}
          {products.length === 0 && <p className="empty-state">No products yet. Create a draft to get started.</p>}
        </div>
      </section>

      <section className="panel vendor-inventory">
        <div className="panel-heading"><div><p>Availability</p><h2>Inventory ({inventory.length})</h2></div></div>
        <p className="form-hint">Price and stock updates take effect immediately. Stock adjustments are recorded with a reason.</p>
        {inventory.map(item => {
          const values = inventoryDrafts[item.id] ?? {
            physicalQuantity: String(item.physicalQuantity), price: String(item.price), reason: '',
          }
          const quantityChanged = Number(values.physicalQuantity) !== item.physicalQuantity
          return <form className="inventory-row" key={item.id} onSubmit={event => {
            event.preventDefault()
            void saveInventory(item)
          }}>
            <div><strong>{item.productName}</strong><small>{item.storeName} · Available {item.availableQuantity}</small></div>
            <label className="portal-field"><span>Physical stock</span>
              <input required type="number" min={item.reservedQuantity} step="1" value={values.physicalQuantity}
                onChange={event => updateInventoryDraft(item.id, 'physicalQuantity', event.target.value)} />
            </label>
            <label className="portal-field"><span>Price (R)</span>
              <input required type="number" min="0.01" step="0.01" value={values.price}
                onChange={event => updateInventoryDraft(item.id, 'price', event.target.value)} />
            </label>
            <label className="portal-field"><span>{quantityChanged ? 'Reason (required)' : 'Reason if changing stock'}</span>
              <input maxLength={500} required={quantityChanged} value={values.reason}
                onChange={event => updateInventoryDraft(item.id, 'reason', event.target.value)} />
            </label>
            <button className="secondary-button" disabled={saving ||
              (quantityChanged && values.reason.trim().length < 10)}>Save</button>
          </form>
        })}
        {inventory.length === 0 && <p className="empty-state">Approved products with stock records appear here.</p>}
      </section>
    </>}
  </section>
}
