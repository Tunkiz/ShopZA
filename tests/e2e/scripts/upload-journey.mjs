import { resolve } from 'node:path'
import { writeFile, unlink } from 'node:fs/promises'

const [nodeMajor, nodeMinor] = process.versions.node.split('.').map(Number)
const hasWindowsTcpFix = nodeMajor >= 27 || (nodeMajor === 26 && nodeMinor >= 1) ||
  (nodeMajor === 24 && nodeMinor >= 16)
if (process.platform === 'win32' && !hasWindowsTcpFix) {
  throw new Error('Use Node.js 24.16+ (24.x) or 26.1+ on Windows to avoid a libuv loopback crash.')
}

const { createServer } = await import('../../../apps/web/vendor/node_modules/vite/dist/node/index.js')
const { chromium, expect } = await import('@playwright/test')
const vendorRoot = resolve(import.meta.dirname, '../../../apps/web/vendor')
const server = await createServer({
  root: vendorRoot,
  configFile: resolve(vendorRoot, 'vite.config.ts'),
  server: {
    host: '127.0.0.1', port: 0, strictPort: true,
  },
})
let browser
try {
  await server.listen()
  const { port } = server.httpServer.address()
  const origin = `http://127.0.0.1:${port}`
  browser = await chromium.launch({ headless: true })
  const owner = await browser.newContext({ extraHTTPHeaders: { 'X-Test-Client-Address': '127.0.0.2' } })
  const page = await owner.newPage()
  page.on('response', response => {
    if (response.url().includes('/api/')) console.log(`API ${response.status()} ${new URL(response.url()).pathname}`)
  })
  page.on('requestfailed', request => console.log(`Request failed: ${request.failure()?.errorText}`))

  async function signIn(target, email, onboarding = true) {
    await target.goto(origin)
    await target.getByLabel('Email', { exact: true }).fill(email)
    await target.getByLabel('Password', { exact: true }).fill(process.env.SHOPZA_E2E_PASSWORD)
    const login = target.waitForResponse(item =>
      item.url().endsWith('/api/v1/vendors/auth/login') && item.request().method() === 'POST')
    await target.getByRole('button', { name: 'Continue' }).click()
    const loginResponse = await login
    expect(loginResponse.status()).toBe(204)
    if (onboarding) await expect(target.getByRole('heading', { name: 'Business details' })).toBeVisible()
    else await expect(target.getByRole('navigation', { name: 'Vendor navigation' })).toBeVisible()
  }

  await signIn(page, process.env.SHOPZA_E2E_OWNER)
  await page.getByLabel('Registered business name').fill('Browser Test Foods')
  await page.getByLabel('Trading name').fill('Browser Test Foods')
  await page.getByLabel('Company registration number').fill('2026/123456/07')
  await page.getByLabel('Business type').selectOption({ label: 'Company' })
  await page.getByLabel('Authorised contact person').fill('Test Owner')
  await page.getByLabel('Business email').fill(process.env.SHOPZA_E2E_OWNER)
  await page.getByLabel('Phone number').fill('+27115550100')
  await page.getByLabel(/^City/).fill('Johannesburg')
  await page.getByLabel(/^Province/).fill('Gauteng')
  await page.getByRole('button', { name: 'Continue' }).click()
  await expect(page.getByRole('heading', { name: 'Verification documents' })).toBeVisible()

  const fileInput = page.locator('.document-row').filter({ hasText: 'Company registration (CIPC)' })
    .locator('input[type=file]')
  const cleanPdf = Buffer.from('%PDF-1.4\nproof')
  let response = page.waitForResponse(item =>
    item.url().endsWith('/api/v1/vendors/me/documents') && item.request().method() === 'POST')
  await fileInput.setInputFiles({ name: 'proof.pdf', mimeType: 'application/pdf', buffer: cleanPdf })
  expect((await response).status()).toBe(200)
  await expect(page.getByText('proof.pdf uploaded securely.')).toBeVisible()

  const application = await page.evaluate(async () => {
    const result = await fetch('/api/v1/vendors/me')
    if (!result.ok) throw new Error(`Could not load application: ${result.status}`)
    return result.json()
  })
  const document = application.documents.find(item => item.documentType === 'BusinessRegistration')
  expect(document.scanStatus).toBe('Clean')
  const url = `/api/v1/vendors/me/documents/${document.id}`
  async function download(target) {
    return target.evaluate(async path => {
      const result = await fetch(path)
      return {
        status: result.status,
        contentTypeOptions: result.headers.get('x-content-type-options'),
        bytes: Array.from(new Uint8Array(await result.arrayBuffer())),
      }
    }, url)
  }
  const downloaded = await download(page)
  expect(downloaded.status).toBe(200)
  expect(Buffer.from(downloaded.bytes)).toEqual(cleanPdf)
  expect(downloaded.contentTypeOptions).toBe('nosniff')

  const eicar = 'X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*'
  const infected = Buffer.from(
    `%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n` +
    `2 0 obj\n<< /Type /Pages /Count 0 /Kids [] >>\nendobj\n` +
    `3 0 obj\n<< /Length ${eicar.length} >>\nstream\n${eicar}\nendstream\nendobj\n` +
    'trailer\n<< /Root 1 0 R >>\n%%EOF\n',
  )
  response = page.waitForResponse(item =>
    item.url().endsWith('/api/v1/vendors/me/documents') && item.request().method() === 'POST')
  await fileInput.setInputFiles({ name: 'infected.pdf', mimeType: 'application/pdf', buffer: infected })
  expect((await response).status()).toBe(400)
  await expect(page.getByRole('alert')).toContainText('This document could not be uploaded')
  expect(Buffer.from((await download(page)).bytes)).toEqual(cleanPdf)

  await writeFile(process.env.SHOPZA_E2E_SCANNER_FLAG, '')
  response = page.waitForResponse(item =>
    item.url().endsWith('/api/v1/vendors/me/documents') && item.request().method() === 'POST')
  await fileInput.setInputFiles({ name: 'retry.pdf', mimeType: 'application/pdf', buffer: cleanPdf })
  expect((await response).status()).toBe(202)
  await expect(page.getByText('retry.pdf is awaiting a safety check.')).toBeVisible()
  await expect(page.getByText('retry.pdf · Safety check pending')).toBeVisible()
  expect(Buffer.from((await download(page)).bytes)).toEqual(cleanPdf)
  await unlink(process.env.SHOPZA_E2E_SCANNER_FLAG)
  await expect(page.getByText('retry.pdf · Pending', { exact: true })).toBeVisible({ timeout: 120_000 })

  const other = await browser.newContext({ extraHTTPHeaders: { 'X-Test-Client-Address': '127.0.0.3' } })
  const otherPage = await other.newPage()
  await signIn(otherPage, process.env.SHOPZA_E2E_OTHER, false)
  expect((await download(otherPage)).status).toBe(404)

  const sellerPage = otherPage
  await expect(sellerPage.getByText('failed-bank.pdf · Safety check failed')).toBeVisible()
  response = sellerPage.waitForResponse(item =>
    item.url().endsWith('/api/v1/vendors/me/documents') && item.request().method() === 'POST')
  await sellerPage.getByLabel('Replace BankConfirmation').setInputFiles({
    name: 'new-bank.pdf', mimeType: 'application/pdf', buffer: cleanPdf,
  })
  expect((await response).status()).toBe(200)
  await expect(sellerPage.getByText('new-bank.pdf · Pending')).toBeVisible()
  await sellerPage.goto(`${origin}/products`)
  await expect(sellerPage.getByRole('heading', { name: 'Browser image test' })).toBeVisible()
  const imageInput = sellerPage.getByLabel('Add image for Browser image test')
  const imagePath = `/api/v1/vendors/me/products/${process.env.SHOPZA_E2E_PRODUCT}/images`
  const imageWithGps = Buffer.from(process.env.SHOPZA_E2E_IMAGE, 'base64')
  expect(imageWithGps.includes(Buffer.from('Exif\0\0'))).toBe(true)
  await writeFile(process.env.SHOPZA_E2E_SCANNER_FLAG, '')
  response = sellerPage.waitForResponse(item =>
    item.url().endsWith(imagePath) && item.request().method() === 'POST')
  await imageInput.setInputFiles({
    name: 'product.jpg', mimeType: 'image/jpeg', buffer: imageWithGps,
  })
  expect((await response).status()).toBe(202)
  await expect(sellerPage.getByText('Image safety check pending')).toBeVisible()
  await expect(sellerPage.getByRole('button', { name: 'Submit for review' })).toBeDisabled()
  const pendingImage = await sellerPage.evaluate(async productId => {
    const result = await fetch('/api/v1/vendors/me/products')
    if (!result.ok) throw new Error(`Could not load products: ${result.status}`)
    return (await result.json()).find(item => item.id === productId).images[0]
  }, process.env.SHOPZA_E2E_PRODUCT)
  expect(pendingImage.url).toBeNull()
  const imageStatus = (target, path) => target.evaluate(async url => (await fetch(url)).status, path)
  expect(await imageStatus(sellerPage, `${imagePath}/${pendingImage.id}`)).toBe(404)
  await unlink(process.env.SHOPZA_E2E_SCANNER_FLAG)
  await expect(sellerPage.getByAltText('Browser image test product')).toBeVisible({ timeout: 120_000 })
  const cleanImage = await sellerPage.evaluate(async productId => {
    const result = await fetch('/api/v1/vendors/me/products')
    if (!result.ok) throw new Error(`Could not load products: ${result.status}`)
    return (await result.json()).find(item => item.id === productId).images[0]
  }, process.env.SHOPZA_E2E_PRODUCT)
  expect(cleanImage.scanStatus).toBe('Clean')
  expect(await imageStatus(sellerPage, cleanImage.url)).toBe(200)
  const servedImage = await sellerPage.evaluate(async url => {
    const result = await fetch(url)
    if (!result.ok) throw new Error(`Could not download image: ${result.status}`)
    return Array.from(new Uint8Array(await result.arrayBuffer()))
  }, cleanImage.url)
  expect(Buffer.from(servedImage).includes(Buffer.from('Exif\0\0'))).toBe(false)
  expect([403, 404]).toContain(await imageStatus(page, cleanImage.url))
  await other.close()
  await owner.close()
} catch (error) {
  console.error(error)
  process.exitCode = 1
} finally {
  await browser?.close()
  await server.close()
}
