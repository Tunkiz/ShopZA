import { useEffect, useState } from 'react'
import { Link, Route, Routes } from 'react-router-dom'
import { EmailVerifiedPage, RegisterPage, RegistrationPendingPage, ResendVerificationPage, ResendVerificationSentPage, VerifyEmailPage } from './Registration'
import { LoginPage } from './Login'

function HomePage() {
  const [apiStatus, setApiStatus] = useState<'checking' | 'online' | 'offline'>('checking')

  useEffect(() => {
    document.title = 'ShopZA – every shop, one checkout'
    fetch('/health')
      .then((response) => {
        if (!response.ok) throw new Error('Platform is not ready')
      })
      .then(() => setApiStatus('online'))
      .catch(() => setApiStatus('offline'))
  }, [])

  return (
    <section className="hero">
      <div>
        <p className="eyebrow">South African marketplace</p>
        <h1>Every shop. <span>One checkout.</span></h1>
        <p>Discover products from stores across South Africa.</p>
        <button type="button" className="button" disabled>Shop now</button>
      </div>
      <div className="status-card">
        <span>Platform status</span>
        <strong className={apiStatus}>{apiStatus}</strong>
      </div>
    </section>
  )
}

function App() {
  return (
    <div className="app-shell">
      <div className="top-strip"><span>Johannesburg launch</span><span>Help | Track order</span></div>
      <header className="main-header">
        <Link className="logo" to="/" aria-label="ShopZA home">Shop<b>ZA</b></Link>
        <form className="search" role="search">
          <select aria-label="Search category" disabled><option>All categories</option></select>
          <input aria-label="Search products" placeholder="Search products, brands or shops" disabled />
          <button type="submit" aria-label="Search" disabled>Search</button>
        </form>
        <nav className="header-actions" aria-label="Account">
          <Link to="/login" title="Sign in">Account</Link>
          <span aria-disabled="true" title="Coming soon">Cart</span>
        </nav>
      </header>
      <nav className="category-nav" aria-label="Shop categories">
        {['Electronics', 'Groceries', 'Home', 'Fashion', 'Health', 'Sports'].map((item) =>
          <span aria-disabled="true" title="Coming soon" key={item}>{item}</span>)}
      </nav>
      <main>
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/registration-pending" element={<RegistrationPendingPage />} />
          <Route path="/verify-email" element={<VerifyEmailPage />} />
          <Route path="/resend-verification" element={<ResendVerificationPage />} />
          <Route path="/resend-verification-sent" element={<ResendVerificationSentPage />} />
          <Route path="/email-verified" element={<EmailVerifiedPage />} />
          <Route path="*" element={<HomePage />} />
        </Routes>
      </main>
    </div>
  )
}

export default App