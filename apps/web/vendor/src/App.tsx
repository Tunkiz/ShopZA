function App() {
  return (
    <div className="portal-shell">
      <aside>
        <a className="logo" href="/">Shop<b>ZA</b></a>
        <nav aria-label="Vendor navigation">
          <a className="active" href="/">Dashboard</a>
          <span aria-disabled="true" title="Coming soon">Stores</span>
          <span aria-disabled="true" title="Coming soon">Products</span>
          <span aria-disabled="true" title="Coming soon">Orders</span>
        </nav>
      </aside>
      <main>
        <header><div><p>Vendor portal</p><h1>Dashboard</h1></div><button type="button" disabled>Account</button></header>
        <section className="content">
          <article><span>Orders</span><strong>--</strong></article>
          <article><span>Products</span><strong>--</strong></article>
          <article><span>Stores</span><strong>--</strong></article>
        </section>
      </main>
    </div>
  )
}

export default App
