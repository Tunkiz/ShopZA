import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { adminSessionQueryKey, getAdminSession, signOutAdmin } from './identity-api'
import { SignIn } from './SignIn'

function App() {
  const queryClient = useQueryClient()
  const session = useQuery({
    queryKey: adminSessionQueryKey,
    queryFn: ({ signal }) => getAdminSession(signal),
    retry: false,
  })
  const signOut = useMutation({
    mutationFn: signOutAdmin,
    retry: false,
    onSuccess: async () => {
      await queryClient.cancelQueries({ queryKey: adminSessionQueryKey })
      queryClient.setQueryData(adminSessionQueryKey, false)
    },
  })

  if (session.isPending) return <div className="login"><p className="login-status" role="status">Checking your session…</p></div>
  if (session.isError) return <div className="login"><div className="login-card">
    <p className="login-error" role="alert">We could not check your session. Please try again.</p>
    <button className="login-button" onClick={() => { void session.refetch() }} disabled={session.isFetching}>Retry</button>
  </div></div>
  if (!session.data) return <SignIn />

  return (
    <div className="portal-shell">
      <aside>
        <a className="logo" href="/">Shop<b>ZA</b></a>
        <nav aria-label="Admin navigation">
          <a className="active" href="/">Dashboard</a>
          <span aria-disabled="true" title="Coming soon">Vendors</span>
          <span aria-disabled="true" title="Coming soon">Products</span>
          <span aria-disabled="true" title="Coming soon">Orders</span>
        </nav>
      </aside>
      <main>
        <header><div><p>Admin portal</p><h1>Dashboard</h1></div><button type="button" onClick={() => signOut.mutate()} disabled={signOut.isPending}>{signOut.isPending ? 'Signing out…' : 'Sign out'}</button></header>
        {signOut.isError && <p className="login-error" role="alert">We could not sign you out. Please try again.</p>}
        <section className="content">
          <article><span>Pending vendors</span><strong>--</strong></article>
          <article><span>Pending products</span><strong>--</strong></article>
          <article><span>Open orders</span><strong>--</strong></article>
        </section>
      </main>
    </div>
  )
}

export default App
