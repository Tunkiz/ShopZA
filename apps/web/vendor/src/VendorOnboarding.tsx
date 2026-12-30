import { useEffect, useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import {
  ApiError, createVendorStore, getVendorAgreement, getVendorApplication, getVendorStores, updateVendorStore,
  saveVendorDraft, submitVendorApplication, uploadVendorDocument,
} from './identity-api'
import type {
  StoreArea, StoreOpeningHours, VendorApplication, VendorApplicationDraft, VendorDocument, VendorStore,
} from './identity-api'

const documentTypes = [
  { type: 'BusinessRegistration', label: 'Company registration (CIPC)', required: true },
  { type: 'VatCertificate', label: 'VAT registration certificate', required: false },
  { type: 'BankConfirmation', label: 'Proof of bank account', required: true },
  { type: 'AuthorizedPersonId', label: 'ID of authorised person', required: true },
]
const days = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']
const emptyHours = (): Record<string, StoreOpeningHours> => Object.fromEntries(days.map(day => [
  day, day === 'Saturday' || day === 'Sunday'
    ? { closed: true, opensAt: null, closesAt: null }
    : { closed: false, opensAt: '09:00', closesAt: '17:00' },
]))

type BusinessFields = Omit<VendorApplicationDraft, 'firstStore'>
type StoreFields = {
  name: string; address: string; city: string; province: string; postalCode: string; phoneNumber: string;
  mainCategory: string; collectionEnabled: boolean; operatingHours: Record<string, StoreOpeningHours>;
  areasText: string
}
const blankBusiness = (): BusinessFields => ({
  businessName: '', tradingName: '', registrationNumber: '', vatNumber: '', businessType: '',
  contactPerson: '', email: '', phoneNumber: '', businessAddress: '', city: '', province: '',
})
const blankStore = (): StoreFields => ({
  name: '', address: '', city: '', province: '', postalCode: '', phoneNumber: '', mainCategory: '',
  collectionEnabled: false, operatingHours: emptyHours(), areasText: '',
})

type Props = { onSignOut: () => void; onMfaSetup: () => void; pending: boolean; signOutError: string }

export function VendorOnboarding({ onSignOut, onMfaSetup, pending, signOutError }: Props) {
  const [application, setApplication] = useState<VendorApplication | null>(null)
  const [loading, setLoading] = useState(true)
  const [business, setBusiness] = useState<BusinessFields>(blankBusiness)
  const [store, setStore] = useState<StoreFields>(blankStore)
  const [documents, setDocuments] = useState<VendorDocument[]>([])
  const [stores, setStores] = useState<VendorStore[]>([])
  const [step, setStep] = useState(0)
  const [editing, setEditing] = useState(false)
  const [agreementVersion, setAgreementVersion] = useState('')
  const [agreementUnavailable, setAgreementUnavailable] = useState(false)
  const [acceptedAgreement, setAcceptedAgreement] = useState(false)
  const [uploading, setUploading] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [addingStore, setAddingStore] = useState(false)
  const [editingStoreId, setEditingStoreId] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    getVendorApplication(controller.signal).then(result => {
      setApplication(result)
      if (result) {
        setBusiness({
          businessName: result.businessName, tradingName: result.tradingName,
          registrationNumber: result.registrationNumber, vatNumber: result.vatNumber ?? '',
          businessType: result.businessType, contactPerson: result.contactPerson, email: result.email,
          phoneNumber: result.phoneNumber, businessAddress: result.businessAddress ?? '',
          city: result.city, province: result.province,
        })
        setDocuments(result.documents)
        if (result.firstStore) setStore(storeFieldsFrom(result.firstStore))
      }
    }).catch(() => {
      if (!controller.signal.aborted) setError('We could not load your application. Please try again.')
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false)
    })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    if (step !== 3 || agreementVersion) return
    const controller = new AbortController()
    getVendorAgreement(controller.signal).then(agreement => {
      setAgreementVersion(agreement.version)
      setAgreementUnavailable(false)
    }).catch(() => {
      setAgreementUnavailable(true)
    })
    return () => controller.abort()
  }, [agreementVersion, step])

  useEffect(() => {
    if (application?.status !== 'Approved') return
    const controller = new AbortController()
    getVendorStores(controller.signal).then(setStores).catch(() => {
      if (!controller.signal.aborted) setError('We could not load your stores. Please try again.')
    })
    return () => controller.abort()
  }, [application?.status])

  useEffect(() => {
    if (!documents.some(document => document.scanStatus === 'Pending')) return
    const controller = new AbortController()
    const timer = window.setInterval(() => {
      getVendorApplication(controller.signal).then(result => {
        setApplication(result)
        setDocuments(result?.documents ?? [])
      }).catch(() => {
        if (!controller.signal.aborted) setError('We could not refresh the document safety checks. Please reload.')
      })
    }, 10000)
    return () => { controller.abort(); window.clearInterval(timer) }
  }, [documents])

  const title = application?.status === 'Approved' ? 'Stores' :
    application?.status === 'Submitted' || application?.status === 'UnderReview' ? 'Application status' :
      application?.status === 'Rejected' && !editing ? 'Application status' : 'Apply to sell'
  useEffect(() => {
    document.title = `${title} - ShopZA Vendor`
  }, [loading, title])

  async function saveDraft(firstStore: VendorApplicationDraft['firstStore']) {
    const request = { ...business, firstStore }
    const saved = await saveVendorDraft(request)
    setApplication(saved)
    setDocuments(saved.documents)
  }
  async function nextStep(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError('')
    setNotice('')
    try {
      if (step === 0) {
        await saveDraft(null)
        setStep(1)
      } else if (step === 1) {
        const required = documentTypes.filter(item => item.required || (item.type === 'VatCertificate' && business.vatNumber.trim()))
        if (required.some(item => !documents.some(doc => doc.documentType === item.type && doc.scanStatus === 'Clean'))) {
          setError('Upload each required document and wait for its safety check before continuing.')
          return
        }
        setStep(2)
      } else if (step === 2) {
        const request = toStoreRequest(store)
        if (request.serviceAreas.length === 0) {
          setError('Add at least one delivery area.')
          return
        }
        await saveDraft(request)
        setStep(3)
      } else {
        if (!acceptedAgreement) {
          setError('Accept the current vendor agreement to submit your application.')
          return
        }
        const request = toStoreRequest(store)
        await saveDraft(request)
        await submitVendorApplication(agreementVersion)
        const submitted = await getVendorApplication()
        setApplication(submitted)
        setNotice('Your application has been submitted for review.')
      }
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 503
        ? 'The current vendor agreement is not available yet. Your draft is saved.'
        : 'We could not save your application. Please try again.')
    } finally {
      setSaving(false)
    }
  }

  async function upload(type: string, file?: File) {
    if (!file) return
    setError('')
    setNotice('')
    if (file.size > 5 * 1024 * 1024 || !/\.(pdf|jpe?g|png)$/i.test(file.name)) {
      setError('Choose a PDF, JPG or PNG file no larger than 5 MB.')
      return
    }
    setUploading(type)
    try {
      const response = await uploadVendorDocument(type, file)
      const current = await getVendorApplication()
      setApplication(current)
      setDocuments(current?.documents ?? [])
      setNotice(response.status === 202
        ? `${file.name} is awaiting a safety check.`
        : `${file.name} uploaded securely.`)
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 429
        ? 'Too many uploads. Wait a minute before trying again.'
        : failure instanceof ApiError && failure.status === 409
          ? 'The application changed or a document is awaiting a safety check. Refresh and try again.'
        : failure instanceof ApiError && failure.status === 503
          ? 'The safety check is unavailable. Please try uploading again later.'
          : 'This document could not be uploaded. Check that it is a valid PDF, JPG or PNG under 5 MB.')
    } finally {
      setUploading(null)
    }
  }

  async function addStore(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSaving(true)
    setError('')
    setNotice('')
    try {
      const saved = editingStoreId
        ? await updateVendorStore(editingStoreId, toStoreRequest(store))
        : await createVendorStore(toStoreRequest(store))
      setStores(current => editingStoreId
        ? current.map(item => item.id === editingStoreId ? saved : item)
        : [...current, saved])
      setStore(blankStore())
      setAddingStore(false)
      setEditingStoreId('')
      setNotice(editingStoreId ? 'Store changes submitted for review.' : 'Store submitted for review.')
    } catch {
      setError('We could not save the store. Check its details and try again.')
    } finally {
      setSaving(false)
    }
  }

  function startEditing() {
    setEditing(true)
    setStep(0)
    setError('')
    setNotice('')
  }

  if (loading) return <p className="portal-message" role="status">Loading your application…</p>

  return (
    <>
      <header className="vendor-header">
        <div><p>Vendor portal</p><h1>{title}</h1></div>
        <div className="header-actions">
          <button type="button" onClick={onMfaSetup}>Two-step verification</button>
          <button type="button" disabled={pending} onClick={onSignOut}>{pending ? 'Signing out…' : 'Sign out'}</button>
        </div>
      </header>
      {signOutError && <p className="portal-alert" role="alert">{signOutError}</p>}
      {error && <p className="portal-alert" role="alert">{error}</p>}
      {notice && <p className="portal-notice" role="status">{notice}</p>}
      {application?.status === 'Submitted' || application?.status === 'UnderReview'
        ? <ApplicationStatus application={application} onUpload={upload} uploading={uploading} />
        : application?.status === 'Rejected' && !editing
          ? <RejectedStatus application={application} onEdit={startEditing} />
          : application?.status === 'Approved'
            ? <section className="portal-content">
              <div className="panel-heading"><div><p>Your approved vendor account</p><h2>Manage your stores</h2></div>
                <button type="button" onClick={() => {
                  setAddingStore(value => !value)
                  setEditingStoreId('')
                  setStore(blankStore())
                }}>{addingStore ? 'Cancel' : 'Add store'}</button></div>
              {addingStore && <StoreEditor fields={store} onChange={setStore} onSubmit={addStore} saving={saving}
                title={editingStoreId ? 'Edit store' : 'New store'} />}
              {application.documents.some(document => document.scanStatus !== 'Clean' ||
                document.verificationStatus !== 'Verified') &&
                <ApplicationStatus application={application} onUpload={upload} uploading={uploading} />}
              <StoreList stores={stores} onEdit={item => {
                setStore(storeFieldsFrom(item))
                setEditingStoreId(item.id)
                setAddingStore(true)
              }} />
            </section>
            : <section className="portal-content onboarding">
              <ol className="stepper" aria-label="Application steps">
                {['Business details', 'Documents', 'First store', 'Agreement'].map((label, index) =>
                  <li key={label} aria-current={step === index ? 'step' : undefined}
                    className={index < step ? 'complete' : step === index ? 'current' : ''}>
                    <span>{index + 1}</span>{label}
                  </li>)}
              </ol>
              <form className="panel" onSubmit={nextStep}>
                {step === 0 && <BusinessForm fields={business} onChange={setBusiness} />}
                {step === 1 && <DocumentsForm documents={documents} uploading={uploading} onUpload={upload} vatNumber={business.vatNumber} />}
                {step === 2 && <StoreEditor fields={store} onChange={setStore} />}
                {step === 3 && <AgreementStep
                  version={agreementVersion} unavailable={agreementUnavailable}
                  accepted={acceptedAgreement} onAccept={setAcceptedAgreement} />}
                <div className="form-actions">
                  {step > 0 && <button type="button" className="secondary-button" disabled={saving}
                    onClick={() => { setStep(value => value - 1); setError('') }}>Back</button>}
                  <button type="submit" className="primary-button" disabled={saving || uploading !== null ||
                    (step === 3 && (agreementUnavailable || !agreementVersion))}>
                    {saving ? 'Saving…' : step === 3 ? 'Submit application' : 'Continue'}
                  </button>
                </div>
              </form>
            </section>}
    </>
  )
}

