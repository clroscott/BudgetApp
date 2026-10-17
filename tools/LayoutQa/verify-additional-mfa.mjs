// Synthetic intercepted API only. Native browser WebAuthn uses a disposable CDP
// authenticator; backend crypto is independently covered by MfaMethodsTests.
import assert from 'node:assert/strict'
import { randomBytes } from 'node:crypto'
import { mkdir, writeFile } from 'node:fs/promises'
import { createRequire } from 'node:module'
import { dirname, resolve } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { responseFor, user as fixtureUser } from './fixtures.mjs'
const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..'), client = resolve(root, 'BudgetApp/budgetapp.client')
const require = createRequire(resolve(client, 'package.json'))
const { createServer } = await import(pathToFileURL(require.resolve('vite')).href)
const react = (await import(pathToFileURL(require.resolve('@vitejs/plugin-react')).href)).default
const { chromium } = await import(process.env.BUDGETAPP_QA_PLAYWRIGHT_PATH ? pathToFileURL(process.env.BUDGETAPP_QA_PLAYWRIGHT_PATH).href : 'playwright')
const output = resolve(root, 'artifacts/additional-mfa-qa'); await mkdir(output, { recursive: true })
const server = await createServer({ root: client, configFile: false, plugins: [react()], server: { host: '127.0.0.1', port: 4207, strictPort: true } })
const origin = 'http://localhost:4207', results = [], errors = []; let browser
try {
  await server.listen(); browser = await chromium.launch({ headless: true, ...(process.env.BUDGETAPP_QA_BROWSER_PATH ? { executablePath: process.env.BUDGETAPP_QA_BROWSER_PATH } : {}) })
  for (const width of [1440, 390, 320]) for (const scenario of ['authenticator', 'passkey', 'lost-confirm', 'revoke', 'failed-read']) {
    const context = await browser.newContext({ viewport: { width, height: 900 }, reducedMotion: 'reduce' }), page = await context.newPage()
    page.on('pageerror', error => errors.push(error.message)); page.on('dialog', dialog => dialog.accept())
    let enabled = ['passkey', 'revoke', 'failed-read'].includes(scenario), signedIn = true, preferred = 'Authenticator', keys = [], browsers = scenario === 'revoke' ? [{ id: 'disposable-browser', name: 'Disposable laptop', createdAtUtc: new Date().toISOString(), expiresAtUtc: new Date(Date.now() + 86400000).toISOString() }] : []
    let setups = 0, confirms = 0, enrollments = 0, preferences = 0, verifications = 0, revokes = 0, failure = scenario === 'failed-read', challengeNumber = 0
    const currentUser = () => ({ ...fixtureUser, loginVerificationEnabled: enabled })
    const methods = () => [...(enabled ? ['Authenticator'] : []), ...(keys.length ? ['Passkey'] : [])]
    const status = () => ({ enabled, emailEnabled: false, authenticatorEnabled: enabled, methods: methods(), preferredMethod: preferred, recoveryCodesRemaining: enabled ? 10 : 0 })
    const challenge = purpose => ({ challengeId: `synthetic-${++challengeNumber}`, method: preferred, methods: methods(), purpose, delivered: true,
      expiresAtUtc: new Date(Date.now() + 600000).toISOString(), resendAtUtc: new Date().toISOString(), challengeExpiresAtUtc: new Date(Date.now() + 600000).toISOString() })
    const response = () => ({ user: currentUser(), verification: status(), recoveryCodes: null })
    let authenticatorId
    if (scenario === 'passkey') {
      const cdp = await context.newCDPSession(page); await cdp.send('WebAuthn.enable')
      authenticatorId = (await cdp.send('WebAuthn.addVirtualAuthenticator', { options: { protocol: 'ctap2', transport: 'internal', hasResidentKey: true, hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true } })).authenticatorId
      assert.ok(authenticatorId)
    }
    await page.route('**/*', async route => {
      const request = route.request(), url = new URL(request.url()), path = url.pathname, method = request.method()
      if (url.origin !== origin) { errors.push('Blocked external request'); return route.abort() }
      if (!path.startsWith('/api/')) return route.continue()
      if (method === 'GET' && path === '/api/auth/me') return signedIn ? route.fulfill({ json: currentUser() }) : route.fulfill({ status: 401, json: { title: 'Not signed in' } })
      if (method === 'GET' && path === '/api/auth/antiforgery') return route.fulfill({ json: { token: 'synthetic' } })
      if (method === 'GET' && path === '/api/auth/settings') return route.fulfill({ json: { user: currentUser(), verification: status(), version: 'synthetic-version', pendingEmailChange: null } })
      if (method === 'GET' && path === '/api/auth/mfa') {
        if (failure) { failure = false; return route.fulfill({ status: 503, json: { detail: 'Synthetic read unavailable' } }) }
        return route.fulfill({ json: { user: currentUser(), status: status(), passkeys: keys, browsers, events: [], passkeysAvailable: true } })
      }
      if (method === 'GET' && path === '/api/auth/verification/pending') return route.fulfill({ json: { challenge: null } })
      if (method === 'POST' && path === '/api/auth/mfa/authenticator/setup') {
        assert.ok(['authenticator', 'lost-confirm'].includes(scenario)); assert.equal(++setups, 1)
        return route.fulfill({ json: { enrollmentId: 'synthetic-setup', manualKey: 'JBSWY3DPEHPK3PXP', uri: 'otpauth://totp/MC%20Budget:synthetic?secret=JBSWY3DPEHPK3PXP&issuer=MC%20Budget', expiresAtUtc: new Date(Date.now() + 600000).toISOString() } })
      }
      if (method === 'POST' && path === '/api/auth/mfa/authenticator/confirm') {
        const input = request.postDataJSON(); assert.equal(input.code, '001234'); assert.equal(++confirms, 1); enabled = true
        if (scenario === 'lost-confirm') return route.fulfill({ status: 503, json: { detail: 'Synthetic response lost' } })
        return route.fulfill({ json: { ...response(), recoveryCodes: Array.from({ length: 10 }, (_, index) => `SYNTHETIC-RECOVERY-${index}`) } })
      }
      if (method === 'POST' && path === '/api/auth/verification/challenge') { assert.equal(request.postDataJSON().purpose, 'ManageMethods'); return route.fulfill({ json: challenge('ManageMethods') }) }
      if (method === 'POST' && path === '/api/auth/mfa/passkeys/setup') {
        assert.equal(scenario, 'passkey'); assert.equal(++enrollments, 1)
        return route.fulfill({ json: { enrollmentId: 'synthetic-passkey', optionsJson: JSON.stringify({ challenge: randomBytes(32).toString('base64url'),
          rp: { id: 'localhost', name: 'MC Budget' }, user: { id: Buffer.from(fixtureUser.id).toString('base64url'), name: fixtureUser.email, displayName: 'Synthetic QA' },
          pubKeyCredParams: [{ type: 'public-key', alg: -7 }], timeout: 60000, authenticatorSelection: { residentKey: 'preferred', userVerification: 'required' }, attestation: 'none', excludeCredentials: [] }) } })
      }
      if (method === 'POST' && path === '/api/auth/mfa/passkeys/confirm') {
        const input = request.postDataJSON(), credential = JSON.parse(input.credentialJson); assert.equal(input.name, 'Disposable key'); assert.equal(credential.type, 'public-key'); assert.ok(credential.response.attestationObject)
        keys = [{ id: Buffer.from(credential.rawId, 'base64url').toString('base64'), name: input.name, createdAtUtc: new Date().toISOString() }]; return route.fulfill({ json: response() })
      }
      if (method === 'POST' && path === '/api/auth/mfa/method') {
        const input = request.postDataJSON(); assert.equal(input.action, 'Prefer'); assert.equal(input.method, 'Passkey'); assert.equal(input.proof.code, '001234'); assert.equal(++preferences, 1)
        preferred = 'Passkey'; return route.fulfill({ json: response() })
      }
      if (method === 'POST' && path === '/api/auth/logout') { signedIn = false; return route.fulfill({ status: 204 }) }
      if (method === 'POST' && path === '/api/auth/login') { assert.equal(scenario, 'passkey'); return route.fulfill({ json: { requiresVerification: true, challenge: challenge('Login') } }) }
      if (method === 'POST' && path === '/api/auth/verification/passkey-options') return route.fulfill({ json: {
        challenge: randomBytes(32).toString('base64url'), rpId: 'localhost', timeout: 60000, userVerification: 'required', allowCredentials: keys.map(key => ({ type: 'public-key', id: Buffer.from(key.id, 'base64').toString('base64url') })) } })
      if (method === 'POST' && path === '/api/auth/verification/login') {
        const input = request.postDataJSON(), credential = JSON.parse(input.credentialJson); assert.equal(++verifications, 1); assert.ok(credential.response.signature); assert.equal(input.trustBrowser, true); assert.equal(input.browserName, 'Disposable laptop')
        const clientData = JSON.parse(Buffer.from(credential.response.clientDataJSON, 'base64url').toString()); assert.equal(clientData.origin, origin); assert.equal(clientData.type, 'webauthn.get')
        signedIn = true; return route.fulfill({ json: currentUser() })
      }
      if (method === 'POST' && path === '/api/auth/mfa/browsers/revoke') { assert.equal(++revokes, 1); browsers = []; return route.fulfill({ status: 204 }) }
      if (method !== 'GET') { errors.push(`Unexpected write ${method} ${path}`); return route.abort() }
      try { return route.fulfill({ json: responseFor(path) }) } catch (error) { errors.push(error.message); return route.abort() }
    })
    await page.goto(`${origin}/settings/account`)
    const manager = page.locator('.mfa-method-manager')
    await manager.getByRole('button', { name: 'Manage sign-in methods and trusted browsers', exact: true }).click()
    if (scenario === 'failed-read') { await manager.getByText('Synthetic read unavailable').waitFor(); await manager.getByRole('button', { name: 'Check saved MFA settings', exact: true }).click() }
    await manager.getByRole('heading', { name: 'Sign-in methods', exact: true }).waitFor()
    const freshProof = async () => {
      await manager.getByLabel('Current password for method changes', { exact: true }).fill('synthetic current password')
      const request = manager.getByRole('button', { name: 'Request verification code', exact: true })
      if (await request.isVisible()) { await request.click(); await manager.getByLabel('Authenticator code', { exact: true }).fill('001234') }
    }
    if (['authenticator', 'lost-confirm'].includes(scenario)) {
      await manager.getByRole('button', { name: 'Set up authenticator app', exact: true }).click(); await freshProof()
      await manager.getByRole('button', { name: 'Show setup key', exact: true }).click()
      const qr = manager.getByRole('img', { name: 'QR code for this authenticator enrollment', exact: true }); await qr.waitFor(); assert.ok((await qr.getAttribute('src')).startsWith('data:image/png'))
      await manager.getByLabel('New authenticator code', { exact: true }).fill('001234'); assert.equal(confirms, 0)
      await manager.getByRole('button', { name: 'Enable authenticator app', exact: true }).click()
      if (scenario === 'lost-confirm') {
        await manager.getByText(/The result is uncertain/).waitFor(); assert.equal(await manager.getByRole('img').count(), 0)
        await manager.getByRole('button', { name: 'Check saved MFA settings', exact: true }).click(); await manager.getByRole('heading', { name: 'Sign-in methods', exact: true }).waitFor()
      } else { await page.getByRole('region', { name: 'Save your recovery codes', exact: true }).waitFor(); await page.getByRole('button', { name: 'I have saved my recovery codes', exact: true }).click() }
    } else if (scenario === 'passkey') {
      await manager.getByRole('button', { name: 'Add passkey / security key', exact: true }).click(); await freshProof(); await manager.getByLabel('Passkey name', { exact: true }).fill('Disposable key')
      await manager.getByRole('button', { name: 'Continue on my device', exact: true }).click(); await manager.getByText('Disposable key', { exact: true }).waitFor()
      await manager.getByRole('button', { name: 'Make Passkey / security key preferred', exact: true }).click(); await freshProof(); await manager.getByRole('button', { name: 'Confirm method change', exact: true }).click()
      await manager.getByRole('heading', { name: 'Sign-in methods', exact: true }).waitFor()
      await page.locator('main').getByRole('button', { name: 'Sign out', exact: true }).click(); await page.waitForURL('**/login')
      await page.getByLabel('Email', { exact: true }).fill(fixtureUser.email); await page.getByLabel('Password', { exact: true }).fill('synthetic current password'); await page.getByRole('button', { name: 'Sign in', exact: true }).click()
      await page.getByRole('checkbox', { name: 'Trust this browser for 30 days', exact: true }).check(); await page.getByLabel('Browser name', { exact: true }).fill('Disposable laptop')
      await page.getByRole('button', { name: 'Use passkey or security key', exact: true }).click(); await page.waitForURL('**/dashboard'); assert.equal(verifications, 1)
    } else if (scenario === 'revoke') { await manager.getByRole('button', { name: 'Revoke Disposable laptop', exact: true }).click(); await manager.getByText('No trusted browsers.', { exact: true }).waitFor() }
    await page.screenshot({ path: resolve(output, `${width}-${scenario}.png`) })
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'No horizontal page overflow')
    const storage = await page.evaluate(() => JSON.stringify(localStorage) + JSON.stringify(sessionStorage))
    for (const secret of ['JBSWY3DPEHPK3PXP', 'otpauth://', 'synthetic current password', 'SYNTHETIC-RECOVERY']) assert.ok(!storage.includes(secret))
    results.push({ width, scenario, setups, confirms, enrollments, preferences, verifications, revokes }); console.log(`${width}px: ${scenario}`); await context.close()
  }
  assert.deepEqual(errors, []); await writeFile(resolve(output, 'results.json'), JSON.stringify(results, null, 2)); console.log(`${results.length} synthetic MFA browser cases passed; no database, email or real credentials`)
} finally { await browser?.close(); await server.close() }
