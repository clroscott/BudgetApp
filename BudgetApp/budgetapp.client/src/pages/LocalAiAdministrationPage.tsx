import { useEffect, useState } from 'react'
import { getAiSettings, getAiStatus, type AiModelStatus, type LocalAiSettings } from '../ai/aiApi'
import { LocalAiSwitch } from '../ai/LocalAiSwitch'
import { useAuth } from '../auth/useAuth'
import { ApplicationAdministrationNav } from '../components/ApplicationAdministrationNav'
import { PageFrame } from '../components/PageFrame'
import { PageLoadFeedback } from '../components/PageLoadFeedback'
import { AppLink } from '../routing/AppLink'
import { usePageLoad } from './usePageLoad'

export function LocalAiAdministrationPage() {
  const { user } = useAuth()
  if (!user?.isApplicationAdministrator || !user.loginVerificationEnabled) return <PageFrame>
    <h1>Local AI</h1><p role="alert">Application-administrator access and an MFA sign-in are required.</p>
    <AppLink to="/settings/account">Account settings</AppLink></PageFrame>
  return <LocalAiStatus key={user.id} />
}

function LocalAiStatus() {
  const { user } = useAuth()
  const [settings, setSettings] = useState<LocalAiSettings | null>(null)
  const [status, setStatus] = useState<AiModelStatus | null>(null)
  const settingsLoad = usePageLoad('local-ai-settings')
  const settingsRun = settingsLoad.run
  const load = usePageLoad('local-ai-status')
  const run = load.run
  useEffect(() => { void run(signal => getAiStatus(signal), setStatus) }, [run])
  useEffect(() => { void settingsRun(signal => getAiSettings(signal), setSettings) }, [settingsRun])
  const refresh = async () => { await Promise.all([settingsRun(signal => getAiSettings(signal), setSettings), run(signal => getAiStatus(signal), setStatus)]) }
  return <PageFrame>
    <header><p className="eyebrow">Application administration</p><h1>Local AI</h1>
      <p>Optional import mapping and transaction-search help. Regular controls always remain available.</p></header>
    <ApplicationAdministrationNav />
    <section className="account-settings-card" aria-label="Installation AI control"><h2>AI on / off</h2>
      <PageLoadFeedback subject="AI settings" status={settingsLoad.status} errors={settingsLoad.errors}
        onReload={() => void settingsRun(signal => getAiSettings(signal), setSettings)} />
      {settingsLoad.hasData && settings && <LocalAiSwitch settings={settings} userId={user!.id} fresh={settingsLoad.isFresh} onChanged={refresh} />}
      <p className="field-help">Saved immediately after confirmation, survives restarts. No model download or automatic import.</p>
      <p className="field-help">Off blocks new requests and discards old replies. It does not close Ollama or guarantee already-running work stops immediately.</p>
    </section>
    <section className="account-settings-card" aria-label="Local AI status">
      <h2>Server status</h2>
      <PageLoadFeedback subject="local AI status" status={load.status} errors={load.errors}
        onReload={() => void run(signal => getAiStatus(signal), setStatus)} />
      {load.hasData && status && <>
        <dl className="admin-account-status"><dt>AI help</dt><dd>{status.enabled ? 'Enabled' : 'Off'}</dd>
          <dt>Provider</dt><dd>{status.provider}</dd><dt>Configured model</dt><dd>{status.model}</dd>
          <dt>Model installed</dt><dd>{status.installed === null ? 'Not checked while AI is off' : status.installed ? 'Yes' : 'No'}</dd></dl>
        {status.enabled && <p>Installation does not guarantee a successful response. Each suggestion still needs review.</p>}
      </>}
    </section>
    <section className="account-settings-card"><h2>Turn it off or skip it</h2>
      <p>Users can skip AI and use regular import mapping or transaction filters.</p>
      <p>The control above turns AI on or off for everyone without restarting. Server operators can enforce an emergency block with <code>Ai:ForceDisabled=true</code> and a restart.</p>
      <details><summary>What AI can access</summary>
        <p>Import mapping sends column names only. Search sends the request you type, household category names/IDs/types, selected currency and reference date.</p>
        <p>Existing transaction rows, account details, private notes and import files are not sent. Anything typed into the search request is sent, so avoid secrets.</p>
        <p>Ollama runs on the BudgetApp server—not automatically on each user's computer. AI cannot save profiles, stage files, approve imports or change financial records.</p>
      </details>
    </section>
  </PageFrame>
}
