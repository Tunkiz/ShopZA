import { strict as assert } from 'node:assert'
import { spawnSync } from 'node:child_process'
import { test } from 'node:test'

const journey = new URL('./upload-journey.mjs', import.meta.url).href

for (const version of ['20.19.0', '22.24.0', '23.6.1', '24.0.0', '24.15.0', '25.9.0', '26.0.0']) {
  test(`rejects Node ${version} on Windows before starting the browser`, () => {
    const source = `
      Object.defineProperty(process, 'platform', { value: 'win32' })
      Object.defineProperty(process.versions, 'node', { value: '${version}' })
      await import(${JSON.stringify(journey)})
    `
    const result = spawnSync(process.execPath, ['--input-type=module', '--eval', source], {
      encoding: 'utf8',
      timeout: 20_000,
      env: { ...process.env, PLAYWRIGHT_BROWSERS_PATH: process.execPath },
    })
    assert.equal(result.status, 1)
    assert.match(result.stderr, /Use Node\.js 24\.16\+ \(24\.x\) or 26\.1\+ on Windows/)
  })
}
