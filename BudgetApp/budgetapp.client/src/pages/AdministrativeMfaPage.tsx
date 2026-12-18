import { useEffect, useId, useState, type FormEvent } from 'react'
import { getAdministrativeMfaAccount, getAdministrativeMfaSummary, getApplicationUsers,
  type AdministrativeMfaAccount, type AdministrativeMfaSummary, type AdministratorList } from '../administration/administrationApi'
import { useAuth } from '../auth/useAuth'
import { ApplicationAdministrationNav } from '../components/ApplicationAdministrationNav'
import { PageFrame } from '../components/PageFrame'
import { PageLoadFeedback } from '../components/PageLoadFeedback'
import { AppLink } from '../routing/AppLink'
import { useRouter } from '../routing/useRouter'
import { usePageLoad } from './usePageLoad'

const methodLabels = { Email: 'Email code', Authenticator: 'Authenticator app', Passkey: 'Passkey / security key' }

export function AdministrativeMfaPage() {
  const { user } = useAuth()
  if (!user?.isApplicationAdministrator || !user.loginVerificationEnabled) return <PageFrame>
    <h1>MFA support</h1><p role="alert">Application-administrator access and an MFA sign-in are required. Household roles do not grant this access.</p>
    <AppLink to="/settings/account">Account settings</AppLink></PageFrame>
  return <MfaSupport key={user.id} />
}

function MfaSupport() {
  const id = useId()
  const { navigate, search } = useRouter()
  const [summary, setSummary] = useState<AdministrativeMfaSummary | null>(null)
  const [directory, setDirectory] = useState<AdministratorList | null>(null)
  const [filter, setFilter] = useState('')
  const [query, setQuery] = useState({ page: 1, search: '' })
  const selectedId = new URLSearchParams(search).get('account')
  const summaryLoad = usePageLoad('mfa-summary')
  const directoryLoad = usePageLoad(`mfa-users:${query.page}:${query.search}`)
  const summaryRun = summaryLoad.run
  const directoryRun = directoryLoad.run
  useEffect(() => { void summaryRun(signal => getAdministrativeMfaSummary(signal), setSummary) }, [summaryRun])
  useEffect(() => { void directoryRun(signal => getApplicationUsers(query.page, query.search, signal), setDirectory) }, [query, directoryRun])
  const applyFilter = (event: FormEvent) => { event.preventDefault(); setQuery({ page: 1, search: filter.trim() }) }
  const select = (accountId: string) => {
    navigate(`/admin/mfa?${new URLSearchParams({ account: accountId })}`, { replace: true })
  }
  return <PageFrame>
    <header><p className="eyebrow">Application administration</p><h1>MFA support</h1>
      <p>Check sign-in methods and find the safe support action. Users manage their own methods.</p></header>
    <ApplicationAdministrationNav />
    <section className="account-settings-card" aria-label="Installation MFA overview">
      <h2>At a glance</h2>
      <PageLoadFeedback subject="MFA overview" status={summaryLoad.status} errors={summaryLoad.errors}
        onReload={() => void summaryRun(signal => getAdministrativeMfaSummary(signal), setSummary)} />
      {summaryLoad.hasData && summary && <dl className="admin-mfa-summary">
        <div><dt>MFA on</dt><dd>{summary.enabledAccounts}</dd></div>
        <div><dt>MFA off</dt><dd>{summary.totalAccounts - summary.enabledAccounts}</dd></div>
        <div><dt>Administrators with MFA</dt><dd>{summary.enabledAdministratorAccounts} / {summary.administratorAccounts}</dd></div>
      </dl>}
      <p className="field-help">Counts cover all accounts, not just this list page. MFA is optional for ordinary users; administrator access requires it.</p>
    </section>
    <div className="admin-support-layout">
      <section className="account-settings-card" aria-label="Find MFA account"><h2>Choose an account</h2>
        <form className="admin-users-filter" aria-label="Filter MFA accounts" onSubmit={applyFilter}>
          <div><label htmlFor={`${id}-filter`}>Name or email (optional)</label><input id={`${id}-filter`} maxLength={256} value={filter} onChange={event => setFilter(event.target.value)} /></div>
          <button className="secondary-button" type="submit">Apply filter</button>
          <button className="text-button" type="button" onClick={() => { setFilter(''); setQuery({ page: 1, search: '' }) }}>Show all accounts</button>
        </form>
        <PageLoadFeedback subject="MFA accounts" status={directoryLoad.status} errors={directoryLoad.errors}
          onReload={() => void directoryRun(signal => getApplicationUsers(query.page, query.search, signal), setDirectory)} />
        {directoryLoad.hasData && directory && <>
          <p>Page {directory.page} · {directory.totalCount} accounts{query.search && ` matching “${query.search}”`}</p>
          {directoryLoad.isFresh && directory.items.length === 0 && <p>No accounts on this page.</p>}
          <ul className="admin-account-list">{directory.items.map(account => <li key={account.id}>
            <strong>{account.displayName}</strong><span>{account.email} · MFA {account.mfaEnabled ? 'on' : 'off'}</span>
            <button className="text-button" type="button" disabled={!directoryLoad.isFresh} aria-pressed={selectedId === account.id}
              onClick={() => select(account.id)}>View MFA for {account.email}</button>
          </li>)}</ul>
          <nav className="household-settings-actions" aria-label="MFA account pages">
            <button type="button" disabled={!directoryLoad.isFresh || directory.page <= 1} onClick={() => setQuery({ ...query, page: directory.page - 1 })}>Previous accounts</button>
            <button type="button" disabled={!directoryLoad.isFresh || directory.page * directory.pageSize >= directory.totalCount} onClick={() => setQuery({ ...query, page: directory.page + 1 })}>Next accounts</button>
          </nav>
        </>}
      </section>
      {selectedId ? <MfaAccount key={selectedId} accountId={selectedId} /> : <section className="account-settings-card"><h2>Account MFA</h2><p>Choose an account to see its enrolled methods and recovery options.</p></section>}
    </div>
  </PageFrame>
}

