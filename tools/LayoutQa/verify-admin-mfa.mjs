// All APIs are intercepted with disposable data. No database, SMTP or real user.
import assert from 'node:assert/strict'
import { randomBytes } from 'node:crypto'
import { mkdir, writeFile } from 'node:fs/promises'
import { createRequire } from 'node:module'
import { dirname, resolve } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'
import { responseFor } from './fixtures.mjs'
const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..'), client = resolve(root, 'BudgetApp/budgetapp.client')
const require = createRequire(resolve(client, 'package.json'))
const { createServer } = await import(pathToFileURL(require.resolve('vite')).href)
const react = (await import(pathToFileURL(require.resolve('@vitejs/plugin-react')).href)).default
const { chromium } = await import(process.env.BUDGETAPP_QA_PLAYWRIGHT_PATH ? pathToFileURL(process.env.BUDGETAPP_QA_PLAYWRIGHT_PATH).href : 'playwright')
const output = resolve(root, 'artifacts/admin-mfa-qa'); await mkdir(output, { recursive: true })
const server = await createServer({ root: client, configFile: false, plugins: [react()], server: { host: '127.0.0.1', port: 4208, strictPort: true } })
const origin = 'http://localhost:4208', results = [], errors = []; let browser
try {
  await server.listen(); browser = await chromium.launch({ headless: true, ...(process.env.BUDGETAPP_QA_BROWSER_PATH ? { executablePath: process.env.BUDGETAPP_QA_BROWSER_PATH } : {}) })
  for (const width of [1440, 390, 320]) for (const scenario of ['overview', 'failed-read', 'support-passkey', 'access-authenticator']) {
    const context = await browser.newContext({ viewport: { width, height: 900 }, reducedMotion: 'reduce' }), page = await context.newPage()
    page.on('pageerror', error => errors.push(error.message)); page.on('dialog', dialog => dialog.accept())
    const account = responseFor('/api/admin/accounts/layout-support-account')
    account.canSendMfaRecoveryEmail = true
    let failure = scenario === 'failed-read', prepares = 0, completes = 0, selectedMethod = 'Email', keyId
    const challenge = () => ({ challengeId: `synthetic-${prepares}`, method: selectedMethod, methods: ['Email', 'Authenticator', 'Passkey'], purpose: 'Administration', delivered: true,
      expiresAtUtc: new Date(Date.now() + 600000).toISOString(), resendAtUtc: new Date().toISOString(), challengeExpiresAtUtc: new Date(Date.now() + 600000).toISOString() })
    if (scenario === 'support-passkey') {
      const cdp = await context.newCDPSession(page); await cdp.send('WebAuthn.enable')
      await cdp.send('WebAuthn.addVirtualAuthenticator', { options: { protocol: 'ctap2', transport: 'internal', hasResidentKey: true, hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true } })
    }
    await page.route('**/*', async route => {
      const request = route.request(), url = new URL(request.url()), path = url.pathname, method = request.method()
      if (url.origin !== origin) { errors.push('Blocked external request'); return route.abort() }
      if (!path.startsWith('/api/')) return route.continue()
      if (method === 'GET' && path === '/api/auth/antiforgery') return route.fulfill({ json: { token: 'synthetic' } })
      if (method === 'GET' && path === '/api/admin/mfa/summary') return route.fulfill({ json: { totalAccounts: 123, enabledAccounts: 80, administratorAccounts: 3, enabledAdministratorAccounts: 3 } })
      if (method === 'GET' && path === '/api/admin/accounts/layout-support-account/mfa') {
        if (failure) return route.fulfill({ status: 503, json: { detail: 'Synthetic read failed' } })
        return route.fulfill({ json: { account, statusAvailable: true, methods: ['Email', 'Authenticator', 'Passkey'], preferredMethod: 'Passkey', passkeyCount: 2, trustedBrowserCount: 1, recoveryCodesAvailable: true, canSendRecoveryEmail: true } })
      }
      if (method === 'GET' && path === '/api/admin/accounts/layout-support-account') return route.fulfill({ json: account })
      if (method === 'POST' && path === '/api/admin/actions/prepare') {
        const input = request.postDataJSON(); assert.ok(input.reason); assert.equal(input.currentPassword, 'synthetic-password')
        selectedMethod = input.verificationMethod ?? 'Email'; prepares++; return route.fulfill({ json: challenge() })
      }
      if (method === 'POST' && path === '/api/auth/verification/passkey-options') {
        assert.equal(request.postDataJSON().purpose, 'Administration')
        return route.fulfill({ json: { challenge: randomBytes(32).toString('base64url'), rpId: 'localhost', timeout: 60000, userVerification: 'required', allowCredentials: [{ type: 'public-key', id: keyId }] } })
      }
      if (method === 'POST' && path === '/api/admin/actions/complete') {
        const input = request.postDataJSON(); assert.equal(input.request.verificationMethod, selectedMethod); assert.equal(++completes, 1)
        if (selectedMethod === 'Passkey') {
          const credential = JSON.parse(input.proof.credentialJson); assert.ok(credential.response.signature)
          const data = JSON.parse(Buffer.from(credential.response.clientDataJSON, 'base64url').toString())
          assert.equal(data.origin, origin); assert.equal(data.type, 'webauthn.get')
        } else assert.equal(input.proof.code, '001234')
        return route.fulfill({ json: { operationId: input.request.operationId, outcome: 'Succeeded', message: 'Synthetic action recorded.' } })
      }
      if (method !== 'GET') { errors.push(`Unexpected write ${method} ${path}`); return route.abort() }
      try { return route.fulfill({ json: responseFor(path, { owner: true, mfa: true }) }) }
      catch (error) { errors.push(error.message); return route.abort() }
    })
    const start = scenario === 'access-authenticator' ? '/admin/administrators?account=layout-support-account' : scenario === 'support-passkey' ? '/admin?account=layout-support-account' : '/admin/mfa?account=layout-support-account'
    await page.goto(`${origin}${start}`)
    if (scenario === 'overview' || scenario === 'failed-read') {
      if (scenario === 'failed-read') {
        await page.getByText('Synthetic read failed').waitFor()
        failure = false
        await page.getByRole('region', { name: 'Account MFA details' }).getByRole('button', { name: 'Retry loading' }).click()
      }
      const panel = page.getByRole('region', { name: 'Account MFA details' })
      await panel.getByText('Email code, Authenticator app, Passkey / security key', { exact: true }).waitFor()
      await panel.getByRole('link', { name: 'Open account support' }).scrollIntoViewIfNeeded()
      assert.equal(completes, 0); assert.equal(prepares, 0)
    } else {
      if (scenario === 'support-passkey') keyId = await page.evaluate(async () => {
        const key = await navigator.credentials.create({ publicKey: { challenge: crypto.getRandomValues(new Uint8Array(32)), rp: { id: 'localhost', name: 'Disposable QA' },
          user: { id: new Uint8Array([1, 2, 3]), name: 'synthetic@example.test', displayName: 'Synthetic' }, pubKeyCredParams: [{ type: 'public-key', alg: -7 }], authenticatorSelection: { userVerification: 'required' } } })
        return key.toJSON().rawId
      })
      await page.getByLabel(scenario === 'support-passkey' ? 'Reason / support reference' : 'Reason / access reference').fill('Synthetic disposable support case')
      await page.getByLabel('Your current password', { exact: true }).fill('synthetic-password')
      await page.getByRole('button', { name: scenario === 'support-passkey' ? 'Start admin verification' : 'Start access-change verification', exact: true }).click()
      selectedMethod = scenario === 'support-passkey' ? 'Passkey' : 'Authenticator'
      await page.getByLabel('Your verification method').selectOption(selectedMethod)
      if (scenario === 'support-passkey') await page.getByRole('button', { name: 'Use passkey or security key' }).click()
      else await page.getByLabel('Authenticator code', { exact: true }).fill('001234')
      const submit = page.getByRole('button', { name: scenario === 'support-passkey' ? 'Send password-reset email' : 'Confirm access change', exact: true })
      await page.waitForFunction(label => [...document.querySelectorAll('button')].some(button => button.textContent === label && !button.disabled),
        scenario === 'support-passkey' ? 'Send password-reset email' : 'Confirm access change')
      assert.equal(completes, 0)
      await submit.click(); await page.getByText('Synthetic action recorded.').waitFor()
      assert.equal(completes, 1); assert.equal(prepares, 2)
    }
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1)
    assert.equal(overflow, false, `${width} ${scenario} horizontal overflow`)
    const tabVisible = await page.getByRole('navigation', { name: 'Application administration sections' }).evaluate(nav => {
      const active = nav.querySelector('[aria-current="page"]'), outer = nav.getBoundingClientRect(), inner = active.getBoundingClientRect()
      return inner.left >= outer.left && inner.right <= outer.right
    })
    assert.equal(tabVisible, true, `${width} ${scenario} current tab is clipped`)
    await page.evaluate(() => window.scrollTo({ top: 0, behavior: 'instant' }))
    if (width === 320 || width === 1440 && scenario === 'overview') await page.screenshot({ path: resolve(output, `${width}-${scenario}.png`), fullPage: true })
    results.push({ width, scenario, prepares, completes, overflow }); await context.close()
  }
  assert.deepEqual(errors, []); await writeFile(resolve(output, 'results.json'), JSON.stringify(results, null, 2)); console.log(`Passed ${results.length} admin MFA browser cases.`)
} finally { await browser?.close(); await server.close() }
