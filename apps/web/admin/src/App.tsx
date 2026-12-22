import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { adminSessionQueryKey, adminUsersQueryKey, getAdminSession, signOutAdmin } from './identity-api'
import { AdminUsers } from './AdminUsers'
import { AdminEnrollment } from './AdminEnrollment'
import { AdminVendors } from './AdminVendors'
import { AdminStores } from './AdminStores'
import { AdminCatalogue } from './AdminCatalogue'
import { AdminOrders, AdminOrderDetail } from './AdminOrders'
import { SignIn } from './SignIn'

function App() {
  const queryClient = useQueryClient()
  const location = useLocation()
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
      await queryClient.cancelQueries({ queryKey: adminUsersQueryKey })
      queryClient.removeQueries({ queryKey: adminUsersQueryKey })
      await queryClient.cancelQueries({ queryKey: ['admin-orders'] })
      await queryClient.cancelQueries({ queryKey: ['admin-order'] })
      queryClient.removeQueries({ queryKey: ['admin-orders'] })
      queryClient.removeQueries({ queryKey: ['admin-order'] })
      queryClient.setQueryData(adminSessionQueryKey, false)
    },
  })

  if (location.pathname === '/admin/enroll') return <AdminEnrollment />
  if (session.isPending) return <div className="login"><p className="login-status" role="status">Checking your session…</p></div>
  if (session.isError) return <div className="login"><div className="login-card">
    <p className="login-error" role="alert">We could not check your session. Please try again.</p>
    <button className="login-button" onClick={() => { void session.refetch() }} disabled={session.isFetching}>Retry</button>
  </div></div>
  if (!session.data) return <SignIn />

  return (
    <div className="portal-shell">
      <aside>
        <NavLink className="logo" to="/admin/dashboard">Shop<b>ZA</b></NavLink>
        <nav aria-label="Admin navigation">
          <NavLink to="/admin/dashboard">Dashboard</NavLink>
          <NavLink to="/admin/vendors">Vendors</NavLink>
          <NavLink to="/admin/stores">Stores</NavLink>
          <NavLink to="/admin/products">Catalogue</NavLink>
          <NavLink to="/admin/orders">Orders</NavLink>
          <NavLink to="/admin/settings">Settings</NavLink>
        </nav>
      </aside>
      <main>
        <header><div><p>Admin portal</p><h1>{location.pathname.startsWith('/admin/vendors') ? 'Vendors' :
          location.pathname.startsWith('/admin/stores') ? 'Stores' :
            location.pathname.startsWith('/admin/products') ? 'Catalogue' :
            location.pathname.startsWith('/admin/orders') ? 'Orders' :
            location.pathname === '/admin/settings' ? 'Settings' : 'Dashboard'}</h1></div>
          <button type="button" onClick={() => signOut.mutate()} disabled={signOut.isPending}>{signOut.isPending ? 'Signing out…' : 'Sign out'}</button></header>
        {signOut.isError && <p className="login-error" role="alert">We could not sign you out. Please try again.</p>}
        <Routes>
          <Route path="/admin/vendors" element={<AdminVendors />} />
          <Route path="/admin/stores" element={<AdminStores />} />
          <Route path="/admin/products" element={<AdminCatalogue />} />
          <Route path="/admin/orders" element={<AdminOrders />} />
          <Route path="/admin/orders/:id" element={<AdminOrderDetail />} />
          <Route path="/admin/settings" element={<AdminUsers />} />
          <Route path="/admin/dashboard" element={<section className="content">
          <article><span>Pending vendors</span><strong>--</strong></article>
          <article><span>Pending products</span><strong>--</strong></article>
          <article><span>Open orders</span><strong>--</strong></article>
          </section>} />
          <Route path="*" element={<Navigate to="/admin/dashboard" replace />} />
        </Routes>
      </main>
    </div>
  )
}

export default App