function BusinessForm({ fields, onChange }: {
  fields: BusinessFields; onChange: (value: BusinessFields) => void
}) {
  const update = (key: keyof BusinessFields) => (event: ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    onChange({ ...fields, [key]: event.target.value })
  return <div>
    <h2>Business details</h2>
    <p className="form-hint">Tell us who will be responsible for the business and how to reach you.</p>
    <div className="form-grid">
      <Field label="Registered business name" required value={fields.businessName} onChange={update('businessName')} />
      <Field label="Trading name" required value={fields.tradingName} onChange={update('tradingName')} />
      <Field label="Company registration number" required value={fields.registrationNumber} onChange={update('registrationNumber')} />
      <Field label="VAT number" value={fields.vatNumber} onChange={update('vatNumber')} />
      <label className="portal-field"><span>Business type <b aria-hidden="true">*</b></span>
        <select required value={fields.businessType} onChange={update('businessType')}>
          <option value="">Choose one</option><option>Company</option><option>Sole proprietor</option><option>Partnership</option><option>Non-profit</option>
        </select>
      </label>
      <Field label="Authorised contact person" required value={fields.contactPerson} onChange={update('contactPerson')} />
      <Field label="Business email" type="email" required value={fields.email} onChange={update('email')} />
      <Field label="Phone number" type="tel" required value={fields.phoneNumber} onChange={update('phoneNumber')} />
      <Field label="Business address" value={fields.businessAddress} onChange={update('businessAddress')} />
      <Field label="City" required value={fields.city} onChange={update('city')} />
      <Field label="Province" required value={fields.province} onChange={update('province')} />
    </div>
  </div>
}

function DocumentsForm({ documents, uploading, onUpload, vatNumber }: {
  documents: VendorDocument[]; uploading: string | null; onUpload: (type: string, file?: File) => void; vatNumber: string
}) {
  return <div>
    <h2>Verification documents</h2>
    <p className="form-hint">PDF, JPG or PNG files up to 5 MB. Only ShopZA reviewers can view your documents.</p>
    <div className="document-list">
      {documentTypes.map(documentType => {
        const uploaded = documents.find(document => document.documentType === documentType.type)
        const required = documentType.required || (documentType.type === 'VatCertificate' && vatNumber.trim().length > 0)
        return <div className="document-row" key={documentType.type}>
          <div><strong>{documentType.label}</strong><small>{uploaded
            ? `${uploaded.fileName} · ${uploaded.scanStatus === 'Pending' ? 'Safety check pending' :
              uploaded.scanStatus === 'Failed' ? 'Safety check failed' : uploaded.verificationStatus}`
            : required ? 'Required' : 'Optional if you are not VAT registered'}</small>
            {uploaded?.reviewNote && <small className="review-note">{uploaded.reviewNote}</small>}
          </div>
          <label className="secondary-button file-button">
            {uploading === documentType.type ? 'Uploading…' : uploaded ? 'Replace' : 'Choose file'}
            <input type="file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png"
              disabled={uploading !== null} onChange={event => {
                onUpload(documentType.type, event.currentTarget.files?.[0])
                event.currentTarget.value = ''
              }} />
          </label>
        </div>
      })}
    </div>
  </div>
}

function StoreEditor({ fields, onChange, onSubmit, saving, title }: {
  fields: StoreFields; onChange: (value: StoreFields) => void;
  onSubmit?: (event: FormEvent<HTMLFormElement>) => void; saving?: boolean; title?: string
}) {
  const update = (key: keyof StoreFields) => (event: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) =>
    onChange({ ...fields, [key]: event.target.type === 'checkbox'
      ? (event.target as HTMLInputElement).checked : event.target.value })
  const content = <>
    <h2>{onSubmit ? title ?? 'New store' : 'First store'}</h2>
    <div className="form-grid">
      <Field label="Store name" required value={fields.name} onChange={update('name')} />
      <Field label="Street address" required value={fields.address} onChange={update('address')} />
      <Field label="City" required value={fields.city} onChange={update('city')} />
      <Field label="Province" required value={fields.province} onChange={update('province')} />
      <Field label="Postal code" value={fields.postalCode} onChange={update('postalCode')} />
      <Field label="Store phone" type="tel" required value={fields.phoneNumber} onChange={update('phoneNumber')} />
      <Field label="Main product category" required value={fields.mainCategory} onChange={update('mainCategory')} />
      <label className="portal-field check-field"><input type="checkbox" checked={fields.collectionEnabled} onChange={update('collectionEnabled')} />
        <span>Customers can collect orders from this store</span></label>
    </div>
    <fieldset className="hours-fieldset">
      <legend>Opening hours</legend>
      {days.map(day => {
        const hours = fields.operatingHours[day] ?? { closed: true, opensAt: null, closesAt: null }
        return <div className="hours-row" key={day}>
          <strong>{day}</strong>
          <label><input type="checkbox" checked={hours.closed} onChange={event => onChange({
            ...fields, operatingHours: { ...fields.operatingHours, [day]: {
              closed: event.target.checked, opensAt: event.target.checked ? null : '09:00',
              closesAt: event.target.checked ? null : '17:00',
            } },
          })} /> Closed</label>
          {!hours.closed && <>
            <input aria-label={`${day} opens`} type="time" required value={hours.opensAt ?? ''}
              onChange={event => onChange({ ...fields, operatingHours: { ...fields.operatingHours,
                [day]: { ...hours, opensAt: event.target.value } } })} />
            <span>to</span>
            <input aria-label={`${day} closes`} type="time" required value={hours.closesAt ?? ''}
              onChange={event => onChange({ ...fields, operatingHours: { ...fields.operatingHours,
                [day]: { ...hours, closesAt: event.target.value } } })} />
          </>}
        </div>
      })}
    </fieldset>
    <label className="portal-field"><span>Delivery areas <b aria-hidden="true">*</b></span>
      <textarea required value={fields.areasText} onChange={update('areasText')}
        placeholder={'One per line: Province=Gauteng\\nCity=Johannesburg\\nSuburb=Sandton\\nPostalCode=2196\\nRadiusKm=10'} />
      <small>Delivery fees are set by ShopZA and the courier. Enter at least one area.</small>
    </label>
  </>
  return onSubmit
    ? <form className="panel store-editor" onSubmit={onSubmit}>
      {content}<div className="form-actions"><button className="primary-button" disabled={saving}>{saving ? 'Saving…' : 'Submit store for review'}</button></div>
    </form>
    : <div className="store-editor">{content}</div>
}

function AgreementStep({ version, unavailable, accepted, onAccept }: {
  version: string; unavailable: boolean; accepted: boolean; onAccept: (value: boolean) => void
}) {
  return <div>
    <h2>Vendor agreement</h2>
    <p className="form-hint">Review the current ShopZA seller agreement before submitting.</p>
    {unavailable && <p className="portal-alert" role="alert">The current agreement has not been configured. You can save your draft and return later.</p>}
    {version && <p className="agreement-version">Agreement version: <strong>{version}</strong></p>}
    <label className="agreement-check"><input type="checkbox" checked={accepted} onChange={event => onAccept(event.target.checked)} />
      <span>I have reviewed and accept the current ShopZA vendor agreement.</span></label>
  </div>
}

function ApplicationStatus({ application, onUpload, uploading }: {
  application: VendorApplication
  onUpload: (type: string, file?: File) => Promise<void>
  uploading: string | null
}) {
  return <section className="portal-content"><article className="panel status-panel">
    {application.status === 'Approved'
      ? <><h2>Verification documents</h2><p>Replace failed or rejected documents for review.</p></>
      : <><span className="status-pill">{application.status === 'Submitted' ? 'Waiting for review' : 'Under review'}</span>
        <h2>Your application is with ShopZA</h2>
        <p>We will review your business details and documents. You can sign in to check the status at any time.</p>
        <p>Submitted {application.submittedAt ? new Date(application.submittedAt).toLocaleDateString() : 'recently'}</p></>}
    {application.documents.filter(document => document.scanStatus !== 'Clean' ||
      document.verificationStatus !== 'Verified').map(document => <div key={document.id}>
      <p>{document.fileName} · {document.scanStatus === 'Pending' ? 'Safety check pending' :
        document.scanStatus === 'Failed' ? 'Safety check failed' : document.verificationStatus}</p>
      {document.reviewNote && <p className="review-note">{document.reviewNote}</p>}
      {document.scanStatus === 'Failed' ||
        (document.scanStatus === 'Clean' && document.verificationStatus === 'Rejected')
        ? <label>Replace {document.documentType}
          <input type="file" accept=".pdf,.jpg,.jpeg,.png" disabled={uploading !== null}
            onChange={event => {
              void onUpload(document.documentType, event.currentTarget.files?.[0])
              event.currentTarget.value = ''
            }} />
        </label> : null}
    </div>)}
  </article></section>
}

function RejectedStatus({ application, onEdit }: { application: VendorApplication; onEdit: () => void }) {
  return <section className="portal-content"><article className="panel status-panel">
    <span className="status-pill status-rejected">Changes needed</span>
    <h2>We could not approve your application yet</h2>
    <p>{application.reviewReason || 'Please review your details and documents, then apply again.'}</p>
    <button className="primary-button" type="button" onClick={onEdit}>Fix and apply again</button>
  </article></section>
}

function StoreList({ stores, onEdit }: { stores: VendorStore[]; onEdit: (store: VendorStore) => void }) {
  if (stores.length === 0) return <p className="panel empty-state">No stores yet. Add your first store to get started.</p>
  return <div className="store-list">{stores.map(store => <article className="panel store-card" key={store.id}>
    <div><h3>{store.name}</h3><span className={`status-pill ${store.status === 'Rejected' ? 'status-rejected' : ''}`}>{store.status}</span></div>
    <p>{store.address}, {store.city}, {store.province}</p>
    <p>{store.mainCategory} · {store.collectionEnabled ? 'Collection available' : 'Delivery only'}</p>
    {store.reviewReason && <p className="review-note">{store.reviewReason}</p>}
    <div className="area-list">{store.serviceAreas.map(area => <span key={`${area.areaType}:${area.areaValue}`}>{area.areaType}: {area.areaValue}</span>)}</div>
    <button className="secondary-button" type="button" onClick={() => onEdit(store)}>Edit store</button>
  </article>)}</div>
}

function Field({ label, value, onChange, required, type = 'text' }: {
  label: string; value: string; onChange: (event: ChangeEvent<HTMLInputElement>) => void;
  required?: boolean; type?: string
}) {
  return <label className="portal-field"><span>{label}{required && <> <b aria-hidden="true">*</b></>}</span>
    <input type={type} required={required} value={value} onChange={onChange} maxLength={300} />
  </label>
}

function storeFieldsFrom(store: VendorStore): StoreFields {
  return {
    name: store.name, address: store.address, city: store.city, province: store.province,
    postalCode: store.postalCode ?? '', phoneNumber: store.phoneNumber, mainCategory: store.mainCategory,
    collectionEnabled: store.collectionEnabled, operatingHours: { ...emptyHours(), ...store.operatingHours },
    areasText: store.serviceAreas.map(area => `${area.areaType}=${area.areaValue}`).join('\n'),
  }
}

function toStoreRequest(fields: StoreFields): NonNullable<VendorApplicationDraft['firstStore']> {
  const allowedTypes: StoreArea['areaType'][] = ['Province', 'City', 'Suburb', 'PostalCode', 'RadiusKm']
  const serviceAreas: StoreArea[] = fields.areasText.split(/\r?\n/).flatMap(line => {
    const [type, ...rest] = line.split('=')
    const areaValue = rest.join('=').trim()
    const areaType = allowedTypes.find(value => value === type)
    return areaType && areaValue
      ? [{ areaType, areaValue }]
      : []
  })
  return {
    name: fields.name, address: fields.address, city: fields.city, province: fields.province,
    postalCode: fields.postalCode, phoneNumber: fields.phoneNumber, mainCategory: fields.mainCategory,
    collectionEnabled: fields.collectionEnabled, operatingHours: fields.operatingHours, serviceAreas,
  }
}
