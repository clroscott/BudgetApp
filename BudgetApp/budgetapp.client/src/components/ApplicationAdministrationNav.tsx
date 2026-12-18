import { useAuth } from '../auth/useAuth'
import { useRouter } from '../routing/useRouter'
import { SectionNavigation } from './SectionNavigation'

export function ApplicationAdministrationNav() {
  const { user } = useAuth()
  const { path } = useRouter()
  const links = [{ to: '/admin/users', label: 'Users' }, { to: '/admin', label: 'Account support' }, { to: '/admin/mfa', label: 'MFA support' }, { to: '/admin/ai', label: 'Local AI' }, ...(user?.isApplicationOwner ? [{ to: '/admin/administrators', label: 'Administrators' }] : [])]
  return <SectionNavigation section="administration" currentPath={path} label="Application administration sections"
    items={links.map(link => ({ id: link.to, path: link.to, label: link.label }))} />
}