function MfaAccount({ accountId }: { accountId: string }) {
  const { user } = useAuth()
  const [details, setDetails] = useState<AdministrativeMfaAccount | null>(null)
  const load = usePageLoad(`mfa-account:${accountId}`)
  const run = load.run
  useEffect(() => { void run(signal => getAdministrativeMfaAccount(accountId, signal), setDetails) }, [accountId, run])
  return <section className="account-settings-card admin-mfa-account" aria-label="Account MFA details">
    <h2>Account MFA</h2>
    <PageLoadFeedback subject="account MFA" status={load.status} errors={load.errors}
      onReload={() => void run(signal => getAdministrativeMfaAccount(accountId, signal), setDetails)} />
    {load.hasData && details && <>
      <h3>{details.account.displayName}</h3><p>{details.account.email}</p>
      <dl className="admin-account-status"><dt>MFA</dt><dd>{details.account.mfaEnabled ? 'On' : 'Off'}</dd>
        <dt>Enrolled methods</dt><dd>{details.statusAvailable ? details.methods.map(method => methodLabels[method]).join(', ') || 'None' : 'Unavailable'}</dd>
        <dt>Preferred method</dt><dd>{details.statusAvailable ? details.preferredMethod ? methodLabels[details.preferredMethod] : 'None' : 'Unavailable'}</dd>
        <dt>Passkeys / security keys</dt><dd>{details.statusAvailable ? details.passkeyCount : 'Unavailable'}</dd>
        <dt>Trusted browsers</dt><dd>{details.statusAvailable ? details.trustedBrowserCount : 'Unavailable'}</dd>
        <dt>Recovery codes</dt><dd>{details.statusAvailable ? details.recoveryCodesAvailable ? 'Available (never shown here)' : 'None saved' : 'Unavailable'}</dd>
      </dl>
      {!details.statusAvailable && <p role="alert">Method status could not be read safely. Do not assume email recovery is available.</p>}
      <h3>What you can do</h3>
      {details.account.isApplicationAdministrator ? <p>Support actions cannot change administrator accounts. Use your own Account settings for routine changes; lost-access recovery needs a separate reviewed process.</p> : <>
        <p>{details.canSendRecoveryEmail ? 'Email recovery is available. The user must open the link and enter their password; their enrolled methods stay on.' :
          !details.account.mfaEnabled ? 'MFA is off. The user can enable it in Account settings.' : 'Email MFA recovery is unavailable. The user needs an enrolled method or a saved recovery code. Admins cannot bypass MFA.'}</p>
        <p>Revoke sessions if access is suspicious. This also invalidates trusted browsers, but keeps all MFA methods.</p>
        {load.isFresh && <AppLink className="secondary-link-button" to={`/admin?${new URLSearchParams({ account: accountId, action: details.canSendRecoveryEmail ? 'MfaRecoveryEmail' : 'RevokeSessions' })}`}>Open account support</AppLink>}
      </>}
      {load.isFresh && user?.id === accountId && <p><AppLink to="/settings/account">Manage your own MFA</AppLink></p>}
      <p className="field-help">No codes, QR keys, device names or personal security history are shown. Support actions require your password, fresh MFA and a reason, and are privately audited.</p>
    </>}
  </section>
}
